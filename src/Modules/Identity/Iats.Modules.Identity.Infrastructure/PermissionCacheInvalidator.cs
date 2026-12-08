using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class PermissionCacheInvalidator(ICacheService cacheService) : IPermissionCacheInvalidator
{
    public void InvalidateRole(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            return;

        cacheService.Remove($"role-permissions:{roleName}");
        cacheService.Remove($"role-module-permissions:{roleName}");
    }

    public void InvalidateAllRoles(IEnumerable<string> roleNames)
    {
        foreach (var roleName in roleNames.Distinct(StringComparer.OrdinalIgnoreCase))
            InvalidateRole(roleName);
    }
}
