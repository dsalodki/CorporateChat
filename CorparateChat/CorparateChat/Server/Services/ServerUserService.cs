using CorparateChat.Client.Models;
using CorporateChat.Services;

namespace CorparateChat.Server.Services;

public class ServerUserService : IUserService
{
    public Task<IReadOnlyList<ChatUser>> GetUsersAsync() => Task.FromResult<IReadOnlyList<ChatUser>>(Array.Empty<ChatUser>());
    public Task<ChatUser?> GetUserAsync(int id) => Task.FromResult<ChatUser?>(null);
}
