using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents a 1-to-many child section attached to a parent <see cref="WabTable"/>
/// persisted in <c>wab_meta.wab_table_child_section</c>.
/// </summary>
public sealed class WabChildSection : AuditableEntity
{
    public const string DefaultAllowedExtensions = ".pdf,.png,.jpg,.jpeg,.webp,.gif,.doc,.docx,.xls,.xlsx,.csv,.txt";

    public Guid ParentTableId { get; private set; }
    public Guid ChildTableId { get; private set; }
    public string ChildFkColumnName { get; private set; } = string.Empty;
    public string SectionTitle { get; private set; } = string.Empty;
    public string? FilterColumnName { get; private set; }
    public string? FilterValue { get; private set; }
    public bool SupportsUpload { get; private set; }
    public bool AllowMultipleFiles { get; private set; } = true;
    public string? AllowedExtensions { get; private set; }
    public int MaxFileSizeMb { get; private set; } = 10;
    public bool AllowAdd { get; private set; } = true;
    public bool AllowEdit { get; private set; } = true;
    public bool AllowDelete { get; private set; } = true;
    public int SortOrder { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    public WabTable ParentTable { get; private set; } = null!;
    public WabTable ChildTable { get; private set; } = null!;

    private WabChildSection() { }

    public WabChildSection(
        Guid parentTableId,
        Guid childTableId,
        string childFkColumnName,
        string sectionTitle,
        bool supportsUpload = false,
        bool allowMultipleFiles = true,
        string? allowedExtensions = null,
        int maxFileSizeMb = 10,
        bool allowAdd = true,
        bool allowEdit = true,
        bool allowDelete = true,
        int sortOrder = 1,
        bool isActive = true,
        string? createdBy = null,
        string? filterColumnName = null,
        string? filterValue = null)
    {
        if (parentTableId == Guid.Empty)
            throw new ArgumentException("ParentTableId cannot be empty.", nameof(parentTableId));
        if (childTableId == Guid.Empty)
            throw new ArgumentException("ChildTableId cannot be empty.", nameof(childTableId));
        if (parentTableId == childTableId)
            throw new ArgumentException("A table cannot reference itself as a 1-to-many child section.", nameof(childTableId));

        ParentTableId = parentTableId;
        ChildTableId = childTableId;
        Update(
            childFkColumnName,
            sectionTitle,
            supportsUpload,
            allowMultipleFiles,
            allowedExtensions,
            maxFileSizeMb,
            allowAdd,
            allowEdit,
            allowDelete,
            sortOrder,
            isActive,
            createdBy,
            filterColumnName,
            filterValue);
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
    }

    public void Update(
        string childFkColumnName,
        string sectionTitle,
        bool supportsUpload,
        bool allowMultipleFiles,
        string? allowedExtensions,
        int maxFileSizeMb,
        bool allowAdd,
        bool allowEdit,
        bool allowDelete,
        int sortOrder,
        bool isActive,
        string? updatedBy = null,
        string? filterColumnName = null,
        string? filterValue = null)
    {
        if (string.IsNullOrWhiteSpace(childFkColumnName))
            throw new ArgumentException("Child foreign key column name is required.", nameof(childFkColumnName));
        if (childFkColumnName.Trim().Length > 63)
            throw new ArgumentException("PostgreSQL column name cannot exceed 63 characters.", nameof(childFkColumnName));
        if (string.IsNullOrWhiteSpace(sectionTitle))
            throw new ArgumentException("Section title is required.", nameof(sectionTitle));
        if (sectionTitle.Trim().Length > 150)
            throw new ArgumentException("Section title cannot exceed 150 characters.", nameof(sectionTitle));
        if (maxFileSizeMb is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(maxFileSizeMb), "Max file size must be between 1 and 100 MB.");
        if (sortOrder <= 0)
            throw new ArgumentOutOfRangeException(nameof(sortOrder), "SortOrder must be greater than zero.");

        var normalizedFilterCol = string.IsNullOrWhiteSpace(filterColumnName) ? null : filterColumnName.Trim();
        var normalizedFilterVal = string.IsNullOrWhiteSpace(filterValue) ? null : filterValue.Trim();
        if ((normalizedFilterCol is null) != (normalizedFilterVal is null))
            throw new ArgumentException("Both filter column and filter value must be specified together.");
        if (normalizedFilterCol is not null)
        {
            if (normalizedFilterCol.Length > 63)
                throw new ArgumentException("PostgreSQL column name cannot exceed 63 characters.", nameof(filterColumnName));
            if (string.Equals(normalizedFilterCol, childFkColumnName.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Filter column cannot be the same as the parent foreign key column.", nameof(filterColumnName));
            if (normalizedFilterVal!.Length > 200)
                throw new ArgumentException("Filter value cannot exceed 200 characters.", nameof(filterValue));
        }

        ChildFkColumnName = childFkColumnName.Trim();
        SectionTitle = sectionTitle.Trim();
        FilterColumnName = normalizedFilterCol;
        FilterValue = normalizedFilterVal;
        SupportsUpload = supportsUpload;
        AllowMultipleFiles = !supportsUpload || allowMultipleFiles;
        AllowedExtensions = supportsUpload
            ? (string.IsNullOrWhiteSpace(allowedExtensions) ? DefaultAllowedExtensions : allowedExtensions.Trim())
            : null;
        MaxFileSizeMb = maxFileSizeMb;
        AllowAdd = allowAdd;
        AllowEdit = allowEdit;
        AllowDelete = allowDelete;
        SortOrder = sortOrder;
        IsActive = isActive;
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
