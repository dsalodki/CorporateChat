using CorparateChat.Client.Models;
using CorparateChat.Client.Pages;
using CorparateChat.Components;
using CorporateChat.Server.Data;
using CorporateChat.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using System.Security.Claims;

namespace CorparateChat
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddMudServices();

            builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.Configuration["URLS"]!.Split(';')[0]) });

            //builder.Services.AddHttpClient("Server.", httpClient => httpClient.BaseAddress = new Uri(
            //    builder.Configuration["URLS"]!.Split(';')[0]));

            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IChatService, ApiChatService>();
            builder.Services.AddScoped<IUserService, ApiUserService>();

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveWebAssemblyComponents();

            var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

            builder.Services.AddDbContext<ChatDbContext>(options => options.UseNpgsql(connectionString));
            builder.Services.AddScoped<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();
            builder.Services
                .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.Cookie.Name = "CorporateChat.Session";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                        ? CookieSecurePolicy.SameAsRequest
                        : CookieSecurePolicy.Always;
                    options.ExpireTimeSpan = TimeSpan.FromDays(14);
                    options.SlidingExpiration = true;
                    options.Events.OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    };
                    options.Events.OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    };
                });
            builder.Services.AddAuthorization();


            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseWebAssemblyDebugging();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
            app.UseHttpsRedirection();

            app.UseAntiforgery();

            await using (var scope = app.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
                var options = db.Database.GetDbConnection().ConnectionString;
                await db.Database.EnsureCreatedAsync();
            }

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapPost("/api/auth/register", async Task<IResult> (
                RegisterRequest request,
                ChatDbContext db,
                IPasswordHasher<UserEntity> passwordHasher) =>
            {
                var username = request.Username?.Trim();
                var displayName = request.DisplayName?.Trim();
                var password = request.Password;

                if (string.IsNullOrWhiteSpace(username) || username.Length > 64 ||
                    string.IsNullOrWhiteSpace(displayName) || displayName.Length > 100 ||
                    string.IsNullOrWhiteSpace(password) || password.Length < 4 || password.Length > 256)
                    return Results.BadRequest(new ApiError("Проверьте имя пользователя, отображаемое имя и пароль."));

                var normalizedUsername = username.ToUpperInvariant();
                if (await db.Users.AnyAsync(user => user.NormalizedUsername == normalizedUsername))
                    return Results.BadRequest(new ApiError("Пользователь с таким именем уже существует."));

                var user = new UserEntity
                {
                    Username = username,
                    NormalizedUsername = normalizedUsername,
                    DisplayName = displayName
                };
                user.PasswordHash = passwordHasher.HashPassword(user, password);
                db.Users.Add(user);
                await db.SaveChangesAsync();

                return Results.Ok(new User(user.Id, user.Username, user.DisplayName));
            }).AllowAnonymous();

            app.MapPost("/api/auth/login", async Task<IResult> (
                LoginRequest request,
                ChatDbContext db,
                IPasswordHasher<UserEntity> passwordHasher,
                HttpContext context) =>
            {
                var normalizedUsername = request.Username?.Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(normalizedUsername))
                    return Results.Unauthorized();

                var user = await db.Users.SingleOrDefaultAsync(entity => entity.NormalizedUsername == normalizedUsername);
                if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "")
                    == PasswordVerificationResult.Failed)
                    return Results.Unauthorized();

                var claims = new[]
                {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Username),
        new Claim("display_name", user.DisplayName)
    };
                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

                return Results.Ok(new User(user.Id, user.Username, user.DisplayName));
            }).AllowAnonymous();

            app.MapPost("/api/auth/logout", async (HttpContext context) =>
            {
                await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.Ok();
            }).AllowAnonymous();

            app.MapGet("/api/auth/me", async Task<IResult> (ClaimsPrincipal principal, ChatDbContext db) =>
            {
                var userId = GetUserId(principal);
                var user = await db.Users.FindAsync(userId);
                return user is null
                    ? Results.Unauthorized()
                    : Results.Ok(new User(user.Id, user.Username, user.DisplayName));
            }).RequireAuthorization();

            app.MapGet("/api/users", async (ClaimsPrincipal principal, ChatDbContext db) =>
            {
                var currentUserId = GetUserId(principal);
                return await db.Users
                    .Where(user => user.Id != currentUserId)
                    .OrderBy(user => user.DisplayName)
                    .Select(user => new ChatUser(user.Id, user.DisplayName, "Сотрудник", false))
                    .ToListAsync();
            }).RequireAuthorization();

            app.MapGet("/api/users/{id:int}", async Task<IResult> (int id, ClaimsPrincipal principal, ChatDbContext db) =>
            {
                var currentUserId = GetUserId(principal);
                var user = await db.Users
                    .Where(entity => entity.Id == id && entity.Id != currentUserId)
                    .Select(entity => new ChatUser(entity.Id, entity.DisplayName, "Сотрудник", false))
                    .SingleOrDefaultAsync();
                return user is null ? Results.NotFound() : Results.Ok(user);
            }).RequireAuthorization();

            app.MapGet("/api/messages/{recipientId:int}", async Task<IResult> (
                int recipientId,
                ClaimsPrincipal principal,
                ChatDbContext db) =>
            {
                var currentUserId = GetUserId(principal);
                if (!await db.Users.AnyAsync(user => user.Id == recipientId && user.Id != currentUserId))
                    return Results.NotFound();

                var messages = await db.Messages
                    .Where(message =>
                        (message.SenderId == currentUserId && message.RecipientId == recipientId) ||
                        (message.SenderId == recipientId && message.RecipientId == currentUserId))
                    .OrderBy(message => message.SentAt)
                    .ThenBy(message => message.Id)
                    .Select(message => new ChatMessage(
                        message.SenderId == currentUserId ? "Вы" : message.Sender.DisplayName,
                        message.Text,
                        message.SentAt,
                        message.SenderId == currentUserId))
                    .ToListAsync();

                return Results.Ok(messages);
            }).RequireAuthorization();

            app.MapPost("/api/messages", async Task<IResult> (
                SendMessageRequest request,
                ClaimsPrincipal principal,
                ChatDbContext db) =>
            {
                var currentUserId = GetUserId(principal);
                var text = request.Text?.Trim();
                if (string.IsNullOrWhiteSpace(text) || text.Length > 4000)
                    return Results.BadRequest(new ApiError("Сообщение должно содержать от 1 до 4000 символов."));
                if (request.RecipientId == currentUserId ||
                    !await db.Users.AnyAsync(user => user.Id == request.RecipientId))
                    return Results.NotFound(new ApiError("Получатель не найден."));

                var message = new ChatMessageEntity
                {
                    SenderId = currentUserId,
                    RecipientId = request.RecipientId,
                    Text = text,
                    SentAt = DateTime.UtcNow
                };
                db.Messages.Add(message);
                await db.SaveChangesAsync();

                return Results.Ok(new ChatMessage("Вы", message.Text, message.SentAt, true));
            }).RequireAuthorization();

            app.MapStaticAssets();
            app.MapRazorComponents<App>()
                .AddInteractiveWebAssemblyRenderMode()
                .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);

            app.Run();
        }

        static int GetUserId(ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

        internal record RegisterRequest(string? Username, string? DisplayName, string? Password);
        internal record LoginRequest(string? Username, string? Password);
        internal record SendMessageRequest(int RecipientId, string? Text);
    }
}
