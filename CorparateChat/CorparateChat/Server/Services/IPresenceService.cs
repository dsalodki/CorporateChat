namespace CorparateChat.Server.Services;

/// <summary>
/// Сервис отслеживания присутствия пользователей (online/offline).
/// </summary>
public interface IPresenceService
{
    /// <summary>
    /// Вызывается при установлении соединения пользователя.
    /// </summary>
    void UserConnected(string userId, string connectionId);

    /// <summary>
    /// Вызывается при разрыве соединения пользователя.
    /// </summary>
    void UserDisconnected(string userId, string connectionId);

    /// <summary>
    /// Записывает heartbeat от пользователя.
    /// </summary>
    void RecordHeartbeat(string userId, string connectionId);

    /// <summary>
    /// Удаляет соединения без heartbeat в течение таймаута.
    /// </summary>
    void RemoveStaleConnections();

    /// <summary>
    /// Проверяет, онлайн ли пользователь (имеет хотя бы одно соединение).
    /// </summary>
    bool IsOnline(string userId);

    /// <summary>
    /// Возвращает снимок статусов всех зарегистрированных пользователей.
    /// Пользователи, которые были онлайн и отключились, остаются со значением false.
    /// </summary>
    IReadOnlyDictionary<string, bool> GetAllStatuses();

    /// <summary>
    /// Событие, срабатывающее при реальном переходе статуса online ↔ offline.
    /// </summary>
    event Action<string, bool>? StatusChanged;
}
