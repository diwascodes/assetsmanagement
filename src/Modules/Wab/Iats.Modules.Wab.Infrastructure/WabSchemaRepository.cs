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
            .Include(c => c.Environment)
            .AsQueryable();

        if (activeOnly)
            query = query.Where(c => c.IsActive);

        return await query
            .OrderBy(c => c.Environment.SortOrder)
            .ThenBy(c => c.ConnectionName)
            .ToListAsync(cancellationToken);
    }

    public Task<WabDatabaseConnection?> GetConnectionByIdAsync(Guid connectionId, CancellationToken cancellationToken = default) =>
        dbContext.DatabaseConnections
            .AsNoTracking()
            .Include(c => c.Environment)
            .FirstOrDefaultAsync(c => c.Id == connectionId, cancellationToken);

    public Task<WabEnvironment?> GetEnvironmentByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return dbContext.Environments
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Code == normalized, cancellationToken);
    }

    public async Task AddConnectionAsync(WabDatabaseConnection connection, CancellationToken cancellationToken = default) =>
        await dbContext.DatabaseConnections.AddAsync(connection, cancellationToken);

    public async Task<IReadOnlyList<WabSchemaListEntry>> GetSchemasAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Schemas
            .AsNoTracking()
            .OrderByDescending(s => s.IsSystem)
            .ThenBy(s => s.SchemaName)
            .Select(s => new WabSchemaListEntry(
                s,
                s.Connection.ConnectionName,
                s.Connection.Environment.Code,
                s.Tables.Count))
            .ToListAsync(cancellationToken);

    public Task<bool> SchemaExistsAsync(Guid connectionId, string schemaName, CancellationToken cancellationToken = default)
    {
        var normalized = schemaName.Trim().ToLowerInvariant();
        return dbContext.Schemas
            .AsNoTracking()
            .AnyAsync(s => s.ConnectionId == connectionId && s.SchemaName.ToLower() == normalized, cancellationToken);
    }

    public async Task AddSchemaAsync(WabSchema schema, CancellationToken cancellationToken = default) =>
        await dbContext.Schemas.AddAsync(schema, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
