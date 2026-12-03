using Asp.Versioning;
using Iats.Modules.Configuration.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Configuration.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/configuration")]
public sealed class ConfigurationController(IConfigurationService configurationService) : ControllerBase
{
    [HttpGet]
    //[Authorize(Policy = ConfigurationPermissions.Read)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var settings = await configurationService.GetAllAsync(cancellationToken);
        return Ok(settings);
    }
}
