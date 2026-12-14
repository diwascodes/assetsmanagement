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

    Task<Result<WabSchemaItemDto>> EnsurePublicSchemaAsync(
        string? createdBy = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<WabSchemaItemDto>(Error.NotFound("wab.schema.not_found", "Public schema is not available.")));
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

    Task<IReadOnlyList<WabReferenceSampleRowDto>> GetFilteredReferenceRowsAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        string? filterColumnName,
        string? filterValue,
        int limit = 200,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        GetReferenceSampleRowsAsync(schemaName, tableName, keyColumnName, limit, connection, cancellationToken);

    Task<bool?> HasMatchingReferenceRowAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        string keyValue,
        string filterColumnName,
        string filterValue,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<bool?>(null);

    Task<IReadOnlyList<WabPhysicalForeignKeyDto>> GetPhysicalForeignKeyLinksAsync(
        string schemaName,
        string tableName,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WabPhysicalForeignKeyDto>>([]);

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

    Task<Result<IReadOnlyDictionary<string, string?>>> UpdateTableRecordAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        WabColumnDto keyColumn,
        string rawKeyValue,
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

    Task<Result<WabTableRecordsDto>> GetFilteredTableRecordsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        WabColumnDto filterColumn,
        string filterValue,
        string? orderByColumn = null,
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(new WabTableRecordsDto(columns, [])));

    Task<Result<WabTableRecordsDto>> GetMultiFilteredTableRecordsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        IReadOnlyList<(WabColumnDto Column, string Value)> filters,
        string? orderByColumn = null,
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        filters.Count == 1
            ? GetFilteredTableRecordsAsync(connection, schemaName, tableName, columns, filters[0].Column, filters[0].Value, orderByColumn, limit, cancellationToken)
            : Task.FromResult(Result.Success(new WabTableRecordsDto(columns, [])));

    Task<Result> DeleteTableRecordAsync(
        WabDatabaseConnection connection,
        string schemaName,
        string tableName,
        WabColumnDto keyColumn,
        string rawKeyValue,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(Error.Validation("wab.not_implemented", "Not implemented.")));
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
