using CorparateChat.Client.Models;
using CorparateChat.Client.Pages;
using Microsoft.Extensions.Http;
using System.Net.Http.Json;

namespace CorporateChat.Services;

public class ApiChatService : IChatService
{
    private readonly HttpClient _http;

    public ApiChatService(IHttpClientFactory factory) => _http = factory.CreateClient("Server");

    public async Task<IReadOnlyList<ChatMessage>> GetAllMessagesAsync(int userId)
    {
        using var response = await _http.GetAsync($"api/allMessages/{userId}");
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<PagedMessages>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
        return result.Messages;

    }
    public async Task<(IReadOnlyList<ChatMessage> Messages, bool HasMore)> GetHistoryPagedAsync(int userId, int skip, int take)
    {
        using var response = await _http.GetAsync($"api/messages/{userId}?skip={skip}&take={take}");
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<PagedMessages>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
        return (result.Messages, result.HasMore);
    }

    public async Task<ChatMessage> SendAsync(int userId, string text)
    {
        using var response = await _http.PostAsJsonAsync("api/messages", new { RecipientId = userId, Text = text });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ChatMessage>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ на отправку сообщения.");
    }

    public async Task<ChatMessage> EditAsync(long messageId, string text)
    {
        using var response = await _http.PutAsJsonAsync($"api/messages/{messageId}", new { Text = text });
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ChatMessage>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ при редактировании сообщения.");
    }

    public async Task DeleteAsync(long messageId)
    {
        using var response = await _http.DeleteAsync($"api/messages/{messageId}");
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return;
        await EnsureSuccessAsync(response);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        throw new InvalidOperationException(error?.Message ?? "Не удалось выполнить запрос к серверу.");
    }
}

internal record PagedMessages(List<ChatMessage> Messages, bool HasMore);
