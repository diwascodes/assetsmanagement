using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab/Lookup")]
[Authorize]
public sealed partial class WabLookupUiController(
    IWabTableDesignerService tableService,
    IPermissionSetupState? permissionSetupState = null) : Controller
{
    private const string RecordKeyField = "__RecordKey";

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? tableId = null,
        CancellationToken cancellationToken = default)
    {
        var allTables = await tableService.GetTablesAsync(cancellationToken);
        var createdLookups = allTables
            .Where(t => t.IsLookup && string.Equals(t.Status, "Created", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (tableId.HasValue)
        {
            var requested = createdLookups.FirstOrDefault(t => t.Id == tableId.Value);
            if (requested is not null &&
                !await WabTablePermissionHelper.HasTablePermissionAsync(
                    User, permissionSetupState, requested.IsLookup, requested.AssetCategory, requested.TableName,
                    PermissionAction.View, allowFormDesignerFallback: false, cancellationToken))
            {
                return Forbid();
            }
        }

        var lookupTables = new List<WabTableSummaryDto>(createdLookups.Count);
        foreach (var t in createdLookups)
        {
            if (await WabTablePermissionHelper.HasTablePermissionAsync(
                User, permissionSetupState, t.IsLookup, t.AssetCategory, t.TableName,
                PermissionAction.View, allowFormDesignerFallback: false, cancellationToken))
            {
                lookupTables.Add(t);
            }
        }

        if (!tableId.HasValue && lookupTables.Count == 0 && createdLookups.Count > 0 &&
            !await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
        {
            return Forbid();
        }

        var selectedId = tableId.HasValue && lookupTables.Any(t => t.Id == tableId.Value)
            ? tableId
            : lookupTables.FirstOrDefault()?.Id;

        WabTableDetailDto? activeTable = selectedId.HasValue
            ? await tableService.GetTableDetailAsync(selectedId.Value, cancellationToken)
            : null;

        var formFields = ResolveFormFields(activeTable);
        var lookups = new Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>>(StringComparer.OrdinalIgnoreCase);
        var displayMaps = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var records = new WabTableRecordsDto([], []);
        string? loadError = null;
        string? pkColumn = null;
        bool canAdd = false, canEdit = false;

        if (activeTable is not null)
        {
            (_, canAdd, canEdit, _) = await WabTablePermissionHelper.GetTablePermissionsAsync(
                User, permissionSetupState, activeTable.IsLookup, activeTable.AssetCategory, activeTable.TableName,
                allowFormDesignerFallback: false, cancellationToken);

            pkColumn = activeTable.Columns
                .FirstOrDefault(c => c.IsActive && c.IsPrimaryKey)?.ColumnName;

            var recResult = await tableService.GetLookupRecordsAsync(activeTable.Id, cancellationToken);
            if (recResult.IsSuccess)
                records = recResult.Value;
            else
                loadError = recResult.Error.Message;

            (lookups, displayMaps) = await WabFkDisplayLookupHelper.LoadForeignKeyLookupsAsync(
                tableService,
                activeTable,
                formFields,
                records,
                cancellationToken);
        }

        return View("Index", new WabLookupIndexViewModel(
            lookupTables,
            activeTable,
            formFields,
            lookups,
            records,
            pkColumn,
            loadError,
            displayMaps,
            canAdd,
            canEdit));
    }

    [HttpGet("{tableId:guid}/CascadeOptions")]
    public async Task<IActionResult> CascadeOptions(
        Guid tableId,
        [FromQuery] string columnName,
        [FromQuery] string? parentValue = null,
        CancellationToken cancellationToken = default)
    {
        if (!await HasLookupPermissionAsync(tableId, PermissionAction.View, cancellationToken))
            return Forbid();

        var rows = await tableService.GetFormCascadeLookupRowsAsync(tableId, columnName, parentValue, cancellationToken);
        return Ok(rows);
    }

    [HttpPost("{tableId:guid}/Insert")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> InsertRecord(
        Guid tableId,
        IFormCollection form,
        CancellationToken cancellationToken = default)
    {
        if (!await HasLookupPermissionAsync(tableId, PermissionAction.Add, cancellationToken))
            return Forbid();

        var values = ExtractFieldValues(form);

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

    [HttpPost("{tableId:guid}/Update")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateRecord(
        Guid tableId,
        IFormCollection form,
        CancellationToken cancellationToken = default)
    {
        if (!await HasLookupPermissionAsync(tableId, PermissionAction.Edit, cancellationToken))
            return Forbid();
        var keyValue = form[RecordKeyField].LastOrDefault() ?? string.Empty;
        var values = ExtractFieldValues(form);

        var result = await tableService.UpdateTableRecordAsync(
            tableId,
            new UpdateWabTableRecordRequest(keyValue, values),
            cancellationToken);

        if (result.IsFailure)
            TempData["ErrorMessage"] = result.Error.Message;
        else
            TempData["StatusMessage"] = result.Value.Message;

        return RedirectToAction(nameof(Index), new { tableId });
    }

    private async Task<bool> HasLookupPermissionAsync(Guid tableId, string action, CancellationToken cancellationToken)
    {
        if (await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
            return true;

        var table = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return false;

        return await WabTablePermissionHelper.HasTablePermissionAsync(
            User, permissionSetupState, table.IsLookup, table.AssetCategory, table.TableName,
            action, allowFormDesignerFallback: false, cancellationToken);
    }

    private static Dictionary<string, string?> ExtractFieldValues(IFormCollection form)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in form.Keys)
        {
            if (string.Equals(key, "__RequestVerificationToken", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, RecordKeyField, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            values[key] = form[key].LastOrDefault();
        }
        return values;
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
