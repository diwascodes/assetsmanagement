using Iats.SharedKernel;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Represents one of the 22 supported PostgreSQL data types and its length, precision,
/// scale, and identity rules in <c>wab_meta.wab_data_type_master</c>.
/// </summary>
public sealed class WabDataType : AuditableEntity
{
    public string TypeName { get; private set; } = string.Empty;
    public string PgKeyword { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public bool SupportsLength { get; private set; }
    public int? DefaultLength { get; private set; }
    public int? MaxLength { get; private set; }
    public bool SupportsPrecision { get; private set; }
    public int? DefaultPrecision { get; private set; }
    public int? MaxPrecision { get; private set; }
    public bool SupportsScale { get; private set; }
    public int? DefaultScale { get; private set; }
    public int? MinScale { get; private set; }
    public int? MaxScale { get; private set; }
    public bool SupportsIdentity { get; private set; }
    public string? AllowedIdentityModes { get; private set; }
    public string UiInputHint { get; private set; } = "text";
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<WabColumn> Columns { get; private set; } = [];

    private WabDataType() { }

    public WabDataType(
        string typeName,
        string pgKeyword,
        string category,
        bool supportsLength,
        int? defaultLength,
        int? maxLength,
        bool supportsPrecision,
        int? defaultPrecision,
        int? maxPrecision,
        bool supportsScale,
        int? defaultScale,
        int? minScale,
        int? maxScale,
        bool supportsIdentity,
        string? allowedIdentityModes,
        string uiInputHint,
        int sortOrder,
        bool isActive = true)
    {
        if (string.IsNullOrWhiteSpace(typeName))
            throw new ArgumentException("Type name cannot be empty.", nameof(typeName));
        if (string.IsNullOrWhiteSpace(pgKeyword))
            throw new ArgumentException("PostgreSQL keyword cannot be empty.", nameof(pgKeyword));
        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Category cannot be empty.", nameof(category));
        if (supportsScale && !supportsPrecision)
            throw new ArgumentException("Scale cannot be supported without precision.", nameof(supportsScale));

        TypeName = typeName.Trim().ToUpperInvariant();
        PgKeyword = pgKeyword.Trim().ToUpperInvariant();
        Category = category.Trim();
        SupportsLength = supportsLength;
        DefaultLength = defaultLength;
        MaxLength = maxLength;
        SupportsPrecision = supportsPrecision;
        DefaultPrecision = defaultPrecision;
        MaxPrecision = maxPrecision;
        SupportsScale = supportsScale;
        DefaultScale = defaultScale;
        MinScale = minScale;
        MaxScale = maxScale;
        SupportsIdentity = supportsIdentity;
        AllowedIdentityModes = string.IsNullOrWhiteSpace(allowedIdentityModes) ? null : allowedIdentityModes.Trim();
        UiInputHint = string.IsNullOrWhiteSpace(uiInputHint) ? "text" : uiInputHint.Trim();
        SortOrder = sortOrder;
        IsActive = isActive;
    }

    internal static WabDataType CreateSeed(
        Guid id,
        string typeName,
        string pgKeyword,
        string category,
        bool supportsLength,
        int? defaultLength,
        int? maxLength,
        bool supportsPrecision,
        int? defaultPrecision,
        int? maxPrecision,
        bool supportsScale,
        int? defaultScale,
        int? minScale,
        int? maxScale,
        bool supportsIdentity,
        string? allowedIdentityModes,
        string uiInputHint,
        int sortOrder,
        DateTimeOffset seededAt)
    {
        var dataType = new WabDataType(
            typeName,
            pgKeyword,
            category,
            supportsLength,
            defaultLength,
            maxLength,
            supportsPrecision,
            defaultPrecision,
            maxPrecision,
            supportsScale,
            defaultScale,
            minScale,
            maxScale,
            supportsIdentity,
            allowedIdentityModes,
            uiInputHint,
            sortOrder);
        dataType.Id = id;
        dataType.CreatedAt = seededAt;
        dataType.UpdatedAt = null;
        return dataType;
    }

    /// <summary>
    /// Validates column-level length, precision, scale, and identity settings against this type's rules.
    /// </summary>
    public bool ValidateColumnModifiers(int? length, int? precision, int? scale, string identityMode, out string? error)
    {
        if (length.HasValue)
        {
            if (!SupportsLength)
            {
                error = $"Data type '{TypeName}' does not support a length modifier.";
                return false;
            }
            if (length <= 0 || (MaxLength.HasValue && length > MaxLength.Value))
            {
                error = $"Length for '{TypeName}' must be between 1 and {MaxLength ?? int.MaxValue}.";
                return false;
            }
        }

        if (precision.HasValue)
        {
            if (!SupportsPrecision)
            {
                error = $"Data type '{TypeName}' does not support precision.";
                return false;
            }
            if (precision <= 0 || (MaxPrecision.HasValue && precision > MaxPrecision.Value))
            {
                error = $"Precision for '{TypeName}' must be between 1 and {MaxPrecision ?? int.MaxValue}.";
                return false;
            }
        }

        if (scale.HasValue)
        {
            if (!SupportsScale)
            {
                error = $"Data type '{TypeName}' does not support scale.";
                return false;
            }
            if (!precision.HasValue)
            {
                error = $"Scale for '{TypeName}' requires precision to be specified.";
                return false;
            }
            if ((MinScale.HasValue && scale < MinScale.Value) || (MaxScale.HasValue && scale > MaxScale.Value) || scale > precision.Value)
            {
                error = $"Scale for '{TypeName}' must be between {MinScale ?? 0} and precision ({precision.Value}).";
                return false;
            }
        }

        if (!string.Equals(identityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase) && !SupportsIdentity)
        {
            error = $"IDENTITY is not supported for data type '{TypeName}'. Only SMALLINT, INTEGER, and BIGINT support IDENTITY.";
            return false;
        }

        error = null;
        return true;
    }
}
