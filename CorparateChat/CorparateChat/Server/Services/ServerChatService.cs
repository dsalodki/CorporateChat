using CorparateChat.Client.Models;
using CorporateChat.Services;

namespace CorparateChat.Server.Services;

public class ServerChatService : IChatService
{
    public Task<(IReadOnlyList<ChatMessage> Messages, bool HasMore)> GetHistoryPagedAsync(int userId, int skip, int take) =>
        Task.FromResult<(IReadOnlyList<ChatMessage>, bool)>((Array.Empty<ChatMessage>(), false));
    public Task<IReadOnlyList<ChatMessage>> GetAllMessagesAsync(int userId) =>
        Task.FromResult<IReadOnlyList<ChatMessage>>(Array.Empty<ChatMessage>());
    public Task<ChatMessage> SendAsync(int userId, string text, DateTimeOffset? scheduledAt = null) => throw new InvalidOperationException("Not available in SSR");
    public Task<ChatMessage> EditAsync(long messageId, string text) => throw new InvalidOperationException("Not available in SSR");
    public Task<ChatMessage> UpdateScheduleAsync(long messageId, DateTimeOffset? scheduledAt) => throw new InvalidOperationException("Not available in SSR");
    public Task DeleteAsync(long messageId) => throw new InvalidOperationException("Not available in SSR");
}
