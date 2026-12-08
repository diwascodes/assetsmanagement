using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization;

namespace Iats.Infrastructure.Common.Authorization;

public static class AuthorizationExtensions
{
    public const string AdminRolePolicy = "AdminRole";

    public static IServiceCollection AddAuthorizationInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();

        services.AddAuthorizationBuilder()
            .AddPolicy(AdminRolePolicy, policy => policy.RequireRole("Admin"));

        return services;
    }

    public static IServiceCollection AddPermissionPolicy(this IServiceCollection services, string permission)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(permission, policy => policy.AddRequirements(new PermissionRequirement(permission)));

        return services;
    }
}
