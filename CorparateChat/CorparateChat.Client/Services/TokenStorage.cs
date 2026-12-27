using Microsoft.JSInterop;

namespace CorporateChat.Services;

public interface ITokenStorage
{
    Task<string?> GetTokenAsync();
    Task SetTokenAsync(string token);
    Task ClearAsync();
}

public class TokenStorage : ITokenStorage
{
    private readonly IJSRuntime _js;
    private const string StorageKey = "auth_token";

    public TokenStorage(IJSRuntime js) => _js = js;

    public async Task<string?> GetTokenAsync()
        => await _js.InvokeAsync<string?>("localStorage.getItem", "auth_token");

    public async Task SetTokenAsync(string token)
        => await _js.InvokeVoidAsync("localStorage.setItem", "auth_token", token);

    public async Task ClearAsync()
        => await _js.InvokeVoidAsync("localStorage.removeItem", "auth_token");
}
