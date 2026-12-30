using CorparateChat.Client.Services;
using CorporateChat.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

namespace CorparateChat.Client
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);

            builder.Services.AddMudServices();

            builder.Services.AddSingleton<ITokenStorage, TokenStorage>();
            builder.Services.AddSingleton<ICookieStorage, CookieStorage>();
            builder.Services.AddSingleton<AuthMessageHandler>();

            builder.Services.AddHttpClient("Server", httpClient => httpClient.BaseAddress = new Uri(
                builder.HostEnvironment.BaseAddress))
                .AddHttpMessageHandler<AuthMessageHandler>();

            builder.Services.AddSingleton<CustomAuthStateProvider>();
            builder.Services.AddSingleton<IAuthService, CustomAuthStateProvider>();
            builder.Services.AddSingleton<AuthenticationStateProvider, CustomAuthStateProvider>();
            builder.Services.AddScoped<IChatService, ApiChatService>();
            builder.Services.AddScoped<IUserService, ApiUserService>();
            builder.Services.AddScoped<IFileUploadService, ApiFileUploadService>();
            builder.Services.AddSingleton<ISignalRChatService, SignalRChatService>();
            builder.Services.AddSingleton<IPresenceClientService, PresenceClientService>();

            builder.Services.AddAuthorizationCore();
            builder.Services.AddCascadingAuthenticationState();

            await builder.Build().RunAsync();
        }
    }
}
