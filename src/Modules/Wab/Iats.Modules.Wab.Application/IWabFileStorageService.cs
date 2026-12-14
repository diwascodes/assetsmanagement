using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public sealed record WabStoredFileResult(
    string StoredFileName,
    string RelativePath,
    string ContentType,
    long SizeBytes);

public sealed record WabFileStreamResult(
    Stream Content,
    string ContentType);

public interface IWabFileStorageService
{
    Task<Result<WabStoredFileResult>> SaveAsync(
        Guid tableId,
        string recordKey,
        string fileName,
        string contentType,
        Stream content,
        long contentLength,
        string? allowedExtensions,
        int maxFileSizeMb,
        CancellationToken cancellationToken = default);

    Task<Result<Stream>> OpenReadAsync(
        string relativePath,
        CancellationToken cancellationToken = default);

    Task DeleteIfExistsAsync(
        string relativePath,
        CancellationToken cancellationToken = default);
}
