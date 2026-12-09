using System.Text;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab/Designer")]
[Authorize(Policy = WabPermissions.Read)]
public sealed class WabTableDesignerUiController(
    IWabTableDesignerService tableService,
    IWabSchemaService schemaService,
    IWabMetadataCatalogService catalogService) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? tableId = null,
        [FromQuery] Guid? schemaId = null,
        [FromQuery] string? tab = null,
        CancellationToken cancellationToken = default)
    {
        var tables = await tableService.GetTablesAsync(schemaId, cancellationToken);
        if (tables.Count == 0 && schemaId.HasValue)
            tables = await tableService.GetTablesAsync(null, cancellationToken);

        var selectedId = tableId ?? tables.FirstOrDefault()?.Id;
        WabTableDetailDto? activeTable = selectedId.HasValue
            ? await tableService.GetTableDetailAsync(selectedId.Value, cancellationToken)
            : null;

        var schemas = (await schemaService.GetSchemasAsync(cancellationToken))
            .Where(s => !s.IsSystem)
            .ToList();
        var connections = await schemaService.GetConnectionsAsync(cancellationToken) ?? [];
        var dataTypes = await catalogService.GetDataTypesAsync(activeOnly: true, cancellationToken);
        var referenceTables = await tableService.GetReferenceTableOptionsAsync(activeTable?.Id, cancellationToken);

        var activeTab = tab is "relationships" or "sql" ? tab : "columns";

        return View("Index", new WabTableDesignerIndexViewModel(
            tables,
            activeTable,
            schemas,
            dataTypes,
            referenceTables,
            activeTab,
            schemaId,
            connections));
    }

    [HttpGet("{tableId:guid}/Detail")]
    public async Task<IActionResult> GetTableDetail(Guid tableId, CancellationToken cancellationToken)
    {
        var activeTable = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (activeTable is null)
            return NotFound(new { error = "Table definition was not found." });

        var referenceTables = await tableService.GetReferenceTableOptionsAsync(activeTable.Id, cancellationToken);
        return Ok(new { activeTable, referenceTables });
    }

    [HttpPost("CreateTable")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> CreateTable(
        [FromBody] CreateWabTableRequest request,
        CancellationToken cancellationToken)
    {
        var result = await tableService.CreateDraftTableAsync(request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        TempData["StatusMessage"] = $"Draft table '{result.Value.SchemaName}.{result.Value.TableName}' created.";
        return Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Save")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> SaveDraft(
        Guid tableId,
        [FromBody] SaveWabTableDraftRequest request,
        CancellationToken cancellationToken)
    {
        var result = await tableService.SaveDraftAsync(tableId, request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        return Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Execute")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.ExecuteDdl)]
    public async Task<IActionResult> ExecuteDdl(
        Guid tableId,
        [FromBody] ExecuteWabTableDdlRequest? request,
        CancellationToken cancellationToken)
    {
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
        var rows = await tableService.GetReferenceSampleRowsAsync(schemaName, tableName, columnName, tableId, cancellationToken);
        return Ok(rows);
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
