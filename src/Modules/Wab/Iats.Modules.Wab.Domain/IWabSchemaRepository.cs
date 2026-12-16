namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Persistence contract for managing WAB database connections.
/// </summary>
public interface IWabSchemaRepository
{
    Task<IReadOnlyList<WabDatabaseConnection>> GetConnectionsAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<WabDatabaseConnection?> GetConnectionByIdAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task AddConnectionAsync(WabDatabaseConnection connection, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
