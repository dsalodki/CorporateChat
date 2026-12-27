using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;

namespace CorparateChat.Server.Services;

public class ServerAuthStateProvider : AuthenticationStateProvider
{
    private readonly IHttpContextAccessor _httpContext;

    public ServerAuthStateProvider(IHttpContextAccessor httpContext)
        => _httpContext = httpContext;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = GetToken();
        if (string.IsNullOrEmpty(token))
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        var claims = ParseJwtClaims(token);
        var identity = new ClaimsIdentity(claims, "jwt");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    private string? GetToken()
    {
        var context = _httpContext.HttpContext;
        return context?.Request?.Cookies["auth_token"];
    }

    private static IEnumerable<Claim> ParseJwtClaims(string token)
    {
        var parts = token.Split('.');
        if (parts.Length < 2) return Enumerable.Empty<Claim>();

        var payload = parts[1];
        var json = Encoding.UTF8.GetString(Base64UrlDecode(payload));

        try
        {
            var doc = System.Text.Json.JsonDocument.Parse(json);
            var claims = new List<Claim>();

            foreach (var prop in doc.RootElement.EnumerateObject())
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
}
