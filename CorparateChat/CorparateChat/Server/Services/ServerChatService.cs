using CorparateChat.Client.Models;
using CorporateChat.Services;

namespace CorparateChat.Server.Services;

public class ServerChatService : IChatService
{
    public Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(int userId) => Task.FromResult<IReadOnlyList<ChatMessage>>(Array.Empty<ChatMessage>());
    public Task<ChatMessage> SendAsync(int userId, string text) => throw new InvalidOperationException("Not available in SSR");
}
