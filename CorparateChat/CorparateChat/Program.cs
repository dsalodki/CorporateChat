using Amazon.Runtime;
using Amazon.S3;
using CorparateChat.Client.Models;
using CorparateChat.Components;
using CorparateChat.Server.Hubs;
using CorparateChat.Server.Services;
using CorporateChat.Server.Data;
using CorporateChat.Server.Services;
using CorporateChat.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MudBlazor.Services;
using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace CorparateChat
{
    public class Program
    {
        private static string _keysPath = string.Empty;

        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddSingleton<IAmazonS3>(_ =>
            {
                var cfg = new AmazonS3Config
                {
                    ServiceURL = "http://localhost:3900",
                    ForcePathStyle = true,
                    AuthenticationRegion = "garage",
                    RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                    ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
                };
                return new AmazonS3Client(
                    new BasicAWSCredentials("GK55e9f12a78a3381d8e940a49", "32226ef599762592ad468c8f62b75a42f002ea7523ad2192f509c95d52b161a2"), cfg);
            });

            builder.Services.AddMudServices();

            //builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.Configuration["URLS"]!.Split(';')[0]) });

            builder.Services.AddHttpClient("Server", httpClient => httpClient.BaseAddress = new Uri(
                builder.Configuration["URLS"]!.Split(';')[0]));

            builder.Services.AddScoped<IAuthService, Server.Services.ServerAuthService>();
            builder.Services.AddScoped<IChatService, Server.Services.ServerChatService>();
            builder.Services.AddScoped<IUserService, Server.Services.ServerUserService>();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider, Server.Services.ServerAuthStateProvider>();
            builder.Services.AddSingleton<IPresenceClientService, PresenceClientService>();

            // Add services to the container.
            builder.Services.AddRazorComponents()
                .AddInteractiveWebAssemblyComponents()
                .AddAuthenticationStateSerialization();

            var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

            builder.Services.AddDbContext<ChatDbContext>(options =>
                options.UseNpgsql(connectionString, npgsqlOptions =>
                    npgsqlOptions.CommandTimeout(10)));
            builder.Services.AddScoped<IPasswordHasher<UserEntity>, PasswordHasher<UserEntity>>();

            _keysPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CorporateChat", "DataProtection-Keys");

            if (!Directory.Exists(_keysPath)){
                Directory.CreateDirectory(_keysPath);
            }

            var jwtKeyPath = Path.Combine(_keysPath, "jwt-key.txt");
            string jwtKey;
            if (File.Exists(jwtKeyPath))
            {
                jwtKey = File.ReadAllText(jwtKeyPath);
            }
            else
            {
                using var rng = RandomNumberGenerator.Create();
                var bytes = new byte[64];
                rng.GetBytes(bytes);
                jwtKey = Convert.ToBase64String(bytes);
                File.WriteAllText(jwtKeyPath, jwtKey);
            }

            var key = Encoding.UTF8.GetBytes(jwtKey);
            builder.Services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(key)
                    };
                });

            builder.Services.AddAuthorization();
            builder.Services.AddCascadingAuthenticationState();

            builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CorporateChat", "DataProtection-Keys")))
    .SetApplicationName("CorporateChat");

            builder.Services.AddSignalR();
            builder.Services.AddSingleton<IPresenceService, PresenceService>();
            builder.Services.AddScoped<ServerFileUploadService>();
            builder.Services.AddHostedService<ScheduledMessageDispatcher>();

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
            //app.UseHttpsRedirection();

            app.UseAntiforgery();

            // Ensure database is created at startup (non-blocking check)
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
                if (!await db.Database.CanConnectAsync())
                {
                    await db.Database.EnsureCreatedAsync();
                }
            }
            catch
            {
                // Database creation failed - will be retried on first request
            }

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapPost("/api/auth/register", async Task<IResult> (
                RegisterRequest request,
                ChatDbContext db,
                IPasswordHasher<UserEntity> passwordHasher,
                HttpContext context) =>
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

                var claims = new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username),
                    new Claim("display_name", user.DisplayName)
                };
                var token = CreateJwtToken(claims);

                return Results.Ok(new { user = new User(user.Id, user.Username, user.DisplayName), token });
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

                var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(entity => entity.NormalizedUsername == normalizedUsername);
                if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "")
                    == PasswordVerificationResult.Failed)
                    return Results.Unauthorized();

                var claims = new[]
        {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Username),
        new Claim("display_name", user.DisplayName)
    };
                var token = CreateJwtToken(claims);

                return Results.Ok(new { user = new User(user.Id, user.Username, user.DisplayName), token });
            }).AllowAnonymous();

            app.MapGet("/api/auth/me", async Task<IResult> (ClaimsPrincipal principal, ChatDbContext db) =>
            {
                var userId = GetUserId(principal);
                var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x=>x.Id == userId);
                return user is null
                    ? Results.Unauthorized()
                    : Results.Ok(new User(user.Id, user.Username, user.DisplayName));
            }).RequireAuthorization();

            app.MapGet("/api/users", async (ClaimsPrincipal principal, ChatDbContext db, IPresenceService presenceService) =>
            {
                var currentUserId = GetUserId(principal);
                var statuses = presenceService.GetAllStatuses();
                var users = await db.Users
                    .Where(user => user.Id != currentUserId)
                    .OrderBy(user => user.DisplayName)
                    .Select(user => new { user.Id, user.DisplayName })
                    .ToListAsync();
                return users
                    .Select(u => new ChatUser(
                        u.Id,
                        u.DisplayName,
                        "Сотрудник",
                        statuses.TryGetValue(u.Id.ToString(), out var online) && online))
                    .ToList();
            }).RequireAuthorization();

            app.MapGet("/api/users/{id:int}", async Task<IResult> (int id, ClaimsPrincipal principal, ChatDbContext db, IPresenceService presenceService) =>
            {
                var currentUserId = GetUserId(principal);
                var statuses = presenceService.GetAllStatuses();
                var user = await db.Users
                    .Where(entity => entity.Id == id && entity.Id != currentUserId)
                    .Select(entity => new { entity.Id, entity.DisplayName })
                    .SingleOrDefaultAsync();
                if (user is null) return Results.NotFound();
                return Results.Ok(new ChatUser(
                    user.Id,
                    user.DisplayName,
                    "Сотрудник",
                    statuses.TryGetValue(user.Id.ToString(), out var online) && online));
            }).RequireAuthorization();

            
            app.MapGet("/api/allMessages/{recipientId:int}", async Task<IResult> (
                int recipientId,
                ClaimsPrincipal principal,
                ChatDbContext db
                ) =>
            {
                var currentUserId = GetUserId(principal);
                if (!await db.Users.AnyAsync(user => user.Id == recipientId && user.Id != currentUserId))
                    return Results.NotFound();

                var query = db.Messages
                    .Where(message =>
                        (message.SenderId == currentUserId && message.RecipientId == recipientId) ||
                        (message.SenderId == recipientId && message.RecipientId == currentUserId))
                    .Where(message => !(message.ScheduledAt.HasValue && message.ScheduledAt > DateTimeOffset.UtcNow && message.RecipientId == currentUserId))
                    .OrderByDescending(message => message.SentAt)
                    .ThenByDescending(message => message.Id)
                    .Include(m => m.Files);

                var messages = await query
                    .Select(message => new ChatMessage(
                        message.Id,
                        message.SenderId == currentUserId ? "Вы" : message.Sender.DisplayName,
                        message.Text,
                        message.SentAt,
                        message.SenderId == currentUserId,
                        message.RecipientId,
                        message.Files.Count > 0 ? message.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList() : null,
                        message.ScheduledAt))
                    .ToListAsync();

                return Results.Ok(new { messages });
            }).RequireAuthorization();

            app.MapGet("/api/messages/{recipientId:int}", async Task<IResult> (
                int recipientId,
                ClaimsPrincipal principal,
                ChatDbContext db,
                int skip = 0,
                int take = 100) =>
            {
                var currentUserId = GetUserId(principal);
                if (!await db.Users.AnyAsync(user => user.Id == recipientId && user.Id != currentUserId))
                    return Results.NotFound();

                var query = db.Messages
                    .Where(message =>
                        (message.SenderId == currentUserId && message.RecipientId == recipientId) ||
                        (message.SenderId == recipientId && message.RecipientId == currentUserId))
                    .Where(message => !(message.ScheduledAt.HasValue && message.ScheduledAt > DateTimeOffset.UtcNow && message.RecipientId == currentUserId))
                    .OrderByDescending(message => message.SentAt)
                    .ThenByDescending(message => message.Id)
                    .Skip(skip)
                    .Take(take)
                    .Include(m => m.Files);

                var messages = await query
                    .Select(message => new ChatMessage(
                        message.Id,
                        message.SenderId == currentUserId ? "Вы" : message.Sender.DisplayName,
                        message.Text,
                        message.SentAt,
                        message.SenderId == currentUserId,
                        message.RecipientId,
                        message.Files.Count > 0 ? message.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList() : null,
                        message.ScheduledAt))
                    .ToListAsync();

                var total = await db.Messages
                    .CountAsync(message =>
                        (message.SenderId == currentUserId && message.RecipientId == recipientId) ||
                        (message.SenderId == recipientId && message.RecipientId == currentUserId) &&
                        !(message.ScheduledAt.HasValue && message.ScheduledAt > DateTimeOffset.UtcNow && message.RecipientId == currentUserId));

                return Results.Ok(new { messages, hasMore = skip + messages.Count < total });
            }).RequireAuthorization();

            app.MapPost("/api/messages", async Task<IResult> (
                SendMessageRequest request,
                ClaimsPrincipal principal,
                ChatDbContext db,
                IHubContext<ChatHub> chatHub) =>
            {
                var currentUserId = GetUserId(principal);
                var text = request.Text?.Trim();
                if (string.IsNullOrWhiteSpace(text) || text.Length > 4000)
                    return Results.BadRequest(new ApiError("Сообщение должно содержать от 1 до 4000 символов."));
                if (request.RecipientId == currentUserId ||
                    !await db.Users.AnyAsync(user => user.Id == request.RecipientId))
                    return Results.NotFound(new ApiError("Получатель не найден."));

                DateTimeOffset? scheduledAt = null;
                if (!string.IsNullOrWhiteSpace(request.ScheduledAt))
                {
                    scheduledAt = DateTimeOffset.Parse(request.ScheduledAt).ToUniversalTime();
                    if (scheduledAt <= DateTimeOffset.UtcNow)
                        return Results.BadRequest(new ApiError("Время отправки должно быть в будущем."));
                }

                var message = new ChatMessageEntity
                {
                    SenderId = currentUserId,
                    RecipientId = request.RecipientId,
                    Text = text,
                    SentAt = DateTimeOffset.UtcNow,
                    ScheduledAt = scheduledAt
                };
                db.Messages.Add(message);
                await db.SaveChangesAsync();

                var sentMessage = new ChatMessage(message.Id, "Вы", message.Text, message.SentAt, true, request.RecipientId, null, scheduledAt);

                // If not scheduled, send immediately; otherwise wait for dispatcher
                if (scheduledAt is null)
                {
                    var recipientUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.RecipientId);
                    var receivedMessage = new ChatMessage(message.Id, recipientUser?.DisplayName ?? "Unknown", message.Text, message.SentAt, false, currentUserId);
                    await chatHub.Clients.Group($"user:{request.RecipientId}").SendAsync("ReceiveMessage", receivedMessage);
                }

                return Results.Ok(sentMessage);
            }).RequireAuthorization();

            app.MapPut("/api/messages/{id:int}", async Task<IResult> (
                int id,
                EditMessageRequest request,
                ClaimsPrincipal principal,
                ChatDbContext db,
                IHubContext<ChatHub> chatHub) =>
            {
                var currentUserId = GetUserId(principal);
                var text = request.Text?.Trim();
                if (string.IsNullOrWhiteSpace(text) || text.Length > 4000)
                    return Results.BadRequest(new ApiError("Сообщение должно содержать от 1 до 4000 символов."));

                var message = await db.Messages
                    .FirstOrDefaultAsync(m => m.Id == id && m.SenderId == currentUserId);
                if (message is null)
                    return Results.NotFound(new ApiError("Сообщение не найдено или у вас нет прав на его редактирование."));

                message.Text = text;
                await db.SaveChangesAsync();

                // Reload message with files
                var updated = await db.Messages
                    .Include(m => m.Files)
                    .FirstOrDefaultAsync(m => m.Id == id);

                // Notify both sender and recipient that the message was edited
                var editPayload = updated is not null && updated.Files.Count > 0
                    ? (object)new { MessageId = id, Text = text, Time = updated.SentAt,
                            Files = updated.Files.Select(f => new { f.Id, f.FileName, f.Url, f.Size, f.ContentType }).ToList() }
                    : (object)new { MessageId = id, Text = text, Time = updated?.SentAt ?? message.SentAt, Files = (List<object>)null };
                await chatHub.Clients.Group($"user:{currentUserId}").SendAsync("MessageEdited", editPayload);
                await chatHub.Clients.Group($"user:{message.RecipientId}").SendAsync("MessageEdited", editPayload);

                if (updated is null)
                    return Results.Ok(new ChatMessage(id, "Вы", text, message.SentAt, true, message.RecipientId, null, null));

                return Results.Ok(new ChatMessage(
                    updated.Id,
                    "Вы",
                    updated.Text,
                    updated.SentAt,
                    true,
                    updated.RecipientId,
                    updated.Files.Count > 0
                        ? updated.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList()
                        : null,
                    null));

            }).RequireAuthorization();

            app.MapPatch("/api/messages/{id:int}/schedule", async Task<IResult> (
                int id,
                UpdateScheduleRequest request,
                ClaimsPrincipal principal,
                ChatDbContext db,
                IHubContext<ChatHub> chatHub) =>
            {
                var currentUserId = GetUserId(principal);
                var message = await db.Messages
                    .FirstOrDefaultAsync(m => m.Id == id && m.SenderId == currentUserId);
                if (message is null)
                    return Results.NotFound(new ApiError("Сообщение не найдено или у вас нет прав на его изменение."));

                var scheduledAt = request.ScheduledAt?.Trim();
                if (!string.IsNullOrWhiteSpace(scheduledAt))
                {
                    var parsed = DateTimeOffset.Parse(scheduledAt).ToUniversalTime();
                    if (parsed <= DateTimeOffset.UtcNow)
                        return Results.BadRequest(new ApiError("Время отправки должно быть в будущем."));
                    message.ScheduledAt = parsed;
                }
                else
                {
                    message.ScheduledAt = null;
                }
                await db.SaveChangesAsync();

                var updated = await db.Messages
                    .Include(m => m.Files)
                    .FirstOrDefaultAsync(m => m.Id == id);

                var payload = updated is not null && updated.Files.Count > 0
                    ? (object)new { MessageId = id, Text = updated.Text, Time = updated.SentAt,
                            Files = updated.Files.Select(f => new { f.Id, f.FileName, f.Url, f.Size, f.ContentType }).ToList(),
                            ScheduledAt = updated.ScheduledAt?.ToString("o") }
                    : (object)new { MessageId = id, Text = updated?.Text, Time = updated?.SentAt ?? message.SentAt,
                            Files = (List<object>)null, ScheduledAt = updated?.ScheduledAt?.ToString("o") };
                await chatHub.Clients.Group($"user:{currentUserId}").SendAsync("MessageEdited", payload);
                await chatHub.Clients.Group($"user:{message.RecipientId}").SendAsync("MessageEdited", payload);

                if (updated is null)
                    return Results.Ok(new ChatMessage(id, "Вы", message.Text, message.SentAt, true, message.RecipientId, null, message.ScheduledAt));

                return Results.Ok(new ChatMessage(
                    updated.Id,
                    "Вы",
                    updated.Text,
                    updated.SentAt,
                    true,
                    updated.RecipientId,
                    updated.Files.Count > 0
                        ? updated.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList()
                        : null,
                    updated.ScheduledAt));
            }).RequireAuthorization();

            app.MapDelete("/api/messages/{id:int}", async Task<IResult> (
                int id,
                ClaimsPrincipal principal,
                ChatDbContext db,
                IAmazonS3 s3Client,
                IHubContext<ChatHub> chatHub) =>
            {
                var currentUserId = GetUserId(principal);
                var message = await db.Messages
                    .Include(m => m.Files)
                    .FirstOrDefaultAsync(m => m.Id == id && m.SenderId == currentUserId);
                if (message is null)
                    return Results.NotFound(new ApiError("Сообщение не найдено или у вас нет прав на его удаление."));

                // Delete associated files from S3
                foreach (var file in message.Files)
                {
                    try
                    {
                        await s3Client.DeleteObjectAsync("files", file.StorageKey);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Delete] Failed to delete S3 file '{file.StorageKey}': {ex.Message}");
                    }
                }

                var recipientId = message.RecipientId;
                db.Messages.Remove(message);
                await db.SaveChangesAsync();

                // Notify both sender and recipient that the message was deleted
                await chatHub.Clients.Group($"user:{currentUserId}").SendAsync("MessageDeletedelete", id);
                await chatHub.Clients.Group($"user:{recipientId}").SendAsync("MessageDeleted", id);

                return Results.Ok();
            }).RequireAuthorization();

            // File upload endpoint - reads form data manually to avoid antiforgery validation
            // (antiforgery is designed for cookie auth, not JWT)
            app.MapPost("/api/files/upload", async Task<IResult> (
                HttpContext http,
                ClaimsPrincipal principal,
                ChatDbContext db,
                ServerFileUploadService fileUploadService,
                IHubContext<ChatHub> chatHub,
                ILogger<Program> logger) =>
            {
                await http.Request.ReadFormAsync();
                var form = http.Request.Form;
                var files = form.Files.GetFiles("files").ToList();
                var recipientId = int.Parse(form["RecipientId"]);
                var text = form["Text"].ToString() ?? "";

                var currentUserId = GetUserId(principal);
                var userId = currentUserId.ToString();
                logger.LogInformation("[Files] Upload requested: {fileCount} files, recipient={recipientId}", files?.Count ?? 0, recipientId);

                if (files == null || files.Count == 0)
                    return Results.BadRequest(new ApiError("Необходимо выбрать хотя бы один файл."));

                //if (!await db.Users.AnyAsync(user => user.Id == recipientId))
                //    return Results.NotFound(new ApiError("Получатель не найден."));

                // Create a message with file names in the text
                var fileNames = string.Join(", ", files.Select(f => f.FileName));
                var message = new ChatMessageEntity
                {
                    SenderId = currentUserId,
                    RecipientId = recipientId,
                    Text = text,// + $"📎 {fileNames}",
                    SentAt = DateTimeOffset.UtcNow
                };
                db.Messages.Add(message);
                await db.SaveChangesAsync();
                logger.LogInformation("[Files] Message created: Id={messageId}", message.Id);

                // Upload files and link them to the message
                var results = await fileUploadService.UploadFilesAsync(files, userId, message.Id);
                await db.SaveChangesAsync();
                logger.LogInformation("[Files] {fileCount} files saved to DB for message {messageId}", results.Count, message.Id);

                // Refresh message with files from DB
                var savedMessage = await db.Messages
                    .Include(m => m.Files)
                    .FirstOrDefaultAsync(m => m.Id == message.Id);
                logger.LogInformation("[Files] Refreshed message: Id={messageId}, FilesCount={filesCount}", savedMessage?.Id, savedMessage?.Files.Count ?? 0);

                var sentMessage = new ChatMessage(
                    savedMessage.Id,
                    "Вы",
                    savedMessage.Text,
                    savedMessage.SentAt,
                    true,
                    recipientId,
                    savedMessage.Files.Count > 0
                        ? savedMessage.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList()
                        : null,
                    null);
                logger.LogInformation("[Files] Sent message files: {files}", string.Join(", ", savedMessage.Files.Select(f => $"Id={f.Id}")));

                // Notify the recipient
                var recipientUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == recipientId);
                var receivedMessage = new ChatMessage(
                    savedMessage.Id,
                    recipientUser?.DisplayName ?? "Unknown",
                    savedMessage.Text,
                    savedMessage.SentAt,
                    false,
                    currentUserId,
                    savedMessage.Files.Count > 0
                        ? savedMessage.Files.Select(f => new FileUploadResult { Id = f.Id, FileName = f.FileName, Url = f.Url, Size = f.Size, ContentType = f.ContentType }).ToList()
                        : null,
                    null);
                await chatHub.Clients.Group($"user:{recipientId}").SendAsync("ReceiveMessage", receivedMessage);
                logger.LogInformation("[Files] Notified recipient {recipientId}", recipientId);

                return Results.Ok(sentMessage);
            }).RequireAuthorization();

            // File download endpoint - only sender and recipient of the message can download
            app.MapGet("/api/files/download/{fileId:long}", async Task<IResult> (
                long fileId,
                string? token,
                IAmazonS3 s3Client,
                ChatDbContext db,
                ILogger<Program> logger) =>
            {
                // Validate JWT token from query parameter
                if (string.IsNullOrWhiteSpace(token))
                    return Results.Unauthorized();

                int currentUserId;
                try
                {
                    var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                    var jwtToken = handler.ReadJwtToken(token);
                    var userIdClaim = jwtToken.Claims.First(c => c.Type == ClaimTypes.NameIdentifier);
                    currentUserId = int.Parse(userIdClaim.Value);
                }
                catch
                {
                    return Results.Unauthorized();
                }

                logger.LogInformation("[Files] Download requested: fileId={fileId}, user={userId}", fileId, currentUserId);

                var fileEntity = await db.MessageFiles
                    .Include(f => f.Message)
                    .FirstOrDefaultAsync(f => f.Id == fileId);

                if (fileEntity is null)
                    return Results.NotFound(new ApiError("Файл не найден."));

                var message = fileEntity.Message;
                if (message.SenderId != currentUserId && message.RecipientId != currentUserId)
                    return Results.Forbid();

                logger.LogInformation("[Files] Downloading: fileId={fileId}, storageKey={storageKey}", fileId, fileEntity.StorageKey);

                // Use the configured S3 client to download the file
                try
                {
                    var getRequest = new Amazon.S3.Model.GetObjectRequest
                    {
                        BucketName = "files",
                        Key = fileEntity.StorageKey
                    };

                    var response = await s3Client.GetObjectAsync(getRequest);
                    var stream = response.ResponseStream;
                    return Results.File(stream, fileEntity.ContentType, fileEntity.FileName);
                }
                catch (Amazon.S3.AmazonS3Exception ex)
                {
                    logger.LogError(ex, "[Files] S3 error: errorCode={errorCode}, message={message}, storageKey={storageKey}", ex.ErrorCode, ex.Message, fileEntity.StorageKey);
                    return Results.NotFound(new ApiError("Файл не найден в хранилище."));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "[Files] Error downloading file: storageKey={storageKey}", fileEntity.StorageKey);
                    return Results.NotFound(new ApiError("Файл не найден в хранилище."));
                }
            });

            app.MapHub<ChatHub>("/chathub");
            app.MapHub<PresenceHub>("/presencehub");

            app.MapStaticAssets();
            app.MapRazorComponents<App>()
                .AddInteractiveWebAssemblyRenderMode()
                .AddAdditionalAssemblies(typeof(Client._Imports).Assembly);

            app.Run();
        }

        static int GetUserId(ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

        static string CreateJwtToken(Claim[] claims)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(_keysPath, "jwt-key.txt"))));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
                signingCredentials: creds,
                expires: DateTime.Now.AddDays(30),
                claims: claims);
            return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
        }

        internal record RegisterRequest(string? Username, string? DisplayName, string? Password);
        internal record LoginRequest(string? Username, string? Password);
        internal record SendMessageRequest(int RecipientId, string? Text, string? ScheduledAt);
        internal record EditMessageRequest(string? Text);
        internal record UpdateScheduleRequest(string? ScheduledAt);
    }
}
