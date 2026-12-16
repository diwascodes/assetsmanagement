namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Persistence contract for designing and executing WAB-managed tables and columns.
/// </summary>
public interface IWabTableDesignerRepository
{
    Task<IReadOnlyList<WabTable>> GetTablesAsync(CancellationToken cancellationToken = default);
    Task<WabTable?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<WabTable?> GetTableWithColumnsAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        GetTableDetailAsync(tableId, cancellationToken);
    Task<WabTable?> GetTableForUpdateAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<WabDatabaseConnection?> GetDefaultConnectionAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<WabDatabaseConnection?>(null);
    Task<bool> TableExistsAsync(string tableName, Guid? excludeTableId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabDataType>> GetDataTypesAsync(CancellationToken cancellationToken = default);
    Task AddTableAsync(WabTable table, CancellationToken cancellationToken = default);
    Task ReplaceColumnsAsync(WabTable table, IReadOnlyList<WabColumn> newColumns, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabChildSection>> GetChildSectionsAsync(Guid parentTableId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabChildSection>>([]);
    Task<WabChildSection?> GetChildSectionAsync(Guid sectionId, CancellationToken cancellationToken = default) =>
        Task.FromResult<WabChildSection?>(null);
    Task AddChildSectionAsync(WabChildSection section, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    Task RemoveChildSectionAsync(WabChildSection section, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    Task<IReadOnlyList<WabRecordAttachment>> GetRecordAttachmentsAsync(Guid tableId, IReadOnlyCollection<string> recordKeys, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabRecordAttachment>>([]);
    Task<WabRecordAttachment?> GetRecordAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<WabRecordAttachment?>(null);
    Task<IReadOnlyList<WabRecordAttachment>> GetAttachmentsByIdsAsync(IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabRecordAttachment>>([]);
    Task AddRecordAttachmentAsync(WabRecordAttachment attachment, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    Task RemoveRecordAttachmentAsync(WabRecordAttachment attachment, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
