namespace CorporateChat.Models;

public record ChatMessage(string Author, string Text, DateTime Time, bool IsMine);