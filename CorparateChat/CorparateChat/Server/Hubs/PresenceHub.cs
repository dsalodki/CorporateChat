using CorparateChat.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace CorparateChat.Server.Hubs;

/// <summary>
/// SignalR Hub для отслеживания присутствия пользователей.
/// </summary>
[Authorize]
public class PresenceHub : Hub
{
    private readonly IPresenceService _presenceService;
    private readonly IHubContext<PresenceHub> _hubContext;

    // Статический таймер — один на все экземпляры хабов
    private static Timer? _staleCheckTimer;
    private static readonly object _timerLock = new();
    private static IServiceScopeFactory? _scopeFactory;

    public PresenceHub(IPresenceService presenceService, IHubContext<PresenceHub> hubContext, IServiceScopeFactory scopeFactory)
    {
        _presenceService = presenceService;
        _hubContext = hubContext;
        _scopeFactory = scopeFactory;
    }

    /// <summary>
    /// Получает userId из Context.UserIdentifier (fallback: ClaimTypes.NameIdentifier).
    /// </summary>
    private string GetUserId() =>
        Context.UserIdentifier
        ?? Context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("User identifier not found.");

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        _presenceService.UserConnected(userId, Context.ConnectionId);

        // Добавляем соединение в группу по userId для прямой рассылки
        await Groups.AddToGroupAsync(Context.ConnectionId, $"presence:{userId}");

        // Подписываемся на события смены статуса и транслируем клиентам
        _presenceService.StatusChanged += OnPresenceStatusChanged;

        // Запускаем таймер проверки stale-соединений (один раз на всё приложение)
        EnsureStaleCheckTimer();

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        _presenceService.UserDisconnected(userId, Context.ConnectionId);

        // Удаляем соединение из группы
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"presence:{userId}");

        // Отписываемся от событий смены статуса
        _presenceService.StatusChanged -= OnPresenceStatusChanged;

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Клиент вызывает для отправки heartbeat.
    /// </summary>
    public async Task PingAsync()
    {
        var userId = GetUserId();
        _presenceService.RecordHeartbeat(userId, Context.ConnectionId);
        await Task.CompletedTask;
    }

    private void OnPresenceStatusChanged(string userId, bool isOnline)
    {
        _hubContext.Clients.All.SendAsync("UserStatusChanged", userId, isOnline);
    }

    private static void EnsureStaleCheckTimer()
    {
        if (_scopeFactory is null) return;

        lock (_timerLock)
        {
            if (_staleCheckTimer is null)
            {
                _staleCheckTimer = new Timer(_ =>
                {
                    using var scope = _scopeFactory!.CreateScope();
                    var presence = scope.ServiceProvider.GetRequiredService<IPresenceService>();
                    presence.RemoveStaleConnections();
                }, null,
                TimeSpan.FromSeconds(5),  // первая проверка через 5 сек
                TimeSpan.FromSeconds(5)); // затем каждые 5 сек
            }
        }
    }

    /// <summary>
    /// Возвращает текущий словарь статусов всех пользователей.
    /// </summary>
    public IReadOnlyDictionary<string, bool> GetOnlineStatuses()
    {
        return _presenceService.GetAllStatuses();
    }
}
