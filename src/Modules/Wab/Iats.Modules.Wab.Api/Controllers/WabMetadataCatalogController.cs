using Asp.Versioning;
using Iats.Modules.Wab.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/wab/catalog")]
[Authorize(Policy = WabPermissions.Read)]
public sealed class WabMetadataCatalogController(IWabMetadataCatalogService catalogService) : ControllerBase
{
    [HttpGet("data-types")]
    public async Task<IActionResult> GetDataTypes(
        [FromQuery] bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var dataTypes = await catalogService.GetDataTypesAsync(activeOnly, cancellationToken);
        return Ok(dataTypes);
    }
}
