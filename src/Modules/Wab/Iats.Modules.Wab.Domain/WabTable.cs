using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents a managed PostgreSQL table definition persisted in <c>wab_meta.wab_table_master</c>.
/// </summary>
public sealed class WabTable : AggregateRoot
{
    public Guid SchemaId { get; private set; }
    public string TableName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string ApplicationModule { get; private set; } = string.Empty;
    public string TableType { get; private set; } = "Transactional";
    public bool IsLookup { get; private set; }
    public string? Description { get; private set; }
    public bool AuditEnabled { get; private set; } = true;
    public string Status { get; private set; } = "Draft";
    public string Version { get; private set; } = "v1.0";
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public WabSchema Schema { get; private set; } = null!;
    public ICollection<WabColumn> Columns { get; private set; } = [];
    public ICollection<WabChildSection> ChildSections { get; private set; } = [];

    private WabTable() { }

    public WabTable(
        Guid schemaId,
        string tableName,
        string displayName,
        string applicationModule,
        string tableType = "Transactional",
        string? description = null,
        bool auditEnabled = true,
        string status = "Draft",
        string version = "v1.0",
        bool isActive = true,
        string? createdBy = null,
        bool isLookup = false)
    {
        if (schemaId == Guid.Empty)
            throw new ArgumentException("SchemaId cannot be empty.", nameof(schemaId));
        if (string.IsNullOrWhiteSpace(tableName))
            throw new ArgumentException("Table name cannot be empty.", nameof(tableName));

        var normalizedTable = tableName.Trim();
        if (normalizedTable.Length > 63)
            throw new ArgumentException("PostgreSQL table name cannot exceed 63 characters.", nameof(tableName));

        SchemaId = schemaId;
        TableName = normalizedTable;
        UpdateMetadata(displayName, applicationModule, tableType, description, auditEnabled, status, version, isActive, createdBy, isLookup);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void UpdateMetadata(
        string displayName,
        string applicationModule,
        string tableType,
        string? description,
        bool auditEnabled,
        string status,
        string version,
        bool isActive,
        string? updatedBy = null,
        bool isLookup = false)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name cannot be empty.", nameof(displayName));
        if (string.IsNullOrWhiteSpace(applicationModule))
            throw new ArgumentException("Application module cannot be empty.", nameof(applicationModule));
        if (string.IsNullOrWhiteSpace(tableType))
            throw new ArgumentException("Table type cannot be empty.", nameof(tableType));
        if (string.IsNullOrWhiteSpace(status))
            throw new ArgumentException("Status cannot be empty.", nameof(status));
        if (string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("Version cannot be empty.", nameof(version));

        DisplayName = displayName.Trim();
        ApplicationModule = applicationModule.Trim();
        TableType = tableType.Trim();
        IsLookup = isLookup;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        AuditEnabled = auditEnabled;
        Status = status.Trim();
        Version = version.Trim();
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void RenameAndMoveSchema(Guid schemaId, string tableName, string? updatedBy = null)
    {
        if (schemaId == Guid.Empty)
            throw new ArgumentException("SchemaId cannot be empty.", nameof(schemaId));
        if (string.IsNullOrWhiteSpace(tableName))
            throw new ArgumentException("Table name cannot be empty.", nameof(tableName));

        var normalizedTable = tableName.Trim();
        if (normalizedTable.Length > 63)
            throw new ArgumentException("PostgreSQL table name cannot exceed 63 characters.", nameof(tableName));

        SchemaId = schemaId;
        TableName = normalizedTable;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkCreated(string? updatedBy = null)
    {
        Status = "Created";
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
