namespace CorporateChat.Server.Data;

public class UserEntity
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string NormalizedUsername { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public ICollection<ChatMessageEntity> SentMessages { get; set; } = new List<ChatMessageEntity>();
    public ICollection<ChatMessageEntity> ReceivedMessages { get; set; } = new List<ChatMessageEntity>();
}
