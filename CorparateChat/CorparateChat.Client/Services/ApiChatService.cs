using Microsoft.Extensions.Http;
using System.Net.Http.Json;
using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public class ApiChatService : IChatService
{
    private readonly HttpClient _http;

    public ApiChatService(IHttpClientFactory factory) => _http = factory.CreateClient("Server");

    public async Task<IReadOnlyList<ChatMessage>> GetHistoryAsync(int userId)
    {
        using var response = await _http.GetAsync($"api/messages/{userId}");
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<List<ChatMessage>>()
            ?? throw new InvalidOperationException("Сервер вернул пустую историю сообщений.");
    }

    public async Task<ChatMessage> SendAsync(int userId, string text)
    {
        using var response = await _http.PostAsJsonAsync("api/messages", new { RecipientId = userId, Text = text });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ChatMessage>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ на отправку сообщения.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        throw new InvalidOperationException(error?.Message ?? "Не удалось выполнить запрос к серверу.");
    }
}
