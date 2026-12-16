using System.Text;
using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab/Designer")]
[Authorize]
public sealed class WabTableDesignerUiController(
    IWabTableDesignerService tableService,
    IWabMetadataCatalogService catalogService,
    IPermissionSetupState? permissionSetupState = null) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? tableId = null,
        [FromQuery] string? tab = null,
        [FromQuery] string? category = null,
        CancellationToken cancellationToken = default)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();
        var tables = await tableService.GetTablesAsync(cancellationToken);

        Guid? selectedId = null;
        string activeCategory;

        if (tableId.HasValue)
        {
            selectedId = tableId.Value;
            var matched = tables.FirstOrDefault(t => t.Id == tableId.Value);
            activeCategory = matched?.IsLookup == true ? "lookup" : "main";
        }
        else if (string.Equals(category, "lookup", StringComparison.OrdinalIgnoreCase))
        {
            activeCategory = "lookup";
            selectedId = tables.FirstOrDefault(t => t.IsLookup)?.Id;
        }
        else if (string.Equals(category, "main", StringComparison.OrdinalIgnoreCase))
        {
            activeCategory = "main";
            selectedId = tables.FirstOrDefault(t => !t.IsLookup)?.Id;
        }
        else
        {
            var defaultMain = tables.FirstOrDefault(t => !t.IsLookup);
            if (defaultMain is not null)
            {
                activeCategory = "main";
                selectedId = defaultMain.Id;
            }
            else
            {
                var defaultAny = tables.FirstOrDefault();
                activeCategory = defaultAny?.IsLookup == true ? "lookup" : "main";
                selectedId = defaultAny?.Id;
            }
        }

        WabTableDetailDto? activeTable = selectedId.HasValue
            ? await tableService.GetTableDetailAsync(selectedId.Value, cancellationToken)
            : null;

        if (activeTable is not null)
            activeCategory = activeTable.IsLookup ? "lookup" : "main";

        var dataTypes = await catalogService.GetDataTypesAsync(activeOnly: true, cancellationToken);
        var referenceTables = await tableService.GetReferenceTableOptionsAsync(activeTable?.Id, cancellationToken);

        var activeTab = tab is "relationships" or "sql" ? tab : "columns";

        return View("Index", new WabTableDesignerIndexViewModel(
            tables,
            activeTable,
            dataTypes,
            referenceTables,
            activeTab,
            activeCategory));
    }

    [HttpGet("{tableId:guid}/Detail")]
    public async Task<IActionResult> GetTableDetail(Guid tableId, CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();

        var activeTable = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (activeTable is null)
            return NotFound(new { error = "Table definition was not found." });

        var referenceTables = await tableService.GetReferenceTableOptionsAsync(activeTable.Id, cancellationToken);
        return Ok(new { activeTable, referenceTables });
    }

    [HttpPost("CreateTable")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTable(
        [FromBody] CreateWabTableRequest request,
        CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.Add, cancellationToken))
            return Forbid();

        var result = await tableService.CreateDraftTableAsync(request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        TempData["StatusMessage"] = $"Draft table '{result.Value.SchemaName}.{result.Value.TableName}' created.";
        return Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDraft(
        Guid tableId,
        [FromBody] SaveWabTableDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.Edit, cancellationToken))
            return Forbid();

        var result = await tableService.SaveDraftAsync(tableId, request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        return Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Execute")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteDdl(
        Guid tableId,
        [FromBody] ExecuteWabTableDdlRequest? request,
        CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.Edit, cancellationToken))
            return Forbid();

        var result = await tableService.ExecuteCreateTableDdlAsync(
            tableId,
            request?.ManualSql,
            User.Identity?.Name,
            cancellationToken);

        if (result.IsFailure)
            return MapJsonError(result.Error);

        TempData["StatusMessage"] = result.Value.Message;
        return Ok(result.Value);
    }

    [HttpGet("{tableId:guid}/ExportSql")]
    public async Task<IActionResult> ExportSql(Guid tableId, CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();

        var detail = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (detail is null)
            return NotFound();

        var fileName = $"{detail.SchemaName}_{detail.TableName}.sql";
        var bytes = Encoding.UTF8.GetBytes(detail.Validation.GeneratedDdl);
        return File(bytes, "application/sql", fileName);
    }

    [HttpGet("ReferencePreview")]
    public async Task<IActionResult> ReferencePreview(
        [FromQuery] string schemaName,
        [FromQuery] string tableName,
        [FromQuery] string columnName,
        [FromQuery] Guid? tableId = null,
        CancellationToken cancellationToken = default)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();

        var rows = await tableService.GetReferenceSampleRowsAsync(schemaName, tableName, columnName, tableId, cancellationToken);
        return Ok(rows);
    }

    [HttpGet("CascadeFilterCandidates")]
    public async Task<IActionResult> CascadeFilterCandidates(
        [FromQuery] string targetSchema,
        [FromQuery] string targetTable,
        [FromQuery] string? parentFkReference = null,
        [FromQuery] Guid? tableId = null,
        CancellationToken cancellationToken = default)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();

        var candidates = await tableService.GetCascadeFilterCandidatesAsync(
            targetSchema,
            targetTable,
            parentFkReference,
            tableId,
            cancellationToken);
        return Ok(candidates);
    }

    [HttpGet("{tableId:guid}/ChildSectionCandidates")]
    public async Task<IActionResult> ChildSectionCandidates(Guid tableId, CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.View, cancellationToken))
            return Forbid();

        var candidates = await tableService.GetChildSectionCandidatesAsync(tableId, cancellationToken);
        return Ok(candidates);
    }

    [HttpPost("{tableId:guid}/ChildSections")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveChildSection(
        Guid tableId,
        [FromBody] SaveWabChildSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.Edit, cancellationToken))
            return Forbid();

        var result = await tableService.SaveChildSectionAsync(tableId, request, User?.Identity?.Name, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
    }

    [HttpDelete("{tableId:guid}/ChildSections/{sectionId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteChildSection(
        Guid tableId,
        Guid sectionId,
        CancellationToken cancellationToken)
    {
        if (!await WabTablePermissionHelper.HasTableDesignerPermissionAsync(User, permissionSetupState, PermissionAction.Delete, cancellationToken))
            return Forbid();

        var result = await tableService.DeleteChildSectionAsync(tableId, sectionId, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(new { deleted = true });
    }

    private IActionResult MapJsonError(Error error)
    {
        var statusCode = error.Type switch
        {
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };
        return StatusCode(statusCode, new { error = error.Message, code = error.Code });
    }
}
