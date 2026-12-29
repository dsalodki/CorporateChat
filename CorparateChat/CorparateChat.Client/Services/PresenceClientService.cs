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
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<string, bool>("UserStatusChanged", (userId, isOnline) =>
        {
            return UserStatusChanged?.Invoke(userId, isOnline);
        });

        _hubConnection.Reconnecting += exception =>
        {
            Console.WriteLine($"PresenceHub reconnecting: {exception.Message}");
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += connectionId =>
        {
            Console.WriteLine($"PresenceHub reconnected: {connectionId}");
            return Task.CompletedTask;
        };

        await _hubConnection.StartAsync();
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
        await DisconnectAsync();
    }
}
