using Asp.Versioning;
using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Assets.Api.Validation;
using Iats.Modules.Assets.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Assets.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/assets")]
public sealed class AssetsController(IAssetService assetService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AssetsPermissions.Read)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var assets = await assetService.GetAllAsync(cancellationToken);
        return Ok(assets);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = AssetsPermissions.Read)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await assetService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpPost]
    [Authorize(Policy = AssetsPermissions.Write)]
    public async Task<IActionResult> Create(CreateAssetRequest request, CancellationToken cancellationToken)
    {
        var validationErrors = CreateAssetRequestValidator.Validate(request);
        if (validationErrors is not null)
            return ValidationProblem(new ValidationProblemDetails(validationErrors.ToDictionary(e => e.Key, e => e.Value)));

        var result = await assetService.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id, version = "1.0" }, result.Value)
            : BadRequest(result.Error);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AssetsPermissions.Write)]
    public async Task<IActionResult> Update(Guid id, UpdateAssetRequest request, CancellationToken cancellationToken)
    {
        var result = await assetService.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationExtensions.AdminRolePolicy)]
    [Authorize(Policy = AssetsPermissions.Delete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await assetService.DeleteAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : NotFound();
    }
}
