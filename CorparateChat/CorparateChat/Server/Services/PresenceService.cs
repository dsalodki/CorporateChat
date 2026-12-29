using System.Collections.Concurrent;

namespace CorparateChat.Server.Services;

/// <summary>
/// Реализация IPresenceService с хранением в памяти.
/// Потокобезопасная, без блокировок на весь словарь.
/// </summary>
public class PresenceService : IPresenceService
{
    // userId -> HashSet<connectionId>
    private readonly ConcurrentDictionary<string, HashSet<string>> _userConnections = new();

    // userId -> последний известный статус (для отслеживания переходов)
    private readonly ConcurrentDictionary<string, bool> _userStatuses = new();

    public event Action<string, bool>? StatusChanged;

    public void UserConnected(string userId, string connectionId)
    {
        bool wasOnline = IsOnline(userId);

        var connections = _userConnections.GetOrAdd(userId, _ => new HashSet<string>());
        lock (connections)
        {
            connections.Add(connectionId);
        }

        bool isNowOnline = true;
        if (isNowOnline != wasOnline)
        {
            _userStatuses[userId] = true;
            StatusChanged?.Invoke(userId, true);
        }
    }

    public void UserDisconnected(string userId, string connectionId)
    {
        bool wasOnline = IsOnline(userId);

        if (_userConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                connections.Remove(connectionId);
                if (connections.Count == 0)
                {
                    _userConnections.TryRemove(userId, out _);
                }
            }
        }

        bool isNowOnline = IsOnline(userId);
        if (isNowOnline != wasOnline)
        {
            _userStatuses[userId] = false;
            StatusChanged?.Invoke(userId, false);
        }
    }

    public bool IsOnline(string userId)
    {
        if (_userConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                return connections.Count > 0;
            }
        }
        return false;
    }

    public IReadOnlyDictionary<string, bool> GetAllStatuses()
    {
        var snapshot = new Dictionary<string, bool>();

        // Сначала добавляем всех, кто был в _userConnections (онлайн или только что офлайн)
        foreach (var kvp in _userConnections)
        {
            bool isOnline;
            lock (kvp.Value)
            {
                isOnline = kvp.Value.Count > 0;
            }
            snapshot[kvp.Key] = isOnline;
        }

        // Добавляем пользователей, которые были онлайн и полностью отключились
        // (их нет в _userConnections, но есть в _userStatuses)
        foreach (var kvp in _userStatuses)
        {
            if (!snapshot.ContainsKey(kvp.Key))
            {
                snapshot[kvp.Key] = kvp.Value;
            }
        }

        return snapshot;
    }
}
