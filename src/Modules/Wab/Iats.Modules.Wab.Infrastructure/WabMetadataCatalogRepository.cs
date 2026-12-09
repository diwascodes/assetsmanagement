using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabMetadataCatalogRepository(WabDbContext dbContext) : Domain.IWabMetadataCatalogRepository
{
    public async Task<IReadOnlyList<WabEnvironment>> GetEnvironmentsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Environments.AsNoTracking();
        if (activeOnly)
            query = query.Where(e => e.IsActive);

        return await query
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.Code)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WabDataType>> GetDataTypesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.DataTypes.AsNoTracking();
        if (activeOnly)
            query = query.Where(dt => dt.IsActive);

        return await query
            .OrderBy(dt => dt.SortOrder)
            .ThenBy(dt => dt.TypeName)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WabFoundationTableSummary>> GetFoundationTableSummariesAsync(
        CancellationToken cancellationToken = default)
    {
        var envCount = await dbContext.Environments.AsNoTracking().CountAsync(cancellationToken);
        var connCount = await dbContext.DatabaseConnections.AsNoTracking().CountAsync(cancellationToken);
        var schemaCount = await dbContext.Schemas.AsNoTracking().CountAsync(cancellationToken);
        var tableCount = await dbContext.Tables.AsNoTracking().CountAsync(cancellationToken);
        var colCount = await dbContext.Columns.AsNoTracking().CountAsync(cancellationToken);
        var dtCount = await dbContext.DataTypes.AsNoTracking().CountAsync(cancellationToken);

        return
        [
            new(WabDbContext.SchemaName, "wab_environment_master",  "(DEV, QA, UAT, PROD)", envCount),
            new(WabDbContext.SchemaName, "wab_database_connection", "Db Connection", connCount),
            new(WabDbContext.SchemaName, "wab_schema_master",       "Schema", schemaCount),
            new(WabDbContext.SchemaName, "wab_table_master",        "Tables", tableCount),
            new(WabDbContext.SchemaName, "wab_column_master",       "Column,metadata and constraints", colCount),
            new(WabDbContext.SchemaName, "wab_data_type_master",    "Data rules", dtCount)
        ];
    }
}
