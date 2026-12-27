using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public class AuthService : IAuthService
{
    private readonly HttpClient _http;
    private User? _currentUser;
    private bool _currentUserLoaded;

    public AuthService(HttpClient http) => _http = http;

    public async Task<User?> LoginAsync(string username, string password)
    {
        using var response = await _http.PostAsJsonAsync("api/auth/login", new { username, password });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        await EnsureSuccessAsync(response);
        _currentUser = await response.Content.ReadFromJsonAsync<User>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ при входе.");
        _currentUserLoaded = true;
        return _currentUser;
    }

    public async Task RegisterAsync(string username, string displayName, string password)
    {
        using var response = await _http.PostAsJsonAsync("api/auth/register", new { username, displayName, password });
        await EnsureSuccessAsync(response);
    }

    public async Task LogoutAsync()
    {
        try
        {
            using var response = await _http.PostAsync("api/auth/logout", content: null);
            await EnsureSuccessAsync(response);
        }
        catch
        {
            // Ignore errors — the cookie will be cleared on the next request
        }
        finally
        {
            _currentUser = null;
            _currentUserLoaded = true;
        }
    }

    public async Task<User?> GetCurrentUserAsync()
    {
        if (_currentUserLoaded)
            return _currentUser;

        using var response = await _http.GetAsync("api/auth/me");
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _currentUserLoaded = true;
            return null;
        }

        await EnsureSuccessAsync(response);
        _currentUser = await response.Content.ReadFromJsonAsync<User>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ о текущем пользователе.");
        _currentUserLoaded = true;
        return _currentUser;
    }

    public bool IsAuthenticated() => _currentUser is not null;

    public void ClearCache()
    {
        _currentUser = null;
        _currentUserLoaded = false;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        if (response.Content.Headers.ContentLength == 0)
            throw new InvalidOperationException("Сервер вернул пустой ответ.");

        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiError>();
            throw new InvalidOperationException(error?.Message ?? "Не удалось выполнить запрос к серверу.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("Не удалось выполнить запрос к серверу.");
        }
    }
}
