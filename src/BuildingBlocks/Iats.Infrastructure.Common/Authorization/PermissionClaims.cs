using System.Security.Claims;

namespace Iats.Infrastructure.Common.Authorization;

public static class PermissionAction
{
    public const string View = "view";
    public const string Add = "add";
    public const string Edit = "edit";
    public const string Delete = "delete";
}

public static class PermissionClaims
{
    public const string ModulePrefix = "module:";
    public const string SubModulePrefix = "submodule:";
    public const string SubModuleCodePrefix = "submodule-code:";
    public const string ModuleAnyPrefix = "module-any:";

    public static string NormalizeCode(string code) =>
        code.Trim().Replace(' ', '_').ToUpperInvariant();

    public static string Module(string moduleCode, string action) =>
        $"{ModulePrefix}{NormalizeCode(moduleCode)}:{action}";

    public static string ModuleAny(string moduleCode, string action) =>
        $"{ModuleAnyPrefix}{NormalizeCode(moduleCode)}:{action}";

    public static string SubModule(string moduleCode, string subModuleCode, string action) =>
        $"{SubModulePrefix}{NormalizeCode(moduleCode)}:{NormalizeCode(subModuleCode)}:{action}";

    public static string SubModuleCode(string subModuleCode, string action) =>
        $"{SubModuleCodePrefix}{NormalizeCode(subModuleCode)}:{action}";

    public static bool IsDynamicPolicy(string policyName) =>
        policyName.StartsWith(ModulePrefix, StringComparison.Ordinal)
        || policyName.StartsWith(SubModulePrefix, StringComparison.Ordinal)
        || policyName.StartsWith(SubModuleCodePrefix, StringComparison.Ordinal);
}

public static class ClaimsPrincipalPermissionExtensions
{
    public static bool HasPermission(this ClaimsPrincipal user, string permission) =>
        user.HasClaim(PermissionAuthorizationHandler.ClaimType, permission);

    public static bool HasModulePermission(
        this ClaimsPrincipal user,
        string moduleCode,
        string action = PermissionAction.View)
    {
        if (user.HasPermission(PermissionClaims.Module(moduleCode, action)))
            return true;

        return user.HasPermission(PermissionClaims.ModuleAny(moduleCode, action));
    }

    public static bool HasSubModulePermission(
        this ClaimsPrincipal user,
        string moduleCode,
        string subModuleCode,
        string action = PermissionAction.View) =>
        user.HasPermission(PermissionClaims.SubModule(moduleCode, subModuleCode, action))
        || user.HasPermission(PermissionClaims.SubModuleCode(subModuleCode, action))
        || user.HasPermission(PermissionClaims.Module(moduleCode, action));

    public static bool HasSubModuleCodePermission(
        this ClaimsPrincipal user,
        string subModuleCode,
        string action = PermissionAction.View) =>
        user.HasPermission(PermissionClaims.SubModuleCode(subModuleCode, action));
}
