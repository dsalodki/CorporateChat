using System.Collections.Concurrent;
using CorparateChat.Client.Models;
using Microsoft.AspNetCore.SignalR;

namespace CorparateChat.Server.Hubs;

public class ChatHub : Hub
{
    // Stores the mapping: recipientId -> set of connectionIds currently viewing that chat
    private readonly ConcurrentDictionary<int, HashSet<string>> _userConnections = new();

    public override async Task OnConnectedAsync()
    {
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Remove connection from all user groups
        foreach (var kvp in _userConnections)
        {
            kvp.Value.Remove(Context.ConnectionId);
            if (kvp.Value.Count == 0)
                _userConnections.TryRemove(kvp.Key, out _);
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Client calls this when entering a chat with a specific user.
    /// </summary>
    public async Task JoinChatAsync(int userId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");

        if (!_userConnections.TryGetValue(userId, out var connections))
        {
            connections = new HashSet<string>();
            _userConnections[userId] = connections;
        }
        connections.Add(Context.ConnectionId);
    }

    /// <summary>
    /// Client calls this when leaving a chat.
    /// </summary>
    public async Task LeaveChatAsync(int userId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"user:{userId}");

        if (_userConnections.TryGetValue(userId, out var connections))
        {
            connections.Remove(Context.ConnectionId);
            if (connections.Count == 0)
                _userConnections.TryRemove(userId, out _);
        }
    }

    /// <summary>
    /// Server calls this to broadcast a new message to the recipient.
    /// </summary>
    public async Task BroadcastNewMessageAsync(ChatMessage message)
    {
        await Clients.Group($"user:{message.RecipientId}").SendAsync("ReceiveMessage", message);
    }

    /// <summary>
    /// Server calls this to notify all clients that a message was edited.
    /// </summary>
    public async Task BroadcastMessageEditedAsync(long messageId, string text, DateTime time)
    {
        // We need to know which recipient chats to notify — this is handled by the service layer
        // For now, we broadcast to all connected clients; the client filters by recipient
        await Clients.All.SendAsync("MessageEdited", new { MessageId = messageId, Text = text, Time = time });
    }

    /// <summary>
    /// Server calls this to notify all clients that a message was deleted.
    /// </summary>
    public async Task BroadcastMessageDeletedAsync(long messageId)
    {
        await Clients.All.SendAsync("MessageDeleted", messageId);
    }
}
