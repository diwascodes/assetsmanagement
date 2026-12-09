using Asp.Versioning;
using Iats.Modules.Wab.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/wab/schemas")]
public sealed class WabSchemasController(IWabSchemaService schemaService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = WabPermissions.Read)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var schemas = await schemaService.GetSchemasAsync(cancellationToken);
        return Ok(schemas);
    }

    [HttpPost]
    [Authorize(Policy = WabPermissions.ManageSchemas)]
    public async Task<IActionResult> Create(
        [FromBody] CreateWabSchemaRequest request,
        CancellationToken cancellationToken)
    {
        var result = await schemaService.CreateSchemaAsync(request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message, code = result.Error.Code }),
                ErrorType.NotFound => NotFound(new { error = result.Error.Message, code = result.Error.Code }),
                _ => BadRequest(new { error = result.Error.Message, code = result.Error.Code })
            };
        }

        return Created($"/api/v1/wab/schemas/{result.Value.Schema.Id}", result.Value);
    }
}
