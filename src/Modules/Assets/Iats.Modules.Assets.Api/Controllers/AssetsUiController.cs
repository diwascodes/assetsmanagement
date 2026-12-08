using Iats.Modules.Assets.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Assets.Api.Controllers;

[Route("Assets")]
[Authorize(Policy = AssetsPermissions.Read)]
public sealed class AssetsUiController(IAssetService assetService) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var assets = await assetService.GetAllAsync(cancellationToken);
        return View(assets);
    }

    // Displays the create form only; submission is not wired up yet.
    [HttpGet("Create")]
    [Authorize(Policy = AssetsPermissions.Add)]
    public IActionResult Create() => View();

    [HttpGet("Details/{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var result = await assetService.GetByIdAsync(id, cancellationToken);
        return View(result.IsSuccess ? result.Value : null);
    }
}
