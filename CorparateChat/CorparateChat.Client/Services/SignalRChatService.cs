using Microsoft.AspNetCore.SignalR.Client;
using CorparateChat.Client.Models;
using System.Collections.Generic;

namespace CorporateChat.Services;

internal record MessageEditEvent(long MessageId, string Text, DateTime Time, List<FileUploadResult>? Files = null);

public interface ISignalRChatService : IAsyncDisposable
{
    event Func<ChatMessage, Task>? OnMessageReceived;
    event Func<long, string, DateTime, List<FileUploadResult>?, Task>? OnMessageEdited;
    event Func<long, Task>? OnMessageDeleted;

    Task ConnectAsync(string token);
    Task DisconnectAsync();
    Task JoinChatAsync(int userId);
    Task LeaveChatAsync(int userId);
    bool IsConnected { get; }
}

public class SignalRChatService : ISignalRChatService
{
    private HubConnection? _hubConnection;
    private readonly HttpClient _http;

    public event Func<ChatMessage, Task>? OnMessageReceived;
    public event Func<long, string, DateTime, List<FileUploadResult>?, Task>? OnMessageEdited;
    public event Func<long, Task>? OnMessageDeleted;

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;

    public SignalRChatService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("Server");
    }

    public async Task ConnectAsync(string token)
    {
        if (IsConnected)
            return;

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(_http.BaseAddress!.ToString().TrimEnd('/') + "/chathub", options =>
            {
                options.AccessTokenProvider = () => Task.FromResult(token);
            })
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<ChatMessage>("ReceiveMessage", message =>
        {
            return OnMessageReceived?.Invoke(message);
        });

        _hubConnection.On<MessageEditEvent>("MessageEdited", data =>
        {
            return OnMessageEdited?.Invoke(data.MessageId, data.Text, data.Time, data.Files);
        });

        _hubConnection.On<long>("MessageDeleted", messageId =>
        {
            return OnMessageDeleted?.Invoke(messageId);
        });

        _hubConnection.Reconnecting += exception =>
        {
            Console.WriteLine($"SignalR reconnecting: {exception.Message}");
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += connectionId =>
        {
            Console.WriteLine($"SignalR reconnected: {connectionId}");
            return Task.CompletedTask;
        };

        await _hubConnection.StartAsync();
    }

    public async Task DisconnectAsync()
    {
        if (_hubConnection is null)
            return;

        try
        {
            await _hubConnection.StopAsync();
        }
        catch
        {
            // Ignore errors during disconnect
        }
        finally
        {
            await _hubConnection.DisposeAsync();
            _hubConnection = null;
        }
    }

    public async Task JoinChatAsync(int userId)
    {
        if (_hubConnection is null || !IsConnected)
            return;

        await _hubConnection.SendAsync("JoinChatAsync", userId);
    }

    public async Task LeaveChatAsync(int userId)
    {
        if (_hubConnection is null || !IsConnected)
            return;

        await _hubConnection.SendAsync("LeaveChatAsync", userId);
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
    }
}
