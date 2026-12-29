using System.Collections.Concurrent;

namespace CorparateChat.Server.Services;

/// <summary>
/// Реализация IPresenceService с хранением в памяти.
/// Потокобезопасная, без блокировок на весь словарь.
/// </summary>
public class PresenceService : IPresenceService
{
    private const int HeartbeatTimeoutSeconds = 15;

    // userId -> HashSet<connectionId>
    private readonly ConcurrentDictionary<string, HashSet<string>> _userConnections = new();

    // connectionId -> DateTime of last heartbeat
    private readonly ConcurrentDictionary<string, DateTime> _heartbeats = new();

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

        _heartbeats[connectionId] = DateTime.UtcNow;

        bool isNowOnline = true;
        if (isNowOnline != wasOnline)
        {
            _userStatuses[userId] = true;
            StatusChanged?.Invoke(userId, true);
        }
    }

    public void UserDisconnected(string userId, string connectionId)
    {
        _heartbeats.TryRemove(connectionId, out _);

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

    public void RecordHeartbeat(string userId, string connectionId)
    {
        _heartbeats[connectionId] = DateTime.UtcNow;

        // Если пользователь был "потерян", возвращаем его онлайн
        bool wasOnline = IsOnline(userId);
        if (!wasOnline)
        {
            var connections = _userConnections.GetOrAdd(userId, _ => new HashSet<string>());
            lock (connections)
            {
                if (!connections.Contains(connectionId))
                {
                    connections.Add(connectionId);
                }
            }

            bool isNowOnline = IsOnline(userId);
            if (isNowOnline)
            {
                _userStatuses[userId] = true;
                StatusChanged?.Invoke(userId, true);
            }
        }
    }

    /// <summary>
    /// Удаляет соединения, которые не присылали heartbeat в течение таймаута.
    /// Вызывается из фоновой задачи.
    /// </summary>
    public void RemoveStaleConnections()
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-HeartbeatTimeoutSeconds);
        var staleConnections = new List<string>();

        foreach (var kvp in _heartbeats)
        {
            if (kvp.Value < cutoff)
            {
                staleConnections.Add(kvp.Key);
            }
        }

        foreach (var connectionId in staleConnections)
        {
            // Найти userId по connectionId
            string? userId = null;
            foreach (var userKvp in _userConnections)
            {
                lock (userKvp.Value)
                {
                    if (userKvp.Value.Contains(connectionId))
                    {
                        userId = userKvp.Key;
                        break;
                    }
                }
            }

            if (userId is not null)
            {
                UserDisconnected(userId, connectionId);
            }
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
