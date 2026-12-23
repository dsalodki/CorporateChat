using CorporateChat.Models;

namespace CorporateChat.Services;

public interface IChatService
{
    IReadOnlyList<ChatMessage> GetHistory(int userId);
    Task<ChatMessage> SendAsync(int userId, string text);
}