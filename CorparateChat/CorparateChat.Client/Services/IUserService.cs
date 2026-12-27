using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public interface IUserService
{
    Task<IReadOnlyList<ChatUser>> GetUsersAsync();
    Task<ChatUser?> GetUserAsync(int id);
}