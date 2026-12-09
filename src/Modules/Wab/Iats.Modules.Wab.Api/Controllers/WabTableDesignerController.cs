using Asp.Versioning;
using Iats.Modules.Wab.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/wab/tables")]
public sealed class WabTableDesignerController(IWabTableDesignerService tableService) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = WabPermissions.Read)]
    public async Task<IActionResult> GetAll([FromQuery] Guid? schemaId = null, CancellationToken cancellationToken = default)
    {
        var tables = await tableService.GetTablesAsync(schemaId, cancellationToken);
        return Ok(tables);
    }

    [HttpGet("{tableId:guid}")]
    [Authorize(Policy = WabPermissions.Read)]
    public async Task<IActionResult> GetById(Guid tableId, CancellationToken cancellationToken)
    {
        var detail = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpPost]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> CreateDraft([FromBody] CreateWabTableRequest request, CancellationToken cancellationToken)
    {
        var result = await tableService.CreateDraftTableAsync(request, User.Identity?.Name, cancellationToken);
        if (result.IsFailure)
            return MapFailure(result.Error);

        return Created($"/api/v1/wab/tables/{result.Value.Id}", result.Value);
    }

    [HttpPut("{tableId:guid}")]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> SaveDraft(Guid tableId, [FromBody] SaveWabTableDraftRequest request, CancellationToken cancellationToken)
    {
        var result = await tableService.SaveDraftAsync(tableId, request, User.Identity?.Name, cancellationToken);
        return result.IsFailure ? MapFailure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/validate")]
    [Authorize(Policy = WabPermissions.Read)]
    public async Task<IActionResult> Validate(Guid tableId, CancellationToken cancellationToken)
    {
        var result = await tableService.ValidateTableAsync(tableId, cancellationToken);
        return result.IsFailure ? MapFailure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/execute")]
    [Authorize(Policy = WabPermissions.ExecuteDdl)]
    public async Task<IActionResult> Execute(
        Guid tableId,
        [FromBody] ExecuteWabTableDdlRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var result = await tableService.ExecuteCreateTableDdlAsync(
            tableId,
            request?.ManualSql,
            User.Identity?.Name,
            cancellationToken);

        return result.IsFailure ? MapFailure(result.Error) : Ok(result.Value);
    }

    private IActionResult MapFailure(Error error) =>
        error.Type switch
        {
            ErrorType.Conflict => Conflict(new { error = error.Message, code = error.Code }),
            ErrorType.NotFound => NotFound(new { error = error.Message, code = error.Code }),
            _ => BadRequest(new { error = error.Message, code = error.Code })
        };
}
