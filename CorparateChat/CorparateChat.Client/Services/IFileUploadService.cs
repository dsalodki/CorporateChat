using CorparateChat.Client.Models;

namespace CorporateChat.Services;

public interface IFileUploadService
{
    Task<IReadOnlyList<FileUploadResult>> UploadFilesAsync(IList<Stream> streams, string? text, IList<string> fileNames, IList<string> contentTypes, int recipientId);
}
