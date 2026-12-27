using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public interface IAuthService
{
    Task<User?> LoginAsync(string username, string password);
    Task RegisterAsync(string username, string displayName, string password);
    Task LogoutAsync();
    Task<User?> GetCurrentUserAsync();
    bool IsAuthenticated();
    Task<string?> GetTokenAsync();
}
