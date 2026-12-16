namespace Iats.Modules.Wab.Application;

public sealed record WabTableSummaryDto(
    Guid Id,
    string SchemaName,
    string ConnectionName,
    string TableName,
    string DisplayName,
    string ApplicationModule,
    string TableType,
    string Status,
    string Version,
    int ColumnCount,
    DateTimeOffset UpdatedOrCreatedAt,
    bool IsLookup = false,
    string? AssetCategory = null);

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
    bool IsEncrypted = false,
    string? ParentColumnName = null,
    string? CascadeFilterColumn = null,
    bool IsJsonAttachment = false,
    string? JsonAttachmentTypes = null,
    bool IsRequired = false);

public sealed record WabTableDetailDto(
    Guid Id,
    string SchemaName,
    Guid? ConnectionId,
    string ConnectionName,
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
    WabValidationResultDto Validation,
    bool IsLookup = false,
    IReadOnlyList<WabChildSectionDto>? ChildSections = null,
    string? AssetCategory = null);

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
    string TableName,
    string DisplayName,
    string? ApplicationModule = null,
    string? TableType = "Transactional",
    string? Description = null,
    bool AuditEnabled = true,
    bool IsLookup = false,
    string? AssetCategory = null);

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
    bool IsEncrypted = false,
    string? ParentColumnName = null,
    string? CascadeFilterColumn = null,
    bool IsJsonAttachment = false,
    string? JsonAttachmentTypes = null,
    bool IsRequired = false);

public sealed record SaveWabTableDraftRequest(
    string TableName,
    string DisplayName,
    string? ApplicationModule,
    string? TableType,
    string Status,
    string? Description,
    bool AuditEnabled,
    IReadOnlyList<SaveWabColumnRequest> Columns,
    bool IsLookup = false,
    string? AssetCategory = null);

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

public sealed record WabCascadeColumnCandidateDto(
    string ColumnName,
    bool IsSuggested);

public sealed record WabPhysicalForeignKeyDto(
    string ColumnName,
    string ReferencedSchema,
    string ReferencedTable,
    string ReferencedColumn);

public sealed record WabChildSectionDto(
    Guid Id,
    Guid ParentTableId,
    Guid ChildTableId,
    string ChildSchemaName,
    string ChildTableName,
    string ChildDisplayName,
    string ChildTableStatus,
    string ChildFkColumnName,
    string SectionTitle,
    bool SupportsUpload,
    bool AllowMultipleFiles,
    string? AllowedExtensions,
    int MaxFileSizeMb,
    bool AllowAdd,
    bool AllowEdit,
    bool AllowDelete,
    int SortOrder,
    bool IsActive,
    string? ChildPrimaryKeyColumn,
    IReadOnlyList<WabColumnDto> ChildFormFields,
    string? FilterColumnName = null,
    string? FilterValue = null);

public sealed record SaveWabChildSectionRequest(
    Guid? Id,
    Guid ChildTableId,
    string ChildFkColumnName,
    string SectionTitle,
    bool SupportsUpload = false,
    bool AllowMultipleFiles = true,
    string? AllowedExtensions = null,
    int MaxFileSizeMb = 10,
    bool AllowAdd = true,
    bool AllowEdit = true,
    bool AllowDelete = true,
    int SortOrder = 1,
    bool IsActive = true,
    string? FilterColumnName = null,
    string? FilterValue = null);

public sealed record WabChildFilterColumnDto(
    string ColumnName,
    string DisplayName,
    string DataTypeName,
    bool IsForeignKey,
    string? FkReference);

public sealed record WabChildSectionCandidateDto(
    Guid ChildTableId,
    string SchemaName,
    string TableName,
    string DisplayName,
    string Status,
    string FkColumnName,
    string TargetKeyColumn,
    IReadOnlyList<WabChildFilterColumnDto>? FilterColumns = null);

public sealed record WabRecordAttachmentDto(
    Guid Id,
    Guid TableId,
    string RecordKey,
    Guid? ChildSectionId,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    string? TableName = null,
    string? DocumentType = null);

public sealed record WabChildSectionDataDto(
    WabChildSectionDto Section,
    WabTableRecordsDto Records,
    IReadOnlyDictionary<string, IReadOnlyList<WabReferenceSampleRowDto>> ForeignKeyLookups,
    IReadOnlyDictionary<string, IReadOnlyList<WabRecordAttachmentDto>> AttachmentsByRecordKey);

public sealed record WabParentRecordDetailDto(
    string KeyValue,
    IReadOnlyDictionary<string, string?> Row,
    IReadOnlyList<WabChildSectionDataDto> ChildSections);

public sealed record WabUploadFileInput(
    string FileName,
    string ContentType,
    long Length,
    Stream Content);

public sealed record WabJsonAttachmentItemDto(
    Guid AttachmentId,
    string AttachmentType,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Name,
    string Description,
    string DownloadUrl,
    DateTimeOffset UploadedAt);

public sealed record SaveWabTableRecordRequest(
    IReadOnlyDictionary<string, string?> Values);

public sealed record UpdateWabTableRecordRequest(
    string KeyValue,
    IReadOnlyDictionary<string, string?> Values);

public sealed record WabTableRecordsDto(
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows);

public sealed record SaveWabTableRecordResultDto(
    string Message,
    IReadOnlyDictionary<string, string?> SavedRow);

public sealed record WabAssetTableCountDto(
    Guid TableId,
    string TableName,
    string DisplayName,
    string AssetCategory,
    long RecordCount);

public sealed record WabDashboardAssetSummaryDto(
    long ItAssetsItemCount,
    int ItAssetsTableCount,
    long NonItAssetsItemCount,
    int NonItAssetsTableCount,
    IReadOnlyList<WabAssetTableCountDto> ItAssetTables,
    IReadOnlyList<WabAssetTableCountDto> NonItAssetTables,
    int FailedTableCount = 0);
