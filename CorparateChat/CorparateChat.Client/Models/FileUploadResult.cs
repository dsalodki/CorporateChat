using System.Text.Json.Serialization;

namespace CorparateChat.Client.Models;

public class FileUploadResult
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = "";

    [JsonPropertyName("url")]
    public string Url { get; set; } = "";

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("contentType")]
    public string ContentType { get; set; } = "";
}
