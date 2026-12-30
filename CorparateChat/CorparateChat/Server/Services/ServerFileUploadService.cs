using Amazon.S3;
using Amazon.S3.Model;
using CorporateChat.Server.Data;
using CorparateChat.Client.Models;

namespace CorparateChat.Server.Services;

public class ServerFileUploadService
{
    private readonly IAmazonS3 _s3Client;
    private readonly ChatDbContext _db;
    private const string BucketName = "files";

    public ServerFileUploadService(IAmazonS3 s3Client, ChatDbContext db)
    {
        _s3Client = s3Client;
        _db = db;
    }

    public async Task<IReadOnlyList<FileUploadResult>> UploadFilesAsync(
        List<IFormFile> files,
        string userId,
        long messageId)
    {
        var results = new List<FileUploadResult>();

        foreach (var file in files)
        {
            if (file.Length == 0)
                continue;

            var extension = Path.GetExtension(file.FileName);
            var key = $"uploads/{userId}/{Guid.NewGuid()}{extension}";

            using var stream = file.OpenReadStream();
            var putRequest = new PutObjectRequest
            {
                BucketName = BucketName,
                Key = key,
                InputStream = stream,
                ContentType = file.ContentType ?? "application/octet-stream"
            };

            await _s3Client.PutObjectAsync(putRequest);

            var url = $"http://localhost:3900/{BucketName}/{key}";

            var fileEntity = new ChatMessageFileEntity
            {
                MessageId = messageId,
                FileName = file.FileName,
                StorageKey = key,
                Url = url,
                Size = file.Length,
                ContentType = file.ContentType ?? "application/octet-stream"
            };
            _db.MessageFiles.Add(fileEntity);

            results.Add(new FileUploadResult { Id = fileEntity.Id, FileName = file.FileName, Url = url, Size = file.Length, ContentType = file.ContentType ?? "application/octet-stream" });
        }

        return results;
    }
}
