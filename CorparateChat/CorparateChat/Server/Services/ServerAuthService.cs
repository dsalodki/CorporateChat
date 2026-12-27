using System.Security.Claims;
using System.Text;
using CorparateChat.Client.Models;
using CorporateChat.Services;
using Microsoft.AspNetCore.Http;

namespace CorparateChat.Server.Services;

/// <summary>
/// IAuthService for SSR — reads JWT from cookie (browser sends it automatically).
/// The real implementation is provided by CustomAuthStateProvider in WASM.
/// </summary>
public class ServerAuthService : IAuthService
{
    private readonly IHttpContextAccessor _httpContext;

    public ServerAuthService(IHttpContextAccessor httpContext)
        => _httpContext = httpContext;

    public Task<User?> LoginAsync(string username, string password) => Task.FromResult<User?>(null);
    public Task RegisterAsync(string username, string displayName, string password) => Task.CompletedTask;
    public Task LogoutAsync() => Task.CompletedTask;

    public Task<User?> GetCurrentUserAsync()
        => Task.FromResult(ParseUserFromCookie());

    public bool IsAuthenticated()
    {
        var token = GetTokenFromCookie();
        return !string.IsNullOrEmpty(token);
    }

    public Task<string?> GetTokenAsync()
        => Task.FromResult(GetTokenFromCookie());

    public void ClearCache() { }

    private string? GetTokenFromCookie()
    {
        var context = _httpContext.HttpContext;
        if (context?.Request?.Cookies == null) return null;
        return context.Request.Cookies["auth_token"];
    }

    private User? ParseUserFromCookie()
    {
        var token = GetTokenFromCookie();
        if (string.IsNullOrEmpty(token)) return null;

        var parts = token.Split('.');
        if (parts.Length < 2) return null;

        var payload = parts[1];
        var json = Encoding.UTF8.GetString(Base64UrlDecode(payload));

        try
        {
            var doc = System.Text.Json.JsonDocument.Parse(json);
            const string NameClaim = "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name";
            var username = doc.RootElement.TryGetProperty(NameClaim, out var nm)
                ? nm.GetString()
                : doc.RootElement.TryGetProperty("unique_name", out var un)
                    ? un.GetString()
                    : null;
            var displayName = doc.RootElement.TryGetProperty("display_name", out var dn)
                ? dn.GetString()
                : username;

            return !string.IsNullOrEmpty(username)
                ? new User(0, username, displayName ?? username)
                : null;
        }
        catch
        {
            return null;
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
}
