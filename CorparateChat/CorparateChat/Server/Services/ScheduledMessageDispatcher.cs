using CorporateChat.Server.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using CorparateChat.Client.Models;
using CorparateChat.Server.Hubs;

namespace CorporateChat.Server.Services;

public class ScheduledMessageDispatcher : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScheduledMessageDispatcher> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(5);

    public ScheduledMessageDispatcher(IServiceScopeFactory scopeFactory, ILogger<ScheduledMessageDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ScheduledMessageDispatcher started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueMessagesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ScheduledMessageDispatcher");
            }

            await Task.Delay(_checkInterval, stoppingToken);
        }

        _logger.LogInformation("ScheduledMessageDispatcher stopped.");
    }

    private async Task ProcessDueMessagesAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<ChatHub>>();

        var now = DateTimeOffset.UtcNow;
        var dueMessages = await db.Messages
            .Where(m => m.ScheduledAt != null && m.ScheduledAt <= now)
            .OrderBy(m => m.ScheduledAt!.Value)
            .Take(50)
            .ToListAsync();

        if (dueMessages.Count == 0)
            return;

        _logger.LogInformation("Dispatching {Count} scheduled messages", dueMessages.Count);

        foreach (var message in dueMessages)
        {
            try
            {
                // Mark as dispatched by setting ScheduledAt to null
                message.ScheduledAt = null;
                await db.SaveChangesAsync(stoppingToken);

                // Notify the recipient
                var recipientUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == message.RecipientId);
                var receivedMessage = new ChatMessage(
                    message.Id,
                    recipientUser?.DisplayName ?? "Unknown",
                    message.Text,
                    message.SentAt,
                    false,
                    message.SenderId);

                await hub.Clients.Group($"user:{message.RecipientId}")
                    .SendAsync("ReceiveMessage", receivedMessage, stoppingToken);

                _logger.LogInformation("Scheduled message {MessageId} dispatched to user {RecipientId}",
                    message.Id, message.RecipientId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to dispatch scheduled message {MessageId}", message.Id);
            }
        }
    }
}
