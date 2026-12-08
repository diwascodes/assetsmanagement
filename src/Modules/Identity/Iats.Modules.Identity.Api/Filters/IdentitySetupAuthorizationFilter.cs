using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Iats.Modules.Identity.Api.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireIdentityAccessAttribute : TypeFilterAttribute
{
    public RequireIdentityAccessAttribute() : base(typeof(IdentitySetupAuthorizationFilter))
    {
    }
}

public sealed class IdentitySetupAuthorizationFilter(
    IRolePermissionService rolePermissionService) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;

        if (user.Identity?.IsAuthenticated == true)
        {
            if (user.IsInRole("Admin") || user.HasPermission(IdentityPermissions.ManageUsers))
                return;

            if (!await rolePermissionService.HasAnyConfiguredPermissionsAsync(context.HttpContext.RequestAborted))
                return;

            context.Result = new ForbidResult();
            return;
        }

        if (!await rolePermissionService.HasAnyConfiguredPermissionsAsync(context.HttpContext.RequestAborted))
            return;

        context.Result = new ChallengeResult();
    }
}
