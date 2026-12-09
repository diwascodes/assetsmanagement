using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

/// <summary>
/// Provisions the <c>wab_meta</c> PostgreSQL schema via EF Core migrations and verifies
/// canonical seed data (4 environments + 22 supported PostgreSQL data types).
/// </summary>
public sealed class WabSchemaProvisioner(WabDbContext dbContext) : IWabSchemaProvisioner
{
    private static readonly string[] FoundationTables =
    [
        "wab_environment_master",
        "wab_database_connection",
        "wab_schema_master",
        "wab_table_master",
        "wab_column_master",
        "wab_data_type_master"
    ];

    public async Task<WabSchemaProvisionStatusDto> EnsureProvisionedAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken);

        // Idempotently ensure canonical seed rows exist even if rows were removed manually.
        var existingEnvCodes = await dbContext.Environments
            .AsNoTracking()
            .Select(e => e.Code)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var env in WabSeedCatalog.GetEnvironments())
        {
            if (!existingEnvCodes.Contains(env.Code))
                dbContext.Environments.Add(env);
        }

        var existingTypeNames = await dbContext.DataTypes
            .AsNoTracking()
            .Select(dt => dt.TypeName)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var dt in WabSeedCatalog.GetDataTypes())
        {
            if (!existingTypeNames.Contains(dt.TypeName))
                dbContext.DataTypes.Add(dt);
        }

        if (dbContext.ChangeTracker.HasChanges())
            await dbContext.SaveChangesAsync(cancellationToken);

        var envCount = await dbContext.Environments.CountAsync(cancellationToken);
        var dtCount = await dbContext.DataTypes.CountAsync(cancellationToken);

        return new WabSchemaProvisionStatusDto(
            WabDbContext.SchemaName,
            FoundationTables,
            envCount,
            dtCount);
    }
}
