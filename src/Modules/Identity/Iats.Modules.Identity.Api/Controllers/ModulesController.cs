using System.Net;
using Iats.Modules.Identity.Api.Filters;
using Iats.Modules.Identity.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[Route("Account/Modules")]
[RequireIdentityAccess]
public sealed class ModulesController(
    IModuleService moduleService,
    IIdentityService identityService,
    IPermissionCacheInvalidator cacheInvalidator,
    IRolePermissionService? rolePermissionService = null) : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View();

    [HttpGet("Tree")]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken)
    {
        if (rolePermissionService is not null)
            await rolePermissionService.SyncWabMenusAsync(cancellationToken);

        var modules = await moduleService.GetTreeAsync(cancellationToken);
        var nodes = new List<object>();

        foreach (var module in modules)
        {
            var encodedName = WebUtility.HtmlEncode(module.Name);
            var encodedCode = WebUtility.HtmlEncode(module.Code);
            var statusBadge = module.IsActive
                ? string.Empty
                : " <span class=\"badge text-bg-secondary ms-1\">Inactive</span>";

            nodes.Add(new
            {
                id = $"m-{module.Id}",
                parent = "#",
                text = $"{encodedName} <small class=\"text-muted ms-1\">({encodedCode})</small>{statusBadge}",
                icon = "bi bi-folder2-open text-primary",
                state = new { opened = true },
                data = new
                {
                    entityType = "module",
                    entityId = module.Id,
                    code = module.Code,
                    name = module.Name,
                    description = module.Description,
                    sortOrder = module.SortOrder,
                    isActive = module.IsActive,
                },
            });

            foreach (var sub in module.SubModules)
            {
                var subName = WebUtility.HtmlEncode(sub.Name);
                var subCode = WebUtility.HtmlEncode(sub.Code);
                var subStatusBadge = sub.IsActive
                    ? string.Empty
                    : " <span class=\"badge text-bg-secondary ms-1\">Inactive</span>";

                nodes.Add(new
                {
                    id = $"s-{sub.Id}",
                    parent = $"m-{module.Id}",
                    text = $"{subName} <small class=\"text-muted ms-1\">({subCode})</small>{subStatusBadge}",
                    icon = "bi bi-file-earmark-text text-secondary",
                    data = new
                    {
                        entityType = "submodule",
                        entityId = sub.Id,
                        moduleId = sub.ModuleId,
                        parentName = module.Name,
                        code = sub.Code,
                        name = sub.Name,
                        description = sub.Description,
                        sortOrder = sub.SortOrder,
                        isActive = sub.IsActive,
                    },
                });
            }
        }

        return Json(nodes);
    }

    [HttpPost("CreateModule")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateModule([FromBody] SaveModuleRequest request, CancellationToken cancellationToken)
    {
        var result = await moduleService.CreateModuleAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpPut("UpdateModule/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateModule(int id, [FromBody] SaveModuleRequest request, CancellationToken cancellationToken)
    {
        var result = await moduleService.UpdateModuleAsync(id, request, cancellationToken);
        if (result.IsSuccess)
            await InvalidateAllRoleCachesAsync(cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpDelete("DeleteModule/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteModule(int id, CancellationToken cancellationToken)
    {
        var result = await moduleService.DeleteModuleAsync(id, cancellationToken);
        if (result.IsSuccess)
            await InvalidateAllRoleCachesAsync(cancellationToken);

        return result.IsSuccess ? Ok() : MapFailure(result.Error);
    }

    [HttpPost("CreateSubModule")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubModule([FromBody] SaveSubModuleRequest request, CancellationToken cancellationToken)
    {
        var result = await moduleService.CreateSubModuleAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpPut("UpdateSubModule/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSubModule(int id, [FromBody] SaveSubModuleRequest request, CancellationToken cancellationToken)
    {
        var result = await moduleService.UpdateSubModuleAsync(id, request, cancellationToken);
        if (result.IsSuccess)
            await InvalidateAllRoleCachesAsync(cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpDelete("DeleteSubModule/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSubModule(int id, CancellationToken cancellationToken)
    {
        var result = await moduleService.DeleteSubModuleAsync(id, cancellationToken);
        if (result.IsSuccess)
            await InvalidateAllRoleCachesAsync(cancellationToken);

        return result.IsSuccess ? Ok() : MapFailure(result.Error);
    }

    private async Task InvalidateAllRoleCachesAsync(CancellationToken cancellationToken)
    {
        var roles = await identityService.GetRolesAsync(cancellationToken);
        cacheInvalidator.InvalidateAllRoles(roles.Select(r => r.Name));
    }

    private IActionResult MapFailure(Error error) => error.Type switch
    {
        ErrorType.NotFound => NotFound(new { message = error.Message }),
        ErrorType.Conflict => Conflict(new { message = error.Message }),
        _ => BadRequest(new { message = error.Message }),
    };
}
