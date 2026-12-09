using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class WabDesignTimeDbContextFactory : IDesignTimeDbContextFactory<WabDbContext>
{
    public WabDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        var connectionString = configuration.GetConnectionString("Default")
            ?? "Host=localhost;Port=5432;Database=iats;Username=postgres;Password=admin";

        var optionsBuilder = new DbContextOptionsBuilder<WabDbContext>();
        optionsBuilder.UseNpgsql(
                connectionString,
                npg => npg.MigrationsHistoryTable("__EFMigrationsHistory", WabDbContext.SchemaName))
            .UseSnakeCaseNamingConvention();

        return new WabDbContext(optionsBuilder.Options);
    }
}
