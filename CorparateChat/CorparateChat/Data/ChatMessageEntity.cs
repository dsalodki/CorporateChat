namespace CorporateChat.Server.Data;

public class ChatMessageEntity
{
    public long Id { get; set; }
    public int SenderId { get; set; }
    public UserEntity Sender { get; set; } = null!;
    public int RecipientId { get; set; }
    public UserEntity Recipient { get; set; } = null!;
    public string Text { get; set; } = "";
    public DateTimeOffset SentAt { get; set; }
    public DateTimeOffset? ScheduledAt { get; set; }
    public ICollection<ChatMessageFileEntity> Files { get; set; } = new List<ChatMessageFileEntity>();
}
