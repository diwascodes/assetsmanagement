using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public interface IWabSchemaService
{
    Task<IReadOnlyList<WabConnectionOptionDto>> GetConnectionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabSchemaItemDto>> GetSchemasAsync(CancellationToken cancellationToken = default);
    Task<Result<CreateWabSchemaResultDto>> CreateSchemaAsync(
        CreateWabSchemaRequest request,
        string? createdBy = null,
        CancellationToken cancellationToken = default);
}

public interface IPhysicalSchemaExecutor
{
    Task<Result> CreateSchemaIfNotExistsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        CancellationToken cancellationToken = default);

    Task<Result> ExecuteDdlAsync(
        WabDatabaseConnection connection,
        string ddlSql,
        string? ensureSchemaName = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WabReferenceTableOptionDto>> GetPhysicalReferenceTablesAsync(
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabReferenceTableOptionDto>>([]);

    Task<IReadOnlyList<WabReferenceSampleRowDto>> GetReferenceSampleRowsAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        int limit = 25,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabReferenceSampleRowDto>>([]);

    Task<IReadOnlyList<string>?> GetExistingTableColumnsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>?>(null);

    Task<Result<IReadOnlyDictionary<string, string?>>> InsertTableRecordAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        IReadOnlyList<(WabColumnDto Column, string? RawValue)> values,
        IReadOnlyList<string> returnColumns,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.not_implemented", "Not implemented.")));

    Task<Result<WabTableRecordsDto>> GetTableRecordsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        string? orderByColumn = null,
        int limit = 50,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(new WabTableRecordsDto(columns, [])));
}

public sealed record WabDefaultConnectionMetadata(
    string ConnectionName,
    string Host,
    int Port,
    string DatabaseName,
    string Username,
    string PasswordSecretRef);

public interface IWabDefaultConnectionProvider
{
    WabDefaultConnectionMetadata? GetDefaultDevConnectionMetadata();
}
