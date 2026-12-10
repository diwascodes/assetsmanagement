namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Persistence contract for designing and executing WAB-managed tables and columns.
/// </summary>
public interface IWabTableDesignerRepository
{
    Task<IReadOnlyList<WabTable>> GetTablesAsync(Guid? schemaId = null, CancellationToken cancellationToken = default);
    Task<WabTable?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<WabTable?> GetTableForUpdateAsync(Guid tableId, CancellationToken cancellationToken = default);
    Task<WabSchema?> GetSchemaWithConnectionAsync(Guid schemaId, CancellationToken cancellationToken = default);
    Task<WabSchema?> GetSchemaByNameWithConnectionAsync(string schemaName, CancellationToken cancellationToken = default) =>
        Task.FromResult<WabSchema?>(null);
    Task<bool> TableExistsAsync(Guid schemaId, string tableName, Guid? excludeTableId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabDataType>> GetDataTypesAsync(CancellationToken cancellationToken = default);
    Task AddTableAsync(WabTable table, CancellationToken cancellationToken = default);
    Task ReplaceColumnsAsync(WabTable table, IReadOnlyList<WabColumn> newColumns, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
