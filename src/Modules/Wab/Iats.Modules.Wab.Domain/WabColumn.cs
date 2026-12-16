using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Supported PostgreSQL identity generation modes for <see cref="WabColumn"/>.
/// </summary>
public static class WabIdentityModes
{
    public const string None = "NONE";
    public const string Always = "ALWAYS";
    public const string ByDefault = "BY DEFAULT";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        None,
        Always,
        ByDefault
    };
}

/// <summary>
/// Represents a column definition inside a WAB-managed table
/// persisted in <c>wab_meta.wab_column_master</c>.
/// </summary>
public sealed class WabColumn : AuditableEntity
{
    public Guid TableId { get; private set; }
    public Guid DataTypeId { get; private set; }
    public int OrdinalPosition { get; private set; }
    public string ColumnName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int? Length { get; private set; }
    public int? Precision { get; private set; }
    public int? Scale { get; private set; }
    public bool IsPrimaryKey { get; private set; }
    public bool IsForeignKey { get; private set; }
    public string? FkReference { get; private set; }
    public string? ParentColumnName { get; private set; }
    public string? CascadeFilterColumn { get; private set; }
    public bool IsNullable { get; private set; } = true;
    public bool IsRequired { get; private set; }
    public bool IsUnique { get; private set; }
    public string? DefaultValue { get; private set; }
    public string IdentityMode { get; private set; } = WabIdentityModes.None;
    public bool InGrid { get; private set; } = true;
    public bool InForm { get; private set; } = true;
    public bool IsFilterable { get; private set; }
    public bool IsSortable { get; private set; }
    public bool IsEncrypted { get; private set; }
    public bool IsJsonAttachment { get; private set; }
    public string? JsonAttachmentTypes { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public WabTable Table { get; private set; } = null!;
    public WabDataType DataType { get; private set; } = null!;

    private WabColumn() { }

    public WabColumn(
        Guid tableId,
        Guid dataTypeId,
        int ordinalPosition,
        string columnName,
        string displayName,
        string? description = null,
        int? length = null,
        int? precision = null,
        int? scale = null,
        bool isPrimaryKey = false,
        bool isForeignKey = false,
        string? fkReference = null,
        bool isNullable = true,
        bool isUnique = false,
        string? defaultValue = null,
        string identityMode = WabIdentityModes.None,
        bool inGrid = true,
        bool inForm = true,
        bool isActive = true,
        bool isFilterable = false,
        bool isSortable = false,
        bool isEncrypted = false,
        string? createdBy = null,
        string? parentColumnName = null,
        string? cascadeFilterColumn = null,
        bool isJsonAttachment = false,
        string? jsonAttachmentTypes = null,
        bool isRequired = false)
    {
        if (tableId == Guid.Empty)
            throw new ArgumentException("TableId cannot be empty.", nameof(tableId));

        TableId = tableId;
        Update(
            dataTypeId,
            ordinalPosition,
            columnName,
            displayName,
            description,
            length,
            precision,
            scale,
            isPrimaryKey,
            isForeignKey,
            fkReference,
            isNullable,
            isUnique,
            defaultValue,
            identityMode,
            inGrid,
            inForm,
            isActive,
            isFilterable,
            isSortable,
            isEncrypted,
            createdBy,
            parentColumnName,
            cascadeFilterColumn,
            isJsonAttachment,
            jsonAttachmentTypes,
            isRequired);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void Update(
        Guid dataTypeId,
        int ordinalPosition,
        string columnName,
        string displayName,
        string? description,
        int? length,
        int? precision,
        int? scale,
        bool isPrimaryKey,
        bool isForeignKey,
        string? fkReference,
        bool isNullable,
        bool isUnique,
        string? defaultValue,
        string identityMode,
        bool inGrid,
        bool inForm,
        bool isActive,
        bool isFilterable = false,
        bool isSortable = false,
        bool isEncrypted = false,
        string? updatedBy = null,
        string? parentColumnName = null,
        string? cascadeFilterColumn = null,
        bool isJsonAttachment = false,
        string? jsonAttachmentTypes = null,
        bool isRequired = false)
    {
        if (dataTypeId == Guid.Empty)
            throw new ArgumentException("DataTypeId cannot be empty.", nameof(dataTypeId));
        if (ordinalPosition <= 0)
            throw new ArgumentOutOfRangeException(nameof(ordinalPosition), "OrdinalPosition must be greater than zero.");
        if (string.IsNullOrWhiteSpace(columnName))
            throw new ArgumentException("Column name cannot be empty.", nameof(columnName));

        var normalizedCol = columnName.Trim();
        if (normalizedCol.Length > 63)
            throw new ArgumentException("PostgreSQL column name cannot exceed 63 characters.", nameof(columnName));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name cannot be empty.", nameof(displayName));

        var normalizedIdentity = string.IsNullOrWhiteSpace(identityMode)
            ? WabIdentityModes.None
            : identityMode.Trim().ToUpperInvariant();

        if (!WabIdentityModes.All.Contains(normalizedIdentity))
            throw new ArgumentException($"Invalid identity mode '{identityMode}'.", nameof(identityMode));

        if (isPrimaryKey && isNullable)
            throw new ArgumentException("Primary key columns cannot be nullable.", nameof(isNullable));

        var normalizedParentCol = string.IsNullOrWhiteSpace(parentColumnName) ? null : parentColumnName.Trim();
        var normalizedFilterCol = string.IsNullOrWhiteSpace(cascadeFilterColumn) ? null : cascadeFilterColumn.Trim();

        if ((normalizedParentCol is null) != (normalizedFilterCol is null))
            throw new ArgumentException("Both parent column and cascade filter column must be specified together.");

        if (normalizedParentCol is not null)
        {
            if (!isForeignKey)
                throw new ArgumentException("Cascade relationship can only be configured on a foreign key column.", nameof(parentColumnName));
            if (normalizedParentCol.Length > 63)
                throw new ArgumentException("Parent column name cannot exceed 63 characters.", nameof(parentColumnName));
            if (normalizedFilterCol!.Length > 63)
                throw new ArgumentException("Cascade filter column name cannot exceed 63 characters.", nameof(cascadeFilterColumn));
            if (string.Equals(normalizedParentCol, normalizedCol, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("A column cannot cascade from itself.", nameof(parentColumnName));
        }

        DataTypeId = dataTypeId;
        OrdinalPosition = ordinalPosition;
        ColumnName = normalizedCol;
        DisplayName = displayName.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Length = length;
        Precision = precision;
        Scale = scale;
        IsPrimaryKey = isPrimaryKey;
        IsForeignKey = isForeignKey;
        FkReference = string.IsNullOrWhiteSpace(fkReference) ? null : fkReference.Trim();
        ParentColumnName = normalizedParentCol;
        CascadeFilterColumn = normalizedFilterCol;
        IsNullable = isNullable;
        IsRequired = isRequired;
        IsUnique = isUnique;
        DefaultValue = string.IsNullOrWhiteSpace(defaultValue) ? null : defaultValue.Trim();
        IdentityMode = normalizedIdentity;
        InGrid = inGrid;
        InForm = inForm;
        IsFilterable = isFilterable;
        IsSortable = isSortable;
        IsEncrypted = isEncrypted;
        IsJsonAttachment = isJsonAttachment;
        JsonAttachmentTypes = isJsonAttachment && !string.IsNullOrWhiteSpace(jsonAttachmentTypes)
            ? jsonAttachmentTypes.Trim()
            : null;
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
