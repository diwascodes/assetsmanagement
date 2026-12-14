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
    private const string RecordKeyField = "__RecordKey";

    [GeneratedRegex(@"^([a-z0-9_]+)\.([a-z0-9_]+)\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FkTargetRegex();

    public sealed record SaveChildRowBody(
        string ParentKeyValue,
        string? ChildKeyValue,
        Dictionary<string, string?> Values);

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? tableId = null,
        [FromQuery] string? recordKey = null,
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
        string? pkColumn = null;
        string? selectedKey = null;
        WabParentRecordDetailDto? selectedRecordDetail = null;

        if (activeTable is not null)
        {
            pkColumn = activeTable.Columns
                .FirstOrDefault(c => c.IsActive && c.IsPrimaryKey)?.ColumnName;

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

            if (!string.IsNullOrWhiteSpace(recordKey))
            {
                var detailRes = await tableService.GetParentRecordDetailAsync(activeTable.Id, recordKey.Trim(), cancellationToken);
                if (detailRes.IsSuccess)
                {
                    selectedKey = detailRes.Value.KeyValue;
                    selectedRecordDetail = detailRes.Value;
                }
                else
                {
                    loadError ??= detailRes.Error.Message;
                }
            }
        }

        return View("Index", new WabTableFormDesignerViewModel(
            generatedTables,
            activeTable,
            formFields,
            lookups,
            records,
            loadError,
            pkColumn,
            selectedKey,
            selectedRecordDetail));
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
        var recordKey = form[RecordKeyField].LastOrDefault();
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

        var isUpdate = !string.IsNullOrWhiteSpace(recordKey);
        var result = isUpdate
            ? await tableService.UpdateTableRecordAsync(
                tableId,
                new UpdateWabTableRecordRequest(recordKey!, values),
                cancellationToken)
            : await tableService.SaveTableRecordAsync(
                tableId,
                new SaveWabTableRecordRequest(values),
                cancellationToken);

        string? nextRecordKey = isUpdate ? recordKey!.Trim() : null;
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Message;
        }
        else
        {
            TempData["StatusMessage"] = result.Value.Message;
            if (!isUpdate)
            {
                var table = await tableService.GetTableDetailAsync(tableId, cancellationToken);
                var pkCol = table?.Columns.FirstOrDefault(c => c.IsActive && c.IsPrimaryKey)?.ColumnName;
                if (!string.IsNullOrWhiteSpace(pkCol) &&
                    result.Value.SavedRow.TryGetValue(pkCol, out var savedPk) &&
                    !string.IsNullOrWhiteSpace(savedPk))
                {
                    nextRecordKey = savedPk;
                }
            }
        }

        return RedirectToAction(nameof(Index), new { tableId, recordKey = nextRecordKey });
    }

    [HttpGet("{tableId:guid}/RecordDetail")]
    public async Task<IActionResult> GetRecordDetail(
        Guid tableId,
        [FromQuery] string keyValue,
        CancellationToken cancellationToken = default)
    {
        var result = await tableService.GetParentRecordDetailAsync(tableId, keyValue, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Child/{sectionId:guid}/SaveRow")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> SaveChildRow(
        Guid tableId,
        Guid sectionId,
        [FromBody] SaveChildRowBody body,
        CancellationToken cancellationToken = default)
    {
        var result = await tableService.SaveChildRowAsync(
            tableId,
            sectionId,
            body.ParentKeyValue,
            body.ChildKeyValue,
            new SaveWabTableRecordRequest(body.Values ?? new Dictionary<string, string?>()),
            cancellationToken);

        return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
    }

    [HttpDelete("{tableId:guid}/Child/{sectionId:guid}/Row")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> DeleteChildRow(
        Guid tableId,
        Guid sectionId,
        [FromQuery] string parentKeyValue,
        [FromQuery] string childKeyValue,
        CancellationToken cancellationToken = default)
    {
        var result = await tableService.DeleteChildRowAsync(tableId, sectionId, parentKeyValue, childKeyValue, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(new { deleted = true });
    }

    [HttpPost("{tableId:guid}/Child/{sectionId:guid}/Upload")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    [RequestSizeLimit(104_857_600)]
    public async Task<IActionResult> UploadChildAttachments(
        Guid tableId,
        Guid sectionId,
        [FromForm] string parentKeyValue,
        [FromForm] string? childKeyValue,
        [FromForm] List<IFormFile> files,
        CancellationToken cancellationToken = default)
    {
        var uploadInputs = new List<WabUploadFileInput>(files.Count);
        var openStreams = new List<Stream>(files.Count);

        try
        {
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                openStreams.Add(stream);
                uploadInputs.Add(new WabUploadFileInput(
                    file.FileName,
                    file.ContentType,
                    file.Length,
                    stream));
            }

            var result = await tableService.UploadChildAttachmentsAsync(
                tableId,
                sectionId,
                parentKeyValue,
                childKeyValue,
                uploadInputs,
                User?.Identity?.Name,
                cancellationToken);

            return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
        }
        finally
        {
            foreach (var s in openStreams)
                await s.DisposeAsync();
        }
    }

    [HttpPost("{tableId:guid}/JsonColumnUpload")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    [RequestSizeLimit(104_857_600)]
    public async Task<IActionResult> UploadJsonColumnAttachments(
        Guid tableId,
        [FromForm] string columnName,
        [FromForm] string attachmentType,
        [FromForm] string? fieldName,
        [FromForm] string? name,
        [FromForm] string? description,
        [FromForm] string? recordKey,
        [FromForm] List<IFormFile> files,
        CancellationToken cancellationToken = default)
    {
        var uploadInputs = new List<WabUploadFileInput>(files.Count);
        var openStreams = new List<Stream>(files.Count);

        try
        {
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                openStreams.Add(stream);
                uploadInputs.Add(new WabUploadFileInput(
                    file.FileName,
                    file.ContentType,
                    file.Length,
                    stream));
            }

            var result = await tableService.UploadJsonColumnAttachmentsAsync(
                tableId,
                columnName,
                attachmentType,
                name,
                description,
                recordKey,
                uploadInputs,
                User?.Identity?.Name,
                cancellationToken,
                fieldName);

            return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
        }
        finally
        {
            foreach (var s in openStreams)
                await s.DisposeAsync();
        }
    }

    [HttpGet("Attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var result = await tableService.DownloadAttachmentAsync(attachmentId, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        var (meta, stream) = result.Value;
        return File(stream, meta.ContentType, meta.OriginalFileName);
    }

    [HttpDelete("Attachments/{attachmentId:guid}")]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = WabPermissions.DesignTables)]
    public async Task<IActionResult> DeleteAttachment(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var result = await tableService.DeleteAttachmentAsync(attachmentId, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(new { deleted = true });
    }

    private IActionResult MapJsonError(SharedKernel.Error error)
    {
        var statusCode = error.Type switch
        {
            SharedKernel.ErrorType.Conflict => StatusCodes.Status409Conflict,
            SharedKernel.ErrorType.NotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };
        return StatusCode(statusCode, new { error = error.Message, code = error.Code });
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
