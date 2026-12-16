using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Wab.Infrastructure;

public static class WabModule
{
    public static IServiceCollection AddWabModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");

        services.AddDbContext<WabDbContext>(options =>
            options.UseNpgsql(
                    connectionString,
                    npg => npg.MigrationsHistoryTable("__EFMigrationsHistory", WabDbContext.SchemaName))
                .UseSnakeCaseNamingConvention());

        services.AddScoped<IWabMetadataCatalogRepository, WabMetadataCatalogRepository>();
        services.AddScoped<IWabMetadataCatalogService, WabMetadataCatalogService>();
        services.AddScoped<IWabSchemaProvisioner, WabSchemaProvisioner>();
        services.AddScoped<IWabSchemaRepository, WabSchemaRepository>();
        services.AddScoped<IWabSchemaService, WabSchemaService>();
        services.AddScoped<IWabTableDesignerRepository, WabTableDesignerRepository>();
        services.AddScoped<IWabTableDesignerService, WabTableDesignerService>();
        services.AddScoped<IPhysicalSchemaExecutor, NpgsqlPhysicalSchemaExecutor>();
        services.AddScoped<IWabDefaultConnectionProvider, NpgsqlPhysicalSchemaExecutor>();
        services.AddScoped<IWabFileStorageService, LocalWabFileStorageService>();

        services.AddAuthorizationBuilder()
            .AddPolicy(WabPermissions.Read, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin")
                || ctx.User.HasPermission(WabPermissions.Read)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.View)))
            .AddPolicy(WabPermissions.ManageSchemas, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin") || ctx.User.HasPermission(WabPermissions.ManageSchemas)))
            .AddPolicy(WabPermissions.DesignTables, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin")
                || ctx.User.HasPermission(WabPermissions.DesignTables)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.Add)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.Edit)))
            .AddPolicy(WabPermissions.ManualEditSql, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin")
                || ctx.User.HasPermission(WabPermissions.ManualEditSql)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.Edit)))
            .AddPolicy(WabPermissions.ExecuteDdl, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin")
                || ctx.User.HasPermission(WabPermissions.ExecuteDdl)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.Add)
                || ctx.User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.Edit)))
            .AddPolicy(WabPermissions.ManageSettings, policy => policy.RequireAssertion(ctx =>
                ctx.User.IsInRole("Admin") || ctx.User.HasPermission(WabPermissions.ManageSettings)));

        services.AddPermissionPolicy(WabPermissions.ManageConnections);
        services.AddPermissionPolicy(WabPermissions.ExecuteProdDdl);
        services.AddPermissionPolicy(WabPermissions.ApproveChanges);

        return services;
    }
}
