using System.Text.RegularExpressions;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab/FormDesigner")]
[Authorize(Policy = WabPermissions.Read)]
public sealed partial class WabTableFormDesignerUiController(
    IWabTableDesignerService tableService) : Controller
{
    [GeneratedRegex(@"^([a-z0-9_]+)\.([a-z0-9_]+)\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FkTargetRegex();

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? tableId = null,
        CancellationToken cancellationToken = default)
    {
        var allTables = await tableService.GetTablesAsync(schemaId: null, cancellationToken);
        var generatedTables = allTables
            .Where(t => string.Equals(t.Status, "Created", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var selectedId = tableId.HasValue && generatedTables.Any(t => t.Id == tableId.Value)
            ? tableId
            : generatedTables.FirstOrDefault()?.Id;

        WabTableDetailDto? activeTable = selectedId.HasValue
            ? await tableService.GetTableDetailAsync(selectedId.Value, cancellationToken)
            : null;

        var formFields = ResolveFormFields(activeTable);
        var lookups = new Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>>(StringComparer.OrdinalIgnoreCase);
        var records = new WabTableRecordsDto([], []);
        string? loadError = null;

        if (activeTable is not null)
        {
            foreach (var col in formFields.Where(c => c.IsForeignKey && !string.IsNullOrWhiteSpace(c.FkReference)))
            {
                if (!string.IsNullOrWhiteSpace(col.ParentColumnName) &&
                    !string.IsNullOrWhiteSpace(col.CascadeFilterColumn))
                {
                    continue;
                }

                var match = FkTargetRegex().Match(col.FkReference!.Trim());
                if (!match.Success)
                    continue;

                var rows = await tableService.GetReferenceSampleRowsAsync(
                    match.Groups[1].Value,
                    match.Groups[2].Value,
                    match.Groups[3].Value,
                    activeTable.Id,
                    cancellationToken);

                lookups[col.ColumnName] = rows;
            }

            var recResult = await tableService.GetTableRecordsAsync(activeTable.Id, cancellationToken);
            if (recResult.IsSuccess)
                records = recResult.Value;
            else
                loadError = recResult.Error.Message;
        }

        return View("Index", new WabTableFormDesignerViewModel(
            generatedTables,
            activeTable,
            formFields,
            lookups,
            records,
            loadError));
    }

    [HttpGet("{tableId:guid}/CascadeOptions")]
    public async Task<IActionResult> CascadeOptions(
        Guid tableId,
        [FromQuery] string columnName,
        [FromQuery] string? parentValue = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await tableService.GetFormCascadeLookupRowsAsync(tableId, columnName, parentValue, cancellationToken);
        return Ok(rows);
    }

    [HttpPost("{tableId:guid}/SaveRecord")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> SaveRecord(
        Guid tableId,
        IFormCollection form,
        CancellationToken cancellationToken = default)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in form.Keys)
        {
            if (string.Equals(key, "__RequestVerificationToken", StringComparison.OrdinalIgnoreCase))
                continue;

            values[key] = form[key].LastOrDefault();
        }

        var result = await tableService.SaveTableRecordAsync(
            tableId,
            new SaveWabTableRecordRequest(values),
            cancellationToken);

        if (result.IsFailure)
            TempData["ErrorMessage"] = result.Error.Message;
        else
            TempData["StatusMessage"] = result.Value.Message;

        return RedirectToAction(nameof(Index), new { tableId });
    }

    private static IReadOnlyList<WabColumnDto> ResolveFormFields(WabTableDetailDto? table)
    {
        if (table is null)
            return [];

        var active = table.Columns
            .Where(c => c.IsActive && !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.OrdinalPosition)
            .ToList();

        var formCols = active.Where(c => c.InForm).ToList();
        return formCols.Count > 0 ? formCols : active;
    }
}
