using Microsoft.JSInterop;

namespace CorporateChat.Services;

public interface ICookieStorage
{
    Task SetTokenAsync(string token);
    Task ClearAsync();
}

public class CookieStorage : ICookieStorage
{
    private readonly IJSRuntime _js;
    private const string CookieName = "auth_token";

    public CookieStorage(IJSRuntime js) => _js = js;

    public async Task SetTokenAsync(string token)
        => await _js.InvokeVoidAsync("cookieStorage.setItem", CookieName, token, 30);

    public async Task ClearAsync()
        => await _js.InvokeVoidAsync("cookieStorage.removeItem", CookieName);
}
