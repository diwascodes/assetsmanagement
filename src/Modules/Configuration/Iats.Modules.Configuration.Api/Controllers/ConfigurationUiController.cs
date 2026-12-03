using Iats.Modules.Configuration.Api.Models;
using Iats.Modules.Configuration.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Configuration.Api.Controllers;

[Route("Configuration")]
//[Authorize(Policy = ConfigurationPermissions.Read)]
public sealed class ConfigurationUiController(ILookupValueService lookupValueService) : Controller
{
    [HttpGet("")]
    [HttpGet("LookupValues")]
    public async Task<IActionResult> Index(
        [FromQuery] string? lookupType = null,
        [FromQuery] bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        var types = await lookupValueService.GetLookupTypesAsync(cancellationToken);
        var items = await lookupValueService.GetAllAsync(lookupType, activeOnly, cancellationToken);

        return View("Index", new LookupValuesIndexViewModel(items, types, lookupType, activeOnly));
    }
}
