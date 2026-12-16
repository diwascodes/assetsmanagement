using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Supported asset classification categories for non-lookup <see cref="WabTable"/> definitions.
/// </summary>
public static class WabAssetCategories
{
    public const string ItAssets = "IT Assets";
    public const string NonItAssets = "Non-IT Assets";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ItAssets,
        NonItAssets
    };

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (string.Equals(trimmed, ItAssets, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "IT", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "IT Asset", StringComparison.OrdinalIgnoreCase))
        {
            return ItAssets;
        }

        if (string.Equals(trimmed, NonItAssets, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Non-IT", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Non IT", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Non IT Assets", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Non-IT Asset", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Non IT Asset", StringComparison.OrdinalIgnoreCase))
        {
            return NonItAssets;
        }

        return trimmed;
    }
}

/// <summary>
/// Represents a managed PostgreSQL table definition persisted in <c>wab_meta.wab_table_master</c>.
/// </summary>
public sealed class WabTable : AggregateRoot
{
    public const string DefaultSchemaName = "public";

    public Guid? ConnectionId { get; private set; }
    public string TableName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string ApplicationModule { get; private set; } = string.Empty;
    public string TableType { get; private set; } = "Transactional";
    public bool IsLookup { get; private set; }
    public string? AssetCategory { get; private set; }
    public string? Description { get; private set; }
    public bool AuditEnabled { get; private set; } = true;
    public string Status { get; private set; } = "Draft";
    public string Version { get; private set; } = "v1.0";
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public string SchemaName => DefaultSchemaName;
    public WabDatabaseConnection? Connection { get; private set; }
    public ICollection<WabColumn> Columns { get; private set; } = [];
    public ICollection<WabChildSection> ChildSections { get; private set; } = [];

    private WabTable() { }

    public WabTable(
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
        bool isLookup = false,
        string? assetCategory = null,
        Guid? connectionId = null)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            throw new ArgumentException("Table name cannot be empty.", nameof(tableName));

        var normalizedTable = tableName.Trim();
        if (normalizedTable.Length > 63)
            throw new ArgumentException("PostgreSQL table name cannot exceed 63 characters.", nameof(tableName));

        ConnectionId = connectionId.HasValue && connectionId.Value != Guid.Empty ? connectionId.Value : null;
        TableName = normalizedTable;
        UpdateMetadata(displayName, applicationModule, tableType, description, auditEnabled, status, version, isActive, createdBy, isLookup, assetCategory);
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
        bool isLookup = false,
        string? assetCategory = null)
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
        if (isLookup || string.IsNullOrWhiteSpace(assetCategory))
        {
            AssetCategory = null;
        }
        else
        {
            var normalizedCategory = WabAssetCategories.Normalize(assetCategory);
            if (normalizedCategory is null || !WabAssetCategories.All.Contains(normalizedCategory))
                throw new ArgumentException("Asset category must be 'IT Assets' or 'Non-IT Assets'.", nameof(assetCategory));
            AssetCategory = normalizedCategory;
        }
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        AuditEnabled = auditEnabled;
        Status = status.Trim();
        Version = version.Trim();
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Rename(string tableName, string? updatedBy = null)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            throw new ArgumentException("Table name cannot be empty.", nameof(tableName));

        var normalizedTable = tableName.Trim();
        if (normalizedTable.Length > 63)
            throw new ArgumentException("PostgreSQL table name cannot exceed 63 characters.", nameof(tableName));

        TableName = normalizedTable;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void SetConnection(Guid? connectionId)
    {
        ConnectionId = connectionId.HasValue && connectionId.Value != Guid.Empty ? connectionId.Value : null;
    }

    public void MarkCreated(string? updatedBy = null)
    {
        Status = "Created";
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
