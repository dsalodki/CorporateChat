using CorporateChat.Models;
using CorporateChat.Services;

public class FakeChatService : IChatService
{
    private readonly Dictionary<int, List<ChatMessage>> _history = new();

    private List<ChatMessage> Get(int userId)
    {
        if (!_history.TryGetValue(userId, out var list))
            _history[userId] = list = new();
        return list;
    }

    public IReadOnlyList<ChatMessage> GetHistory(int userId) => Get(userId);

    public async Task<ChatMessage> SendAsync(int userId, string text)
    {
        var list = Get(userId);
        list.Add(new ChatMessage("Вы", text, DateTime.Now, true));

        await Task.Delay(800);

        var reply = new ChatMessage("Собеседник", $"Получил: {text}", DateTime.Now, false);
        list.Add(reply);
        return reply;
    }
}