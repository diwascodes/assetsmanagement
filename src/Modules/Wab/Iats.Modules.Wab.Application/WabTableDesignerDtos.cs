namespace Iats.Modules.Wab.Application;

public sealed record WabTableSummaryDto(
    Guid Id,
    Guid SchemaId,
    string SchemaName,
    string ConnectionName,
    string EnvironmentCode,
    string TableName,
    string DisplayName,
    string ApplicationModule,
    string TableType,
    string Status,
    string Version,
    int ColumnCount,
    DateTimeOffset UpdatedOrCreatedAt);

public sealed record WabColumnDto(
    Guid Id,
    Guid DataTypeId,
    string DataTypeName,
    int OrdinalPosition,
    string ColumnName,
    string DisplayName,
    string? Description,
    int? Length,
    int? Precision,
    int? Scale,
    bool IsPrimaryKey,
    bool IsForeignKey,
    string? FkReference,
    bool IsNullable,
    bool IsUnique,
    string? DefaultValue,
    string IdentityMode,
    bool InGrid,
    bool InForm,
    bool IsActive,
    bool IsFilterable = false,
    bool IsSortable = false,
    bool IsEncrypted = false);

public sealed record WabTableDetailDto(
    Guid Id,
    Guid SchemaId,
    string SchemaName,
    Guid ConnectionId,
    string ConnectionName,
    string EnvironmentCode,
    string TableName,
    string DisplayName,
    string ApplicationModule,
    string TableType,
    string? Description,
    bool AuditEnabled,
    string Status,
    string Version,
    bool IsActive,
    DateTimeOffset UpdatedOrCreatedAt,
    IReadOnlyList<WabColumnDto> Columns,
    WabValidationResultDto Validation);

public sealed record WabReferenceColumnOptionDto(
    string ColumnName,
    string DataTypeName,
    bool IsPrimaryKey,
    bool IsUnique);

public sealed record WabReferenceTableOptionDto(
    Guid TableId,
    string SchemaName,
    string TableName,
    string DisplayName,
    string QualifiedName,
    IReadOnlyList<WabReferenceColumnOptionDto> TargetColumns);

public sealed record CreateWabTableRequest(
    Guid SchemaId,
    string TableName,
    string DisplayName,
    string? ApplicationModule = null,
    string? TableType = "Transactional",
    string? Description = null,
    bool AuditEnabled = true);

public sealed record SaveWabColumnRequest(
    Guid? Id,
    string ColumnName,
    string DisplayName,
    string? Description,
    string DataTypeName,
    int? Length,
    int? Precision,
    int? Scale,
    bool IsPrimaryKey,
    bool IsForeignKey,
    string? FkReference,
    bool IsNullable,
    bool IsUnique,
    string? DefaultValue,
    string IdentityMode,
    bool InGrid,
    bool InForm,
    bool IsActive,
    bool IsFilterable = false,
    bool IsSortable = false,
    bool IsEncrypted = false);

public sealed record SaveWabTableDraftRequest(
    Guid SchemaId,
    string TableName,
    string DisplayName,
    string? ApplicationModule,
    string? TableType,
    string Status,
    string? Description,
    bool AuditEnabled,
    IReadOnlyList<SaveWabColumnRequest> Columns);

public sealed record WabValidationResultDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    string GeneratedDdl);

public sealed record ExecuteWabTableDdlRequest(string? ManualSql = null);

public sealed record ExecuteWabTableDdlResultDto(
    Guid TableId,
    string SchemaName,
    string TableName,
    string Status,
    string ExecutedDdl,
    string Message);

public sealed record WabReferenceSampleRowDto(
    string KeyValue,
    string DisplayLabel);

public sealed record SaveWabTableRecordRequest(
    IReadOnlyDictionary<string, string?> Values);

public sealed record WabTableRecordsDto(
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows);

public sealed record SaveWabTableRecordResultDto(
    string Message,
    IReadOnlyDictionary<string, string?> SavedRow);
