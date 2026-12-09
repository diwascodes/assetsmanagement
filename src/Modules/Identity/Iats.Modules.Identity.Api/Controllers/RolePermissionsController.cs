using Iats.Modules.Identity.Api.Filters;
using Iats.Modules.Identity.Api.ViewModels;
using Iats.Modules.Identity.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Identity.Api.Controllers;

[Route("Account/RolePermissions")]
//[RequireIdentityAccess]
public sealed class RolePermissionsController(
    IIdentityService identityService,
    IRolePermissionService rolePermissionService) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(Guid? roleId = null, CancellationToken cancellationToken = default)
    {
        var roles = await identityService.GetRolesAsync(cancellationToken);

        Guid? selectedRoleId = roleId;
        if (!selectedRoleId.HasValue && roles.Count > 0)
            selectedRoleId = roles[0].Id;

        RoleModulePermissionMatrixDto? matrix = null;
        if (selectedRoleId.HasValue)
        {
            var matrixResult = await rolePermissionService.GetMatrixForRoleAsync(selectedRoleId.Value, cancellationToken);
            if (matrixResult.IsSuccess)
                matrix = matrixResult.Value;
            else
                TempData["ErrorMessage"] = matrixResult.Error.Message;
        }

        return View(new RolePermissionsViewModel
        {
            Roles = roles,
            SelectedRoleId = matrix?.RoleId ?? selectedRoleId,
            Matrix = matrix,
        });
    }

    [HttpGet("Matrix")]
    public async Task<IActionResult> GetMatrix(Guid roleId, CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.GetMatrixForRoleAsync(roleId, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpPost("Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(
        [FromBody] SaveRoleModulePermissionsRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.SaveForRoleAsync(request, cancellationToken);
        return result.IsSuccess
            ? Ok(new { message = "Permissions saved successfully." })
            : MapFailure(result.Error);
    }

    private IActionResult MapFailure(Error error) => error.Type switch
    {
        ErrorType.NotFound => NotFound(new { message = error.Message }),
        ErrorType.Conflict => Conflict(new { message = error.Message }),
        _ => BadRequest(new { message = error.Message }),
    };
}
