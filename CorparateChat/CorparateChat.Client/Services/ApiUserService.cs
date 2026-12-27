using Microsoft.Extensions.Http;
using System.Net.Http.Json;
using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public class ApiUserService : IUserService
{
    private readonly HttpClient _http;

    public ApiUserService(IHttpClientFactory factory) => _http = factory.CreateClient("Server");

    public async Task<IReadOnlyList<ChatUser>> GetUsersAsync()
    {
        using var response = await _http.GetAsync("api/users");
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<List<ChatUser>>()
            ?? throw new InvalidOperationException("Сервер вернул пустой список пользователей.");
    }

    public async Task<ChatUser?> GetUserAsync(int id)
    {
        using var response = await _http.GetAsync($"api/users/{id}");
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;

        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<ChatUser>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ о пользователе.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var error = await response.Content.ReadFromJsonAsync<ApiError>();
        throw new InvalidOperationException(error?.Message ?? "Не удалось выполнить запрос к серверу.");
    }
}
