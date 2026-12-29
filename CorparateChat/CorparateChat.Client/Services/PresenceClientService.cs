using CorparateChat.Client.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace CorporateChat.Services;

/// <summary>
/// Клиентский сервис отслеживания присутствия через SignalR.
/// </summary>
public interface IPresenceClientService : IAsyncDisposable
{
    /// <summary>
    /// Событие изменения статуса пользователя.
    /// </summary>
    event Func<string, bool, Task>? UserStatusChanged;

    /// <summary>
    /// Подключается к PresenceHub.
    /// </summary>
    Task ConnectAsync(string token);

    /// <summary>
    /// Отключается от PresenceHub.
    /// </summary>
    Task DisconnectAsync();

    /// <summary>
    /// Запрашивает текущие статусы всех пользователей.
    /// </summary>
    Task<IReadOnlyDictionary<string, bool>> GetOnlineStatusesAsync();
}

public class PresenceClientService : IPresenceClientService
{
    private HubConnection? _hubConnection;
    private System.Timers.Timer? _pingTimer;
    private readonly HttpClient _http;

    public event Func<string, bool, Task>? UserStatusChanged;

    public PresenceClientService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("Server");
    }

    public async Task ConnectAsync(string token)
    {
        if (_hubConnection is not null && _hubConnection.State == HubConnectionState.Connected)
            return;

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(_http.BaseAddress!.ToString().TrimEnd('/') + "/presencehub", options =>
            {
                options.AccessTokenProvider = () => Task.FromResult(token);
            })
            .Build();

        _hubConnection.On<string, bool>("UserStatusChanged", (userId, isOnline) =>
        {
            return UserStatusChanged?.Invoke(userId, isOnline);
        });

        await _hubConnection.StartAsync();
        StartPingTimer();
    }

    private void StartPingTimer()
    {
        _pingTimer?.Dispose();
        _pingTimer = new System.Timers.Timer(8000) // ping каждые 8 сек (таймаут сервера 15 сек)
        {
            AutoReset = true
        };
        _pingTimer.Elapsed += async (_, _) =>
        {
            if (_hubConnection?.State == HubConnectionState.Connected)
            {
                try
                {
                    await _hubConnection.InvokeAsync("PingAsync");
                }
                catch { /* Ignore ping failures */ }
            }
        };
        _pingTimer.Start();
    }

    public async Task<IReadOnlyDictionary<string, bool>> GetOnlineStatusesAsync()
    {
        if (_hubConnection is null || _hubConnection.State != HubConnectionState.Connected)
            return new Dictionary<string, bool>();

        return await _hubConnection.InvokeAsync<IReadOnlyDictionary<string, bool>>("GetOnlineStatuses");
    }

    public async Task DisconnectAsync()
    {
        if (_hubConnection is null)
            return;

        try
        {
            await _hubConnection.StopAsync();
        }
        catch { /* Ignore */ }
        finally
        {
            await _hubConnection.DisposeAsync();
            _hubConnection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _pingTimer?.Dispose();
        // Не отключаемся — сервис синглтон, соединение живёт весь срок работы приложения
    }
}
