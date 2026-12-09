using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents a managed PostgreSQL schema on a database connection
/// persisted in <c>wab_meta.wab_schema_master</c>.
/// </summary>
public sealed class WabSchema : AuditableEntity
{
    public Guid ConnectionId { get; private set; }
    public string SchemaName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string ApplicationModule { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Status { get; private set; } = "Active";
    public bool IsSystem { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public WabDatabaseConnection Connection { get; private set; } = null!;
    public ICollection<WabTable> Tables { get; private set; } = [];

    private WabSchema() { }

    public WabSchema(
        Guid connectionId,
        string schemaName,
        string displayName,
        string applicationModule,
        string? description = null,
        string status = "Active",
        bool isSystem = false,
        bool isActive = true,
        string? createdBy = null)
    {
        if (connectionId == Guid.Empty)
            throw new ArgumentException("ConnectionId cannot be empty.", nameof(connectionId));
        if (string.IsNullOrWhiteSpace(schemaName))
            throw new ArgumentException("Schema name cannot be empty.", nameof(schemaName));

        var normalizedSchema = schemaName.Trim();
        if (normalizedSchema.Length > 63)
            throw new ArgumentException("PostgreSQL schema name cannot exceed 63 characters.", nameof(schemaName));

        ConnectionId = connectionId;
        SchemaName = normalizedSchema;
        IsSystem = isSystem;
        UpdateMetadata(displayName, applicationModule, description, status, isActive, createdBy);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void UpdateMetadata(
        string displayName,
        string applicationModule,
        string? description,
        string status,
        bool isActive,
        string? updatedBy = null)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name cannot be empty.", nameof(displayName));
        if (string.IsNullOrWhiteSpace(applicationModule))
            throw new ArgumentException("Application module cannot be empty.", nameof(applicationModule));
        if (string.IsNullOrWhiteSpace(status))
            throw new ArgumentException("Status cannot be empty.", nameof(status));

        DisplayName = displayName.Trim();
        ApplicationModule = applicationModule.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Status = status.Trim();
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
