using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public interface IChatService
{
    Task<(IReadOnlyList<ChatMessage> Messages, bool HasMore)> GetHistoryPagedAsync(int userId, int skip, int take);
    Task<IReadOnlyList<ChatMessage>> GetAllMessagesAsync(int userId);
    Task<ChatMessage> SendAsync(int userId, string text, DateTimeOffset? scheduledAt = null);
    Task<ChatMessage> EditAsync(long messageId, string text);
    Task<ChatMessage> UpdateScheduleAsync(long messageId, DateTimeOffset? scheduledAt);
    Task DeleteAsync(long messageId);
}