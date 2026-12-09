namespace Iats.Modules.Wab.Domain;

public sealed record WabSchemaListEntry(
    WabSchema Schema,
    string ConnectionName,
    string EnvironmentCode,
    int TableCount);

/// <summary>
/// Persistence contract for managing WAB database connections and schemas.
/// </summary>
public interface IWabSchemaRepository
{
    Task<IReadOnlyList<WabDatabaseConnection>> GetConnectionsAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<WabDatabaseConnection?> GetConnectionByIdAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task<WabEnvironment?> GetEnvironmentByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task AddConnectionAsync(WabDatabaseConnection connection, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WabSchemaListEntry>> GetSchemasAsync(CancellationToken cancellationToken = default);
    Task<bool> SchemaExistsAsync(Guid connectionId, string schemaName, CancellationToken cancellationToken = default);
    Task AddSchemaAsync(WabSchema schema, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
