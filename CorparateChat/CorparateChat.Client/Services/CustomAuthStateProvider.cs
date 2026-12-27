using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Components.Authorization;
using CorporateChat.Services;
using CorparateChat.Client.Models;

namespace CorparateChat.Client.Services;

public class CustomAuthStateProvider : AuthenticationStateProvider, IAuthService
{
    private readonly HttpClient _http;
    private readonly ITokenStorage _tokenStorage;
    private readonly ICookieStorage _cookieStorage;
    private User? _currentUser;
    private bool _currentUserLoaded;

    public CustomAuthStateProvider(IHttpClientFactory http, ITokenStorage tokenStorage, ICookieStorage cookieStorage)
    {
        _http = http.CreateClient("Server");
        _tokenStorage = tokenStorage;
        _cookieStorage = cookieStorage;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _tokenStorage.GetTokenAsync();
        if (string.IsNullOrEmpty(token))
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        var claims = ParseJwtClaims(token);
        var identity = new ClaimsIdentity(claims, "jwt");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    private static IEnumerable<Claim> ParseJwtClaims(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2)
            return Enumerable.Empty<Claim>();

        var payload = parts[1];
        var json = Encoding.UTF8.GetString(Base64UrlDecode(payload));

        try
        {
            var jsonDoc = System.Text.Json.JsonDocument.Parse(json);
            var claims = new List<Claim>();

            foreach (var prop in jsonDoc.RootElement.EnumerateObject())
            {
                var claimType = prop.Name switch
                {
                    "unique_name" => ClaimTypes.Name,
                    "name" => ClaimTypes.Name,
                    "nameidentifier" => ClaimTypes.NameIdentifier,
                    _ => prop.Name
                };

                var value = prop.Value.GetString();
                if (!string.IsNullOrEmpty(value))
                    claims.Add(new Claim(claimType, value));
            }

            return claims;
        }
        catch
        {
            return Enumerable.Empty<Claim>();
        }
    }

    private static byte[] Base64UrlDecode(string s)
    {
        var d = s.Replace('-', '+').Replace('_', '/');
        switch (d.Length % 4)
        {
            case 2: d += "=="; break;
            case 3: d += "="; break;
        }
        return Convert.FromBase64String(d);
    }

    public async Task<User?> LoginAsync(string username, string password)
    {
        using var response = await _http.PostAsJsonAsync("api/auth/login", new { username, password });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return null;

        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<LoginResult>()
            ?? throw new InvalidOperationException("Сервер вернул пустой ответ при входе.");

        _currentUser = result.User;
        _currentUserLoaded = true;
        await _tokenStorage.SetTokenAsync(result.Token);
        await _cookieStorage.SetTokenAsync(result.Token);
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
        return _currentUser;
    }

    private record LoginResult(User User, string Token);

    public async Task RegisterAsync(string username, string displayName, string password)
    {
        using var response = await _http.PostAsJsonAsync("api/auth/register", new { username, displayName, password });
        await EnsureSuccessAsync(response);
    }

    public async Task LogoutAsync()
    {
        _currentUser = null;
        _currentUserLoaded = true;
        await _tokenStorage.ClearAsync();
        await _cookieStorage.ClearAsync();
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    public async Task<User?> GetCurrentUserAsync()
    {
        if (_currentUserLoaded)
            return _currentUser;

        using var response = await _http.GetAsync("api/auth/me");
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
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

    public async Task<string?> GetTokenAsync() => await _tokenStorage.GetTokenAsync();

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
        catch (System.Text.Json.JsonException)
        {
            throw new InvalidOperationException("Не удалось выполнить запрос к серверу.");
        }
    }
}
