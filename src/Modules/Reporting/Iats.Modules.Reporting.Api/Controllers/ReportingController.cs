using Asp.Versioning;
using Iats.Modules.Reporting.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Reporting.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/reporting")]
public sealed class ReportingController(IReportingService reportingService) : ControllerBase
{
    [HttpGet("assets-summary")]
    [Authorize(Policy = ReportingPermissions.View)]
    public async Task<IActionResult> GetAssetsSummary(CancellationToken cancellationToken)
    {
        var summary = await reportingService.GenerateAssetsSummaryAsync(cancellationToken);
        return Ok(summary);
    }
}
