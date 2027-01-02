namespace CorparateChat.Client.Models;

public record ChatMessage(long Id, string Author, string Text, DateTimeOffset Time, bool IsMine, int RecipientId = 0, List<FileUploadResult>? Files = null, DateTimeOffset? ScheduledAt = null);