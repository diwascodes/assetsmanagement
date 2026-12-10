using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public interface IWabTableDesignerService
{
    Task<IReadOnlyList<WabTableSummaryDto>> GetTablesAsync(Guid? schemaId = null, CancellationToken cancellationToken = default);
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
}
