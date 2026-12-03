using Asp.Versioning;
using Iats.Modules.Configuration.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Configuration.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/lookup-values")]
public sealed class LookupValuesController(ILookupValueService lookupValueService) : ControllerBase
{
    [HttpGet]
    //[Authorize(Policy = ConfigurationPermissions.Read)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? lookupType = null,
        [FromQuery] bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        var values = await lookupValueService.GetAllAsync(lookupType, activeOnly, cancellationToken);
        return Ok(values);
    }
}
