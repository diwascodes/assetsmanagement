using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabDbContext(DbContextOptions<WabDbContext> options) : DbContext(options)
{
    public const string SchemaName = "wab_meta";

    public DbSet<WabEnvironment> Environments => Set<WabEnvironment>();
    public DbSet<WabDatabaseConnection> DatabaseConnections => Set<WabDatabaseConnection>();
    public DbSet<WabSchema> Schemas => Set<WabSchema>();
    public DbSet<WabTable> Tables => Set<WabTable>();
    public DbSet<WabColumn> Columns => Set<WabColumn>();
    public DbSet<WabChildSection> ChildSections => Set<WabChildSection>();
    public DbSet<WabRecordAttachment> RecordAttachments => Set<WabRecordAttachment>();
    public DbSet<WabDataType> DataTypes => Set<WabDataType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WabDbContext).Assembly);
    }
}
