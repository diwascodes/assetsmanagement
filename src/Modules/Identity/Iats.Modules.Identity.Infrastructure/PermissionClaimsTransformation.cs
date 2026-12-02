using System.Security.Claims;
using Iats.Infrastructure.Common.Authorization;
using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Authentication;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class PermissionClaimsTransformation(
    IRolePermissionRepository rolePermissionRepository,
    ICacheService cacheService) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not { IsAuthenticated: true } || principal.HasClaim(c => c.Type == PermissionAuthorizationHandler.ClaimType))
            return principal;

        var identity = (ClaimsIdentity)principal.Identity;
        var roles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();

        foreach (var role in roles)
        {
            var permissions = await cacheService.GetOrCreateAsync(
                $"role-permissions:{role}",
                ct => rolePermissionRepository.GetPermissionsForRoleAsync(role, ct),
                TimeSpan.FromMinutes(5));

            foreach (var permission in permissions)
                identity.AddClaim(new Claim(PermissionAuthorizationHandler.ClaimType, permission));
        }

        return principal;
    }
}
