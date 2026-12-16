using System.Security.Claims;
using Iats.Infrastructure.Common.Authorization;
using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.AspNetCore.Authentication;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class PermissionClaimsTransformation(
    IRolePermissionRepository rolePermissionRepository,
    IRoleModulePermissionRepository roleModulePermissionRepository,
    ICacheService cacheService) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not { IsAuthenticated: true }
            || principal.HasClaim(c => c.Type == PermissionAuthorizationHandler.ClaimType))
        {
            return principal;
        }

        var identity = (ClaimsIdentity)principal.Identity;
        var roles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();
        var addedClaims = new HashSet<string>(StringComparer.Ordinal);

        foreach (var role in roles)
        {
            var legacyPermissions = await cacheService.GetOrCreateAsync(
                $"role-permissions:{role}",
                ct => rolePermissionRepository.GetPermissionsForRoleAsync(role, ct),
                TimeSpan.FromMinutes(5));

            foreach (var permission in legacyPermissions)
            {
                if (addedClaims.Add(permission))
                    identity.AddClaim(new Claim(PermissionAuthorizationHandler.ClaimType, permission));
            }

            var moduleClaims = await cacheService.GetOrCreateAsync(
                $"role-module-permissions:{role}",
                async ct =>
                {
                    var rows = await roleModulePermissionRepository.GetByRoleNameAsync(role, ct);
                    return BuildClaimsFromModulePermissions(rows);
                },
                TimeSpan.FromMinutes(5));

            foreach (var claim in moduleClaims)
            {
                if (addedClaims.Add(claim))
                    identity.AddClaim(new Claim(PermissionAuthorizationHandler.ClaimType, claim));
            }
        }

        return principal;
    }

    internal static IReadOnlyList<string> BuildClaimsFromModulePermissions(IEnumerable<RoleModulePermission> rows)
    {
        var claims = new HashSet<string>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            if (row.Module is null || !row.Module.IsActive)
                continue;

            var modCode = PermissionClaims.NormalizeCode(row.Module.Code);

            if (row.SubModuleId.HasValue)
            {
                if (row.SubModule is null || !row.SubModule.IsActive)
                    continue;

                var subCode = PermissionClaims.NormalizeCode(row.SubModule.Code);

                AddActionClaims(row.CanView, PermissionAction.View);
                AddActionClaims(row.CanAdd, PermissionAction.Add);
                AddActionClaims(row.CanEdit, PermissionAction.Edit);
                AddActionClaims(row.CanDelete, PermissionAction.Delete);

                MapWellKnownPermissions(subCode, row, claims);
                if (!string.Equals(modCode, WabMenuCodes.WabStudio, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(modCode, "WAB", StringComparison.OrdinalIgnoreCase))
                {
                    MapWellKnownPermissions(modCode, row, claims);
                }

                void AddActionClaims(bool allowed, string action)
                {
                    if (!allowed) return;
                    claims.Add(PermissionClaims.SubModule(modCode, subCode, action));
                    claims.Add(PermissionClaims.SubModuleCode(subCode, action));
                    claims.Add(PermissionClaims.ModuleAny(modCode, action));
                }
            }
            else
            {
                if (row.CanView) claims.Add(PermissionClaims.Module(modCode, PermissionAction.View));
                if (row.CanAdd) claims.Add(PermissionClaims.Module(modCode, PermissionAction.Add));
                if (row.CanEdit) claims.Add(PermissionClaims.Module(modCode, PermissionAction.Edit));
                if (row.CanDelete) claims.Add(PermissionClaims.Module(modCode, PermissionAction.Delete));

                MapWellKnownPermissions(modCode, row, claims);
            }
        }

        return claims.ToList();
    }

    private static void MapWellKnownPermissions(string code, RoleModulePermission row, HashSet<string> claims)
    {
        switch (code)
        {
            case "ASSETS":
            case "ASSET":
            case "CATALOG":
            case "ALL_ASSETS":
            case "ASSET_LIST":
            case "ASSET_CATEGORIES":
            case "ASSETS_MANAGEMENT":
                if (row.CanView) claims.Add("assets.read");
                if (row.CanAdd) claims.Add("assets.add");
                if (row.CanEdit) claims.Add("assets.edit");
                if (row.CanDelete) claims.Add("assets.delete");
                break;

            case "CREATE_ASSET":
                if (row.CanView)
                {
                    claims.Add("assets.read");
                    claims.Add("assets.add");
                }
                if (row.CanAdd) claims.Add("assets.add");
                if (row.CanEdit) claims.Add("assets.edit");
                if (row.CanDelete) claims.Add("assets.delete");
                break;

            case "CONFIGURATION":
            case "CONFIG":
            case "LOOKUP":
            case "LOOKUP_VALUES":
                if (row.CanView) claims.Add("configuration.read");
                if (row.CanAdd || row.CanEdit) claims.Add("configuration.write");
                if (row.CanDelete) claims.Add("configuration.delete");
                break;

            case "IDENTITY":
            case "ACCOUNT":
            case "SECURITY":
            case "ADMINISTRATION":
            case "USER_MANAGEMENT":
            case "USERS":
            case "MODULES":
            case "ROLES":
            case "ROLE_MANAGEMENT":
            case "ROLE_PERMISSIONS":
            case "PERMISSIONS":
                if (row.HasAnyPermission)
                    claims.Add(IdentityPermissions.ManageUsers);
                break;

            case "REPORTING":
            case "REPORTS":
            case "ASSETS_SUMMARY":
                if (row.CanView) claims.Add("reporting.view");
                break;

            case "NOTIFICATIONS":
            case "NOTIFICATION":
                if (row.CanView) claims.Add("notifications.view");
                if (row.CanAdd) claims.Add("notifications.send");
                break;

            case "WAB":
            case "WAB_STUDIO":
            case "WAB_META":
            case "WAB_METADATA":
            case WabMenuCodes.TableDesigner:
                if (row.CanView) claims.Add("wab.read");
                if (row.CanAdd || row.CanEdit)
                {
                    claims.Add("wab.schemas.manage");
                    claims.Add("wab.tables.design");
                    claims.Add("wab.ddl.execute");
                }
                if (row.CanDelete) claims.Add("wab.settings.manage");
                break;
        }
    }
}
