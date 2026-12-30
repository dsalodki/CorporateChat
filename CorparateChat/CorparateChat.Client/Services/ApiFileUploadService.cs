using CorparateChat.Client.Models;
using CorporateChat.Services;

namespace CorparateChat.Client.Services;

public class ApiFileUploadService : IFileUploadService
{
    private readonly IHttpClientFactory _factory;

    public ApiFileUploadService(IHttpClientFactory factory)
    {
        _factory = factory;
    }

    public async Task<IReadOnlyList<FileUploadResult>> UploadFilesAsync(IList<Stream> streams, string? text, IList<string> fileNames, IList<string> contentTypes, int recipientId)
    {
        var http = _factory.CreateClient("Server");

        var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(recipientId.ToString()), "RecipientId");
        multipart.Add(new StringContent(text ?? ""), "Text");

        for (var i = 0; i < streams.Count; i++)
        {
            var ms = new MemoryStream();
            await streams[i].CopyToAsync(ms);
            var bytes = ms.ToArray();

            var streamContent = new ByteArrayContent(bytes);
            streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentTypes[i]);
            multipart.Add(streamContent, "files", fileNames[i]);
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/files/upload")
        {
            Content = multipart
        };

        var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        var message = System.Text.Json.JsonSerializer.Deserialize<ChatMessage>(json, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        var files = message?.Files;
        return files != null ? (IReadOnlyList<FileUploadResult>)files.AsReadOnly() : Array.Empty<FileUploadResult>();
    }
}
