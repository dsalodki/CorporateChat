namespace CorporateChat.Server.Data;

public class ChatMessageFileEntity
{
    public long Id { get; set; }
    public long MessageId { get; set; }
    public ChatMessageEntity Message { get; set; } = null!;

    public string FileName { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string Url { get; set; } = "";
    public long Size { get; set; }
    public string ContentType { get; set; } = "";
}
