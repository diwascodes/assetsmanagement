using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Configuration.Application;
using Iats.Modules.Configuration.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Configuration.Infrastructure;

public static class ConfigurationModule
{
    public static IServiceCollection AddConfigurationModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");

        services.AddDbContext<ConfigurationDbContext>(options =>
            options.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__EFMigrationsHistory", "configuration"))
                   .UseSnakeCaseNamingConvention());

        services.AddScoped<IConfigurationUnitOfWork, ConfigurationUnitOfWork>();
        services.AddScoped<ILookupValueRepository, LookupValueRepository>();
        services.AddScoped<ILookupValueService, LookupValueService>();
        services.AddScoped<IConfigurationService, NoOpConfigurationService>();

        services.AddPermissionPolicy(ConfigurationPermissions.Read);
        services.AddPermissionPolicy(ConfigurationPermissions.Write);

        return services;
    }
}
