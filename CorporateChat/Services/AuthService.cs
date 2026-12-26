using System.Security.Cryptography;
using System.Text;
using CorporateChat.Models;
using Microsoft.JSInterop;

namespace CorporateChat.Services;

public class AuthService : IAuthService
{
    private const string UsersKey = "chat_users";
    private const string CurrentUserKey = "chat_current_user";
    private readonly IJSRuntime _js;
    private User? _currentUser;

    public AuthService(IJSRuntime js) => _js = js;

    private async Task<List<User>> LoadUsersAsync()
    {
        var json = await _js.InvokeAsync<string?>("localStorage.getItem", UsersKey);
        return string.IsNullOrWhiteSpace(json) ? new() : System.Text.Json.JsonSerializer.Deserialize<List<User>>(json) ?? new();
    }

    private async Task SaveUsersAsync(List<User> users)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(users);
        await _js.InvokeVoidAsync("localStorage.setItem", UsersKey, json);
    }

    private static string HashPassword(string password)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password)));
    }

    public async Task<User?> LoginAsync(string username, string password)
    {
        var users = await LoadUsersAsync();
        var hash = HashPassword(password);
        var user = users.FirstOrDefault(u => u.Username == username && u.PasswordHash == hash);
        if (user is not null)
        {
            _currentUser = user;
            await _js.InvokeVoidAsync("localStorage.setItem", CurrentUserKey, user.Username);
        }
        return user;
    }

    public async Task RegisterAsync(string username, string displayName, string password)
    {
        var users = await LoadUsersAsync();
        if (users.Any(u => u.Username == username))
            throw new InvalidOperationException("Пользователь с таким именем уже существует.");

        var user = new User(username, displayName, HashPassword(password));
        users.Add(user);
        await SaveUsersAsync(users);
    }

    public async Task LogoutAsync()
    {
        _currentUser = null;
        await _js.InvokeVoidAsync("localStorage.removeItem", CurrentUserKey);
    }

    public async Task<User?> GetCurrentUserAsync()
    {
        if (_currentUser is not null) return _currentUser;

        var username = await _js.InvokeAsync<string?>("localStorage.getItem", CurrentUserKey);
        if (string.IsNullOrWhiteSpace(username)) return null;

        var users = await LoadUsersAsync();
        _currentUser = users.FirstOrDefault(u => u.Username == username);
        return _currentUser;
    }

    public bool IsAuthenticated() => _currentUser is not null;

    public void ClearCache() => _currentUser = null;
}
