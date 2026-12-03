using Iats.Modules.Configuration.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Configuration.Infrastructure;

public sealed class ConfigurationDbContext(DbContextOptions<ConfigurationDbContext> options) : DbContext(options)
{
    public DbSet<LookupValue> LookupValues => Set<LookupValue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("lookup");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConfigurationDbContext).Assembly);
    }
}
