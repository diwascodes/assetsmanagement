using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public interface IWabTableDesignerService
{
    Task<IReadOnlyList<WabTableSummaryDto>> GetTablesAsync(CancellationToken cancellationToken = default);
    Task<WabTableDetailDto?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabReferenceTableOptionDto>> GetReferenceTableOptionsAsync(Guid? excludeTableId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabReferenceSampleRowDto>> GetReferenceSampleRowsAsync(string schemaName, string tableName, string keyColumnName, Guid? contextTableId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabReferenceSampleRowDto>> GetFormCascadeLookupRowsAsync(Guid tableId, string columnName, string? parentValue, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabCascadeColumnCandidateDto>> GetCascadeFilterCandidatesAsync(string targetSchemaName, string targetTableName, string? parentFkReference = null, Guid? contextTableId = null, CancellationToken cancellationToken = default);
    Task<Result<WabTableDetailDto>> CreateDraftTableAsync(CreateWabTableRequest request, string? createdBy = null, CancellationToken cancellationToken = default);
    Task<Result<WabTableDetailDto>> SaveDraftAsync(Guid tableId, SaveWabTableDraftRequest request, string? updatedBy = null, CancellationToken cancellationToken = default);
    Task<Result<WabValidationResultDto>> ValidateTableAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<Result<ExecuteWabTableDdlResultDto>> ExecuteCreateTableDdlAsync(Guid tableId, string? manualSql = null, string? executedBy = null, CancellationToken cancellationToken = default);
    Task<Result<WabTableRecordsDto>> GetTableRecordsAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<Result<WabTableRecordsDto>> GetLookupRecordsAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<Result<SaveWabTableRecordResultDto>> SaveTableRecordAsync(Guid tableId, SaveWabTableRecordRequest request, CancellationToken cancellationToken = default);
    Task<Result<SaveWabTableRecordResultDto>> UpdateTableRecordAsync(Guid tableId, UpdateWabTableRecordRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WabChildSectionCandidateDto>> GetChildSectionCandidatesAsync(Guid parentTableId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabChildSectionCandidateDto>>([]);

    Task<Result<WabChildSectionDto>> SaveChildSectionAsync(Guid parentTableId, SaveWabChildSectionRequest request, string? updatedBy = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<WabChildSectionDto>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result> DeleteChildSectionAsync(Guid parentTableId, Guid sectionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<WabParentRecordDetailDto>> GetParentRecordDetailAsync(Guid parentTableId, string keyValue, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<WabParentRecordDetailDto>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<SaveWabTableRecordResultDto>> SaveChildRowAsync(Guid parentTableId, Guid sectionId, string parentKeyValue, string? childKeyValue, SaveWabTableRecordRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<SaveWabTableRecordResultDto>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result> DeleteChildRowAsync(Guid parentTableId, Guid sectionId, string parentKeyValue, string childKeyValue, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<IReadOnlyList<WabRecordAttachmentDto>>> UploadChildAttachmentsAsync(Guid parentTableId, Guid sectionId, string parentKeyValue, string? childKeyValue, IReadOnlyList<WabUploadFileInput> files, string? uploadedBy = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<IReadOnlyList<WabJsonAttachmentItemDto>>> UploadJsonColumnAttachmentsAsync(Guid tableId, string columnName, string attachmentType, string? name, string? description, string? recordKey, IReadOnlyList<WabUploadFileInput> files, string? uploadedBy = null, CancellationToken cancellationToken = default, string? fieldName = null) =>
        Task.FromResult(Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<(WabRecordAttachmentDto Metadata, Stream Content)>> DownloadAttachmentAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<(WabRecordAttachmentDto, Stream)>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<WabRecordAttachmentDto?> GetAttachmentMetadataAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<WabRecordAttachmentDto?>(null);

    Task<Result> DeleteAttachmentAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<WabDashboardAssetSummaryDto> GetDashboardAssetSummaryAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new WabDashboardAssetSummaryDto(0, 0, 0, 0, [], []));
}
