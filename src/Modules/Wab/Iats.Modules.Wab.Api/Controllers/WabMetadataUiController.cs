using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab")]
[Authorize(Policy = WabPermissions.Read)]
public sealed class WabMetadataUiController(
    IWabMetadataCatalogService catalogService,
    IWabSchemaService schemaService,
    IWabSchemaProvisioner schemaProvisioner) : Controller
{
    [HttpGet("")]
    [HttpGet("Metadata")]
    public async Task<IActionResult> Index(
        [FromQuery] string? category = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var tables = await catalogService.GetFoundationTableSummariesAsync(cancellationToken);
            var environments = await catalogService.GetEnvironmentsAsync(activeOnly: false, cancellationToken);
            var allDataTypes = await catalogService.GetDataTypesAsync(activeOnly: false, cancellationToken);
            var connections = await schemaService.GetConnectionsAsync(cancellationToken);
            var schemas = await schemaService.GetSchemasAsync(cancellationToken);

            var categories = allDataTypes
                .Select(dt => dt.Category)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            var filteredTypes = string.IsNullOrWhiteSpace(category)
                ? allDataTypes
                : allDataTypes.Where(dt => string.Equals(dt.Category, category.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

            return View("Index", new WabMetadataIndexViewModel(
                "wab_meta",
                tables,
                environments,
                filteredTypes,
                connections,
                schemas,
                categories,
                category,
                IsProvisioned: true,
                LoadError: null));
        }
        catch (Exception ex)
        {
            return View("Index", new WabMetadataIndexViewModel(
                "wab_meta",
                [],
                [],
                [],
                [],
                [],
                [],
                category,
                IsProvisioned: false,
                LoadError: ex.Message));
        }
    }

    [HttpPost("Metadata/Provision")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.ManageSettings)]
    public async Task<IActionResult> Provision(CancellationToken cancellationToken)
    {
        var status = await schemaProvisioner.EnsureProvisionedAsync(cancellationToken);
        TempData["StatusMessage"] =
            $"Verified schema '{status.SchemaName}' ({status.ProvisionedTables.Count} foundation tables, {status.EnvironmentSeedCount} environments, {status.DataTypeSeedCount} PostgreSQL data types).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Schemas/Create")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.ManageSchemas)]
    public async Task<IActionResult> CreateSchema(
        [FromForm] CreateWabSchemaFormModel form,
        CancellationToken cancellationToken)
    {
        var isAjax = string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        var result = await schemaService.CreateSchemaAsync(
            new CreateWabSchemaRequest(
                form.ConnectionId,
                form.SchemaName,
                form.DisplayName,
                form.ApplicationModule,
                form.Description,
                form.CreatePhysicalSchema),
            User.Identity?.Name,
            cancellationToken);

        if (result.IsFailure)
        {
            if (isAjax)
            {
                var statusCode = result.Error.Type switch
                {
                    ErrorType.Conflict => StatusCodes.Status409Conflict,
                    ErrorType.NotFound => StatusCodes.Status404NotFound,
                    _ => StatusCodes.Status400BadRequest
                };
                return StatusCode(statusCode, new { error = result.Error.Message, code = result.Error.Code });
            }

            TempData["ErrorMessage"] = result.Error.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["StatusMessage"] = result.Value.Message;
        if (isAjax)
            return Ok(new { message = result.Value.Message, schema = result.Value.Schema });

        return RedirectToAction(nameof(Index));
    }
}
