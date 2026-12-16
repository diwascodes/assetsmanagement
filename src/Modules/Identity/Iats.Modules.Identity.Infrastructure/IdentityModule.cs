using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Iats.Modules.Identity.Infrastructure.Providers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");

        services.AddDbContext<IdentityDbContext>(options =>
            options.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__EFMigrationsHistory", "identity")));

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
            });

        services.AddScoped<IClaimsTransformation, PermissionClaimsTransformation>();
        services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();
        services.AddScoped<IRoleModulePermissionRepository, RoleModulePermissionRepository>();
        services.AddScoped<IPermissionCacheInvalidator, PermissionCacheInvalidator>();
        services.AddScoped<IRolePermissionService, RolePermissionService>();
        services.AddScoped<IPermissionSetupState>(sp =>
            new RolePermissionSetupState(sp.GetRequiredService<IRoleModulePermissionRepository>()));
        services.AddScoped<IModuleRepository, ModuleRepository>();
        services.AddScoped<IModuleService, ModuleService>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddPermissionPolicy(IdentityPermissions.ManageUsers);

        services.AddScoped<IAuthenticationProvider, UsernamePasswordAuthenticationProvider>();
        services.AddScoped<IAuthenticationProvider, EntraIdAuthenticationProvider>();
        services.AddScoped<IAuthenticationProvider, LdapAuthenticationProvider>();
        services.AddScoped<AuthenticationProviderFactory>();

        return services;
    }
}
