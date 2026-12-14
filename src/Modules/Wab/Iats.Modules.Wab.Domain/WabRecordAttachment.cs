using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents an uploaded file stored on disk and linked to a WAB-managed table row,
/// persisted in <c>wab_meta.wab_record_attachment</c>.
/// </summary>
public sealed class WabRecordAttachment : AuditableEntity
{
    public Guid TableId { get; private set; }
    public string? TableName { get; private set; }
    public string RecordKey { get; private set; } = string.Empty;
    public Guid? ChildSectionId { get; private set; }
    public string? DocumentType { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public string RelativePath { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "application/octet-stream";
    public long SizeBytes { get; private set; }
    public string? CreatedBy { get; private set; }

    private WabRecordAttachment() { }

    public WabRecordAttachment(
        Guid tableId,
        string recordKey,
        Guid? childSectionId,
        string originalFileName,
        string storedFileName,
        string relativePath,
        string contentType,
        long sizeBytes,
        string? createdBy = null,
        string? tableName = null,
        string? documentType = null)
    {
        if (tableId == Guid.Empty)
            throw new ArgumentException("TableId cannot be empty.", nameof(tableId));
        if (string.IsNullOrWhiteSpace(recordKey))
            throw new ArgumentException("RecordKey cannot be empty.", nameof(recordKey));
        if (string.IsNullOrWhiteSpace(originalFileName))
            throw new ArgumentException("OriginalFileName cannot be empty.", nameof(originalFileName));
        if (string.IsNullOrWhiteSpace(storedFileName))
            throw new ArgumentException("StoredFileName cannot be empty.", nameof(storedFileName));
        if (string.IsNullOrWhiteSpace(relativePath))
            throw new ArgumentException("RelativePath cannot be empty.", nameof(relativePath));
        if (sizeBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), "SizeBytes cannot be negative.");

        TableId = tableId;
        TableName = string.IsNullOrWhiteSpace(tableName) ? null : tableName.Trim();
        RecordKey = recordKey.Trim();
        ChildSectionId = childSectionId;
        DocumentType = string.IsNullOrWhiteSpace(documentType) ? null : documentType.Trim();
        OriginalFileName = originalFileName.Trim();
        StoredFileName = storedFileName.Trim();
        RelativePath = relativePath.Trim();
        ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Trim();
        SizeBytes = sizeBytes;
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void ReassignRecordKey(string recordKey)
    {
        if (string.IsNullOrWhiteSpace(recordKey))
            throw new ArgumentException("RecordKey cannot be empty.", nameof(recordKey));

        RecordKey = recordKey.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
