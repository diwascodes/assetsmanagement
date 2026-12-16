using System.Diagnostics;
using Iats.Host.Models;
using Iats.Modules.Wab.Application;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Host.Controllers;

public sealed class HomeController(IWabTableDesignerService wabTableService) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        WabDashboardAssetSummaryDto summary;
        string? loadWarning = null;
        try
        {
            summary = await wabTableService.GetDashboardAssetSummaryAsync(cancellationToken);
            if (summary.FailedTableCount > 0)
            {
                loadWarning = $"{summary.FailedTableCount} asset {(summary.FailedTableCount == 1 ? "table" : "tables")} could not be queried.";
            }
        }
        catch
        {
            summary = new WabDashboardAssetSummaryDto(0, 0, 0, 0, [], []);
            loadWarning = "Asset counts are currently unavailable.";
        }

        return View(new DashboardViewModel(summary, loadWarning));
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var model = new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
        };

        return View(model);
    }
}
