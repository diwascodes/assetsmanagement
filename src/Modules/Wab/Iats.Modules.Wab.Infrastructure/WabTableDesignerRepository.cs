using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabTableDesignerRepository(WabDbContext dbContext) : IWabTableDesignerRepository
{
    public async Task<IReadOnlyList<WabTable>> GetTablesAsync(
        Guid? schemaId = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Tables
            .AsNoTracking()
            .Include(t => t.Schema)
                .ThenInclude(s => s.Connection)
                    .ThenInclude(c => c.Environment)
            .Include(t => t.Columns)
                .ThenInclude(c => c.DataType)
            .AsQueryable();

        if (schemaId.HasValue && schemaId.Value != Guid.Empty)
            query = query.Where(t => t.SchemaId == schemaId.Value);

        return await query
            .OrderBy(t => t.Schema.SchemaName)
            .ThenBy(t => t.TableName)
            .ToListAsync(cancellationToken);
    }

    public Task<WabTable?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        dbContext.Tables
            .AsNoTracking()
            .Include(t => t.Schema)
                .ThenInclude(s => s.Connection)
                    .ThenInclude(c => c.Environment)
            .Include(t => t.Columns)
                .ThenInclude(c => c.DataType)
            .FirstOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    public Task<WabTable?> GetTableForUpdateAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        dbContext.Tables
            .Include(t => t.Schema)
                .ThenInclude(s => s.Connection)
                    .ThenInclude(c => c.Environment)
            .Include(t => t.Columns)
            .FirstOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    public Task<WabSchema?> GetSchemaWithConnectionAsync(Guid schemaId, CancellationToken cancellationToken = default) =>
        dbContext.Schemas
            .AsNoTracking()
            .Include(s => s.Connection)
                .ThenInclude(c => c.Environment)
            .FirstOrDefaultAsync(s => s.Id == schemaId, cancellationToken);

    public Task<WabSchema?> GetSchemaByNameWithConnectionAsync(string schemaName, CancellationToken cancellationToken = default)
    {
        var normalized = schemaName.Trim().ToLowerInvariant();
        return dbContext.Schemas
            .AsNoTracking()
            .Include(s => s.Connection)
                .ThenInclude(c => c.Environment)
            .FirstOrDefaultAsync(s => s.SchemaName.ToLower() == normalized, cancellationToken);
    }

    public Task<bool> TableExistsAsync(
        Guid schemaId,
        string tableName,
        Guid? excludeTableId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = tableName.Trim().ToLowerInvariant();
        var query = dbContext.Tables
            .AsNoTracking()
            .Where(t => t.SchemaId == schemaId && t.TableName.ToLower() == normalized);

        if (excludeTableId.HasValue)
            query = query.Where(t => t.Id != excludeTableId.Value);

        return query.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WabDataType>> GetDataTypesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.DataTypes
            .AsNoTracking()
            .Where(dt => dt.IsActive)
            .OrderBy(dt => dt.SortOrder)
            .ThenBy(dt => dt.TypeName)
            .ToListAsync(cancellationToken);

    public async Task AddTableAsync(WabTable table, CancellationToken cancellationToken = default) =>
        await dbContext.Tables.AddAsync(table, cancellationToken);

    public Task ReplaceColumnsAsync(
        WabTable table,
        IReadOnlyList<WabColumn> newColumns,
        CancellationToken cancellationToken = default)
    {
        if (table.Columns.Count > 0)
            dbContext.Columns.RemoveRange(table.Columns);

        table.Columns.Clear();
        foreach (var col in newColumns)
        {
            table.Columns.Add(col);
            dbContext.Columns.Add(col);
        }

        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
