using System.Security.Claims;
using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Controllers;

internal static class WabTablePermissionHelper
{
    public static async Task<bool> IsBypassedAsync(
        ClaimsPrincipal? user,
        IPermissionSetupState? setupState,
        CancellationToken cancellationToken)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return true;

        if (user.IsInRole("Admin"))
            return true;

        if (setupState is not null && !await setupState.HasAnyConfiguredPermissionsAsync(cancellationToken))
            return true;

        return false;
    }

    public static async Task<bool> HasTablePermissionAsync(
        ClaimsPrincipal? user,
        IPermissionSetupState? setupState,
        bool isLookup,
        string? assetCategory,
        string tableName,
        string action,
        bool allowFormDesignerFallback,
        CancellationToken cancellationToken)
    {
        if (user is null || await IsBypassedAsync(user, setupState, cancellationToken))
            return true;

        var moduleCode = WabMenuCodes.ResolveModuleCode(isLookup, assetCategory);
        var subCode = WabMenuCodes.ForTable(tableName);

        if (user.HasSubModulePermission(moduleCode, subCode, action))
            return true;

        if (allowFormDesignerFallback &&
            user.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableFormDesigner, action))
        {
            return true;
        }

        return false;
    }

    public static async Task<(bool CanView, bool CanAdd, bool CanEdit, bool CanDelete)> GetTablePermissionsAsync(
        ClaimsPrincipal? user,
        IPermissionSetupState? setupState,
        bool isLookup,
        string? assetCategory,
        string tableName,
        bool allowFormDesignerFallback,
        CancellationToken cancellationToken)
    {
        if (await IsBypassedAsync(user, setupState, cancellationToken))
            return (true, true, true, true);

        return (
            await HasTablePermissionAsync(user, setupState, isLookup, assetCategory, tableName, PermissionAction.View, allowFormDesignerFallback, cancellationToken),
            await HasTablePermissionAsync(user, setupState, isLookup, assetCategory, tableName, PermissionAction.Add, allowFormDesignerFallback, cancellationToken),
            await HasTablePermissionAsync(user, setupState, isLookup, assetCategory, tableName, PermissionAction.Edit, allowFormDesignerFallback, cancellationToken),
            await HasTablePermissionAsync(user, setupState, isLookup, assetCategory, tableName, PermissionAction.Delete, allowFormDesignerFallback, cancellationToken));
    }

    public static async Task<bool> HasTableDesignerPermissionAsync(
        ClaimsPrincipal? user,
        IPermissionSetupState? setupState,
        string action,
        CancellationToken cancellationToken)
    {
        if (user is null || await IsBypassedAsync(user, setupState, cancellationToken))
            return true;

        if (user.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, action))
            return true;

        return action switch
        {
            PermissionAction.View => user.HasPermission(WabPermissions.Read),
            PermissionAction.Add or PermissionAction.Edit =>
                user.HasPermission(WabPermissions.DesignTables) || user.HasPermission(WabPermissions.ExecuteDdl),
            PermissionAction.Delete => user.HasPermission(WabPermissions.DesignTables),
            _ => false
        };
    }
}
