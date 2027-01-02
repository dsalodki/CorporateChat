using CorparateChat.Client.Models;
using CorparateChat.Client.Pages;
using Microsoft.Extensions.Http;
using System.Text.Json;

namespace CorporateChat.Services;

public class ApiChatService : IChatService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    public ApiChatService(IHttpClientFactory factory) => _http = factory.CreateClient("Server");

    public async Task<IReadOnlyList<ChatMessage>> GetAllMessagesAsync(int userId)
    {
        using var response = await _http.GetAsync($"api/allMessages/{userId}");
        await EnsureSuccessAsync(response);
        var json = await response.Content.ReadAsStringAsync();
        var result = System.Text.Json.JsonSerializer.Deserialize<PagedMessages>(json, _jsonOptions)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
        return result.Messages;

    }
    public async Task<(IReadOnlyList<ChatMessage> Messages, bool HasMore)> GetHistoryPagedAsync(int userId, int skip, int take)
    {
        using var response = await _http.GetAsync($"api/messages/{userId}?skip={skip}&take={take}");
        await EnsureSuccessAsync(response);
        var json = await response.Content.ReadAsStringAsync();
        var result = System.Text.Json.JsonSerializer.Deserialize<PagedMessages>(json, _jsonOptions)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ.");
        return (result.Messages, result.HasMore);
    }

    public async Task<ChatMessage> SendAsync(int userId, string text, DateTimeOffset? scheduledAt = null)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { RecipientId = userId, Text = text, ScheduledAt = scheduledAt?.ToString("o") });
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync("api/messages", content);
        await EnsureSuccessAsync(response);
        var responseJson = await response.Content.ReadAsStringAsync();
        return System.Text.Json.JsonSerializer.Deserialize<ChatMessage>(responseJson, _jsonOptions)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ на отправку сообщения.");
    }

    public async Task<ChatMessage> EditAsync(long messageId, string text)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { Text = text });
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PutAsync($"api/messages/{messageId}", content);
        await EnsureSuccessAsync(response);
        var responseJson = await response.Content.ReadAsStringAsync();
        return System.Text.Json.JsonSerializer.Deserialize<ChatMessage>(responseJson, _jsonOptions)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ при редактировании сообщения.");
    }

    public async Task<ChatMessage> UpdateScheduleAsync(long messageId, DateTimeOffset? scheduledAt)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { ScheduledAt = scheduledAt?.ToString("o") });
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PatchAsync($"api/messages/{messageId}/schedule", content);
        await EnsureSuccessAsync(response);
        var responseJson = await response.Content.ReadAsStringAsync();
        return System.Text.Json.JsonSerializer.Deserialize<ChatMessage>(responseJson, _jsonOptions)
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ при изменении расписания.");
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

        var json = await response.Content.ReadAsStringAsync();
        var error = System.Text.Json.JsonSerializer.Deserialize<ApiError>(json, _jsonOptions);
        throw new InvalidOperationException(error?.Message ?? "Не удалось выполнить запрос к серверу.");
    }
}

internal record PagedMessages(List<ChatMessage> Messages, bool HasMore);
