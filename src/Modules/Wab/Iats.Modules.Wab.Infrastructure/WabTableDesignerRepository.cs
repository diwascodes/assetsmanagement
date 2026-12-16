using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabTableDesignerRepository(WabDbContext dbContext) : IWabTableDesignerRepository
{
    public async Task<IReadOnlyList<WabTable>> GetTablesAsync(
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Tables
            .AsNoTracking()
            .Include(t => t.Connection)
            .Include(t => t.Columns)
                .ThenInclude(c => c.DataType)
            .OrderBy(t => t.TableName)
            .ToListAsync(cancellationToken);
    }

    public Task<WabTable?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        dbContext.Tables
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Connection)
            .Include(t => t.Columns)
                .ThenInclude(c => c.DataType)
            .Include(t => t.ChildSections)
                .ThenInclude(cs => cs.ChildTable)
                    .ThenInclude(ct => ct.Connection)
            .Include(t => t.ChildSections)
                .ThenInclude(cs => cs.ChildTable)
                    .ThenInclude(ct => ct.Columns)
                        .ThenInclude(c => c.DataType)
            .FirstOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    public Task<WabTable?> GetTableWithColumnsAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        dbContext.Tables
            .AsNoTracking()
            .Include(t => t.Connection)
            .Include(t => t.Columns)
            .FirstOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    public Task<WabTable?> GetTableForUpdateAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        dbContext.Tables
            .Include(t => t.Connection)
            .Include(t => t.Columns)
            .FirstOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    public Task<WabDatabaseConnection?> GetDefaultConnectionAsync(CancellationToken cancellationToken = default) =>
        dbContext.DatabaseConnections
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> TableExistsAsync(
        string tableName,
        Guid? excludeTableId = null,
        CancellationToken cancellationToken = default)
    {
        var normalized = tableName.Trim().ToLowerInvariant();
        var query = dbContext.Tables
            .AsNoTracking()
            .Where(t => t.TableName.ToLower() == normalized);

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

    public async Task<IReadOnlyList<WabChildSection>> GetChildSectionsAsync(
        Guid parentTableId,
        CancellationToken cancellationToken = default) =>
        await dbContext.ChildSections
            .AsNoTracking()
            .AsSplitQuery()
            .Include(cs => cs.ChildTable)
                .ThenInclude(ct => ct.Connection)
            .Include(cs => cs.ChildTable)
                .ThenInclude(ct => ct.Columns)
                    .ThenInclude(c => c.DataType)
            .Where(cs => cs.ParentTableId == parentTableId)
            .OrderBy(cs => cs.SortOrder)
            .ThenBy(cs => cs.SectionTitle)
            .ToListAsync(cancellationToken);

    public Task<WabChildSection?> GetChildSectionAsync(Guid sectionId, CancellationToken cancellationToken = default) =>
        dbContext.ChildSections
            .Include(cs => cs.ChildTable)
                .ThenInclude(ct => ct.Connection)
            .FirstOrDefaultAsync(cs => cs.Id == sectionId, cancellationToken);

    public async Task AddChildSectionAsync(WabChildSection section, CancellationToken cancellationToken = default) =>
        await dbContext.ChildSections.AddAsync(section, cancellationToken);

    public Task RemoveChildSectionAsync(WabChildSection section, CancellationToken cancellationToken = default)
    {
        dbContext.ChildSections.Remove(section);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<WabRecordAttachment>> GetRecordAttachmentsAsync(
        Guid tableId,
        IReadOnlyCollection<string> recordKeys,
        CancellationToken cancellationToken = default)
    {
        if (recordKeys.Count == 0)
            return [];

        return await dbContext.RecordAttachments
            .AsNoTracking()
            .Where(a => a.TableId == tableId && recordKeys.Contains(a.RecordKey))
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<WabRecordAttachment?> GetRecordAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default) =>
        dbContext.RecordAttachments.FirstOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);

    public async Task<IReadOnlyList<WabRecordAttachment>> GetAttachmentsByIdsAsync(
        IReadOnlyCollection<Guid> attachmentIds,
        CancellationToken cancellationToken = default)
    {
        if (attachmentIds.Count == 0)
            return [];

        return await dbContext.RecordAttachments
            .Where(a => attachmentIds.Contains(a.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task AddRecordAttachmentAsync(WabRecordAttachment attachment, CancellationToken cancellationToken = default) =>
        await dbContext.RecordAttachments.AddAsync(attachment, cancellationToken);

    public Task RemoveRecordAttachmentAsync(WabRecordAttachment attachment, CancellationToken cancellationToken = default)
    {
        dbContext.RecordAttachments.Remove(attachment);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
