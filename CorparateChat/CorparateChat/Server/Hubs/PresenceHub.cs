using CorparateChat.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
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

    public PresenceHub(IPresenceService presenceService, IHubContext<PresenceHub> hubContext)
    {
        _presenceService = presenceService;
        _hubContext = hubContext;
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

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = GetUserId();
        _presenceService.UserDisconnected(userId, Context.ConnectionId);

        // Удаляем соединение из группы
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"presence:{userId}");

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Возвращает текущий словарь статусов всех пользователей.
    /// </summary>
    public IReadOnlyDictionary<string, bool> GetOnlineStatuses()
    {
        return _presenceService.GetAllStatuses();
    }
}
