using CorporateChat.Models;
using CorporateChat.Services;

public class FakeUserService : IUserService
{
    private static readonly List<ChatUser> Users = new()
    {
        new(1, "Анна Петрова", "Менеджер проектов", true),
        new(2, "Иван Сидоров", "Backend-разработчик", true),
        new(3, "Мария Козлова", "Дизайнер", false),
        new(4, "Олег Новиков", "Тестировщик", true),
        new(5, "Елена Smirnova", "HR", false)
    };

    public Task<IReadOnlyList<ChatUser>> GetUsersAsync() =>
        Task.FromResult<IReadOnlyList<ChatUser>>(Users);

    public Task<ChatUser?> GetUserAsync(int id) =>
        Task.FromResult(Users.FirstOrDefault(u => u.Id == id));
}