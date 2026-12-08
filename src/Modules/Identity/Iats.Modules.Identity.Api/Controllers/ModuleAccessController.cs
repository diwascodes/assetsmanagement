using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Identity.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[Authorize]
[Route("Modules/Access")]
public sealed class ModuleAccessController(IModuleService moduleService) : Controller
{
    [HttpGet("{moduleCode}")]
    [HttpGet("{moduleCode}/{subModuleCode}")]
    public async Task<IActionResult> Index(
        string moduleCode,
        string? subModuleCode = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedModuleCode = PermissionClaims.NormalizeCode(moduleCode);
        var normalizedSubCode = string.IsNullOrWhiteSpace(subModuleCode)
            ? null
            : PermissionClaims.NormalizeCode(subModuleCode);

        var tree = await moduleService.GetTreeAsync(cancellationToken);
        var module = tree.FirstOrDefault(m => m.IsActive && m.Code == normalizedModuleCode);
        if (module is null)
            return NotFound();

        SubModuleDto? subModule = null;
        if (normalizedSubCode is not null)
        {
            subModule = module.SubModules.FirstOrDefault(s => s.IsActive && s.Code == normalizedSubCode);
            if (subModule is null)
                return NotFound();

            if (!User.IsInRole("Admin")
                && !User.HasSubModulePermission(module.Code, subModule.Code, PermissionAction.View))
            {
                return Forbid();
            }
        }
        else
        {
            if (!User.IsInRole("Admin")
                && !User.HasModulePermission(module.Code, PermissionAction.View))
            {
                return Forbid();
            }
        }

        var canView = User.IsInRole("Admin") || (subModule is not null
            ? User.HasSubModulePermission(module.Code, subModule.Code, PermissionAction.View)
            : User.HasModulePermission(module.Code, PermissionAction.View));

        var canAdd = User.IsInRole("Admin") || (subModule is not null
            ? User.HasSubModulePermission(module.Code, subModule.Code, PermissionAction.Add)
            : User.HasModulePermission(module.Code, PermissionAction.Add));

        var canEdit = User.IsInRole("Admin") || (subModule is not null
            ? User.HasSubModulePermission(module.Code, subModule.Code, PermissionAction.Edit)
            : User.HasModulePermission(module.Code, PermissionAction.Edit));

        var canDelete = User.IsInRole("Admin") || (subModule is not null
            ? User.HasSubModulePermission(module.Code, subModule.Code, PermissionAction.Delete)
            : User.HasModulePermission(module.Code, PermissionAction.Delete));

        return View(new ModuleAccessViewModel(module, subModule, canView, canAdd, canEdit, canDelete));
    }
}

public sealed record ModuleAccessViewModel(
    ModuleDto Module,
    SubModuleDto? SubModule,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete);
