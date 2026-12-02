using Asp.Versioning;
using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Assets.Api.Validation;
using Iats.Modules.Assets.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Assets.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/asset-categories")]
public sealed class AssetCategoriesController(IAssetCategoryService categoryService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AssetsPermissions.Read)]
    public async Task<IActionResult> GetAll([FromQuery] bool activeOnly = false, CancellationToken cancellationToken = default)
    {
        var categories = activeOnly
            ? await categoryService.GetActiveAsync(cancellationToken)
            : await categoryService.GetAllAsync(cancellationToken);

        return Ok(categories);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = AssetsPermissions.Read)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await categoryService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpGet("by-code/{code}")]
    [Authorize(Policy = AssetsPermissions.Read)]
    public async Task<IActionResult> GetByCode(string code, CancellationToken cancellationToken)
    {
        var result = await categoryService.GetByCodeAsync(code, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpPost]
    [Authorize(Policy = AssetsPermissions.Write)]
    public async Task<IActionResult> Create(CreateAssetCategoryRequest request, CancellationToken cancellationToken)
    {
        var validationErrors = CreateAssetCategoryRequestValidator.Validate(request);
        if (validationErrors is not null)
            return ValidationProblem(new ValidationProblemDetails(validationErrors.ToDictionary(e => e.Key, e => e.Value)));

        var result = await categoryService.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id, version = "1.0" }, result.Value)
            : MapFailure(result.Error);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AssetsPermissions.Write)]
    public async Task<IActionResult> Update(Guid id, UpdateAssetCategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await categoryService.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : MapFailure(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationExtensions.AdminRolePolicy)]
    [Authorize(Policy = AssetsPermissions.Delete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await categoryService.DeleteAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : MapFailure(result.Error);
    }

    private IActionResult MapFailure(Error error) => error.Type switch
    {
        ErrorType.NotFound => NotFound(error),
        ErrorType.Conflict => Conflict(error),
        ErrorType.Validation => BadRequest(error),
        _ => BadRequest(error),
    };
}
