using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabSchemaRepository(WabDbContext dbContext) : IWabSchemaRepository
{
    public async Task<IReadOnlyList<WabDatabaseConnection>> GetConnectionsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.DatabaseConnections
            .AsNoTracking()
            .AsQueryable();

        if (activeOnly)
            query = query.Where(c => c.IsActive);

        return await query
            .OrderBy(c => c.ConnectionName)
            .ToListAsync(cancellationToken);
    }

    public Task<WabDatabaseConnection?> GetConnectionByIdAsync(Guid connectionId, CancellationToken cancellationToken = default) =>
        dbContext.DatabaseConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == connectionId, cancellationToken);

    public async Task AddConnectionAsync(WabDatabaseConnection connection, CancellationToken cancellationToken = default) =>
        await dbContext.DatabaseConnections.AddAsync(connection, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
