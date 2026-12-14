using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class LocalWabFileStorageService(IConfiguration configuration) : IWabFileStorageService
{
    private string GetRootDirectory()
    {
        var configured = configuration["Wab:UploadRootPath"];
        var rawPath = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "WabUploads")
            : configured.Trim();

        return Path.GetFullPath(rawPath);
    }

    public async Task<Result<WabStoredFileResult>> SaveAsync(
        Guid tableId,
        string recordKey,
        string fileName,
        string contentType,
        Stream content,
        long contentLength,
        string? allowedExtensions,
        int maxFileSizeMb,
        CancellationToken cancellationToken = default)
    {
        if (tableId == Guid.Empty || string.IsNullOrWhiteSpace(recordKey))
            return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.invalid_target", "Target table and record key are required."));

        var safeOriginalName = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(safeOriginalName))
            return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.empty_filename", "Uploaded file name is required."));

        var maxBytes = Math.Clamp(maxFileSizeMb, 1, 100) * 1024L * 1024L;
        if (contentLength <= 0)
            return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.empty_file", $"File '{safeOriginalName}' is empty."));

        if (contentLength > maxBytes)
            return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.too_large", $"File '{safeOriginalName}' exceeds the {maxFileSizeMb} MB limit."));

        var ext = Path.GetExtension(safeOriginalName).ToLowerInvariant();
        var allowedSet = ParseAllowedExtensions(allowedExtensions);
        if (allowedSet.Count > 0 && (string.IsNullOrWhiteSpace(ext) || !allowedSet.Contains(ext)))
        {
            return Result.Failure<WabStoredFileResult>(Error.Validation(
                "wab.upload.invalid_extension",
                $"File '{safeOriginalName}' type '{ext}' is not allowed. Allowed: {string.Join(", ", allowedSet)}."));
        }

        var safeRecordSegment = SanitizePathSegment(recordKey);
        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var relativePath = Path.Combine(tableId.ToString("N"), safeRecordSegment, storedFileName);

        var rootDir = GetRootDirectory();
        var fullPath = ResolveSafePath(rootDir, relativePath);
        if (fullPath is null)
            return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.invalid_path", "Invalid upload destination path."));

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        try
        {
            await using var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await content.CopyToAsync(fs, cancellationToken);
            var writtenBytes = fs.Length;
            if (writtenBytes > maxBytes)
            {
                fs.Close();
                File.Delete(fullPath);
                return Result.Failure<WabStoredFileResult>(Error.Validation("wab.upload.too_large", $"File '{safeOriginalName}' exceeds the {maxFileSizeMb} MB limit."));
            }

            var normalizedContentType = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType.Trim();

            return Result.Success(new WabStoredFileResult(
                storedFileName,
                relativePath.Replace('\\', '/'),
                normalizedContentType,
                writtenBytes));
        }
        catch (Exception ex)
        {
            if (File.Exists(fullPath))
            {
                try { File.Delete(fullPath); } catch { /* ignore cleanup failure */ }
            }

            return Result.Failure<WabStoredFileResult>(new Error(
                "wab.upload.storage_failed",
                $"Failed to store file '{safeOriginalName}': {ex.Message}"));
        }
    }

    public Task<Result<Stream>> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var rootDir = GetRootDirectory();
        var fullPath = ResolveSafePath(rootDir, relativePath);
        if (fullPath is null || !File.Exists(fullPath))
        {
            return Task.FromResult(Result.Failure<Stream>(
                Error.NotFound("wab.upload.file_not_found", "Attachment file was not found on disk.")));
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(Result.Success(stream));
    }

    public Task DeleteIfExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var rootDir = GetRootDirectory();
        var fullPath = ResolveSafePath(rootDir, relativePath);
        if (fullPath is not null && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private static HashSet<string> ParseAllowedExtensions(string? raw)
    {
        var source = string.IsNullOrWhiteSpace(raw) ? WabChildSection.DefaultAllowedExtensions : raw;
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in source.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var normalized = token.StartsWith('.') ? token : $".{token}";
            set.Add(normalized.ToLowerInvariant());
        }
        return set;
    }

    private static string SanitizePathSegment(string input)
    {
        var chars = input.Trim().Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        var sanitized = new string(chars);
        return string.IsNullOrWhiteSpace(sanitized) ? "record" : sanitized[..Math.Min(sanitized.Length, 80)];
    }

    private static string? ResolveSafePath(string rootDir, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return null;

        var combined = Path.GetFullPath(Path.Combine(rootDir, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootWithSep = rootDir.EndsWith(Path.DirectorySeparatorChar)
            ? rootDir
            : rootDir + Path.DirectorySeparatorChar;

        return combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase)
            ? combined
            : null;
    }
}
