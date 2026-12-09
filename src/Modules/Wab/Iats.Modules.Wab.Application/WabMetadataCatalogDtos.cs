namespace Iats.Modules.Wab.Application;

public sealed record WabEnvironmentDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    bool IsProduction,
    bool RequiresApproval,
    string? BadgeCssClass,
    bool IsActive);

public sealed record WabDataTypeDto(
    Guid Id,
    string TypeName,
    string PgKeyword,
    string Category,
    bool SupportsLength,
    int? DefaultLength,
    int? MaxLength,
    bool SupportsPrecision,
    int? DefaultPrecision,
    int? MaxPrecision,
    bool SupportsScale,
    int? DefaultScale,
    int? MinScale,
    int? MaxScale,
    bool SupportsIdentity,
    string? AllowedIdentityModes,
    string UiInputHint,
    int SortOrder,
    bool IsActive);

public sealed record WabFoundationTableDto(
    string SchemaName,
    string TableName,
    string Purpose,
    int RowCount);

public sealed record WabSchemaProvisionStatusDto(
    string SchemaName,
    IReadOnlyList<string> ProvisionedTables,
    int EnvironmentSeedCount,
    int DataTypeSeedCount);
