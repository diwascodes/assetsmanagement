using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Assets.Application;
using Iats.Modules.Assets.Domain;
using Iats.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Assets.Infrastructure;

public static class AssetsModule
{
    public static IServiceCollection AddAssetsModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");

        services.AddDbContext<AssetsDbContext>(options =>
            options.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__EFMigrationsHistory", "asset"))
                   .UseSnakeCaseNamingConvention());

        services.AddScoped<IAssetRepository, AssetRepository>();
        services.AddScoped<IAssetCategoryRepository, AssetCategoryRepository>();
        services.AddScoped<IUnitOfWork, AssetsUnitOfWork>();
        services.AddScoped<IAssetService, AssetService>();
        services.AddScoped<IAssetCategoryService, AssetCategoryService>();

        services.AddPermissionPolicy(AssetsPermissions.Read);
        services.AddPermissionPolicy(AssetsPermissions.Delete);
        services.AddAuthorizationBuilder()
            .AddPolicy(AssetsPermissions.Write, policy => policy.RequireAssertion(ctx =>
                ctx.User.HasPermission(AssetsPermissions.Write)
                || ctx.User.HasPermission(AssetsPermissions.Add)
                || ctx.User.HasPermission(AssetsPermissions.Edit)))
            .AddPolicy(AssetsPermissions.Add, policy => policy.RequireAssertion(ctx =>
                ctx.User.HasPermission(AssetsPermissions.Add)
                || ctx.User.HasPermission(AssetsPermissions.Write)))
            .AddPolicy(AssetsPermissions.Edit, policy => policy.RequireAssertion(ctx =>
                ctx.User.HasPermission(AssetsPermissions.Edit)
                || ctx.User.HasPermission(AssetsPermissions.Write)));

        return services;
    }
}
