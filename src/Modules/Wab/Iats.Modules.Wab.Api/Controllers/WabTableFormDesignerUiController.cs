using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Wab.Api.Models;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Wab.Api.Controllers;

[Route("Wab/FormDesigner")]
[Authorize]
public sealed partial class WabTableFormDesignerUiController(
    IWabTableDesignerService tableService,
    IPermissionSetupState? permissionSetupState = null) : Controller
{
    private const string RecordKeyField = "__RecordKey";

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
        var allTables = await tableService.GetTablesAsync(cancellationToken);
        var createdTables = allTables
            .Where(t => string.Equals(t.Status, "Created", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (tableId.HasValue)
        {
            var requested = createdTables.FirstOrDefault(t => t.Id == tableId.Value);
            if (requested is not null &&
                !await WabTablePermissionHelper.HasTablePermissionAsync(
                    User, permissionSetupState, requested.IsLookup, requested.AssetCategory, requested.TableName,
                    PermissionAction.View, allowFormDesignerFallback: true, cancellationToken))
            {
                return Forbid();
            }
        }

        var generatedTables = new List<WabTableSummaryDto>(createdTables.Count);
        foreach (var t in createdTables)
        {
            if (await WabTablePermissionHelper.HasTablePermissionAsync(
                User, permissionSetupState, t.IsLookup, t.AssetCategory, t.TableName,
                PermissionAction.View, allowFormDesignerFallback: true, cancellationToken))
            {
                generatedTables.Add(t);
            }
        }

        if (!tableId.HasValue && generatedTables.Count == 0 && createdTables.Count > 0 &&
            !await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken) &&
            !User.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableFormDesigner, PermissionAction.View))
        {
            return Forbid();
        }

        var selectedId = tableId.HasValue && generatedTables.Any(t => t.Id == tableId.Value)
            ? tableId
            : generatedTables.FirstOrDefault()?.Id;

        WabTableDetailDto? activeTable = selectedId.HasValue
            ? await tableService.GetTableDetailAsync(selectedId.Value, cancellationToken)
            : null;

        var formFields = ResolveFormFields(activeTable);
        var lookups = new Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>>(StringComparer.OrdinalIgnoreCase);
        var displayMaps = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var records = new WabTableRecordsDto([], []);
        string? loadError = null;
        string? pkColumn = null;
        string? selectedKey = null;
        WabParentRecordDetailDto? selectedRecordDetail = null;
        bool canAdd = false, canEdit = false, canDelete = false;

        if (activeTable is not null)
        {
            (_, canAdd, canEdit, canDelete) = await WabTablePermissionHelper.GetTablePermissionsAsync(
                User, permissionSetupState, activeTable.IsLookup, activeTable.AssetCategory, activeTable.TableName,
                allowFormDesignerFallback: true, cancellationToken);

            pkColumn = activeTable.Columns
                .Where(c => c.IsActive && c.IsPrimaryKey)
                .OrderByDescending(c => !string.Equals(c.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault()?.ColumnName;

            var recResult = await tableService.GetTableRecordsAsync(activeTable.Id, cancellationToken);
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
            selectedRecordDetail,
            displayMaps,
            canAdd,
            canEdit,
            canDelete));
    }

    [HttpGet("{tableId:guid}/CascadeOptions")]
    public async Task<IActionResult> CascadeOptions(
        Guid tableId,
        [FromQuery] string columnName,
        [FromQuery] string? parentValue = null,
        CancellationToken cancellationToken = default)
    {
        if (!await HasPermissionForTableIdAsync(tableId, PermissionAction.View, cancellationToken))
            return Forbid();

        var rows = await tableService.GetFormCascadeLookupRowsAsync(tableId, columnName, parentValue, cancellationToken);
        return Ok(rows);
    }

    [HttpPost("{tableId:guid}/SaveRecord")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRecord(
        Guid tableId,
        IFormCollection form,
        CancellationToken cancellationToken = default)
    {
        var recordKey = form[RecordKeyField].LastOrDefault();
        var isUpdate = !string.IsNullOrWhiteSpace(recordKey);
        var requiredAction = isUpdate ? PermissionAction.Edit : PermissionAction.Add;

        if (!await HasPermissionForTableIdAsync(tableId, requiredAction, cancellationToken))
            return Forbid();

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

        var result = isUpdate
            ? await tableService.UpdateTableRecordAsync(
                tableId,
                new UpdateWabTableRecordRequest(recordKey!, values),
                cancellationToken)
            : await tableService.SaveTableRecordAsync(
                tableId,
                new SaveWabTableRecordRequest(values),
                cancellationToken);

        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Message;
        }
        else
        {
            TempData["StatusMessage"] = result.Value.Message;
        }

        return RedirectToAction(nameof(Index), new { tableId });
    }

    [HttpGet("{tableId:guid}/RecordDetail")]
    public async Task<IActionResult> GetRecordDetail(
        Guid tableId,
        [FromQuery] string keyValue,
        CancellationToken cancellationToken = default)
    {
        if (!await HasPermissionForTableIdAsync(tableId, PermissionAction.View, cancellationToken))
            return Forbid();

        var result = await tableService.GetParentRecordDetailAsync(tableId, keyValue, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(result.Value);
    }

    [HttpPost("{tableId:guid}/Child/{sectionId:guid}/SaveRow")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveChildRow(
        Guid tableId,
        Guid sectionId,
        [FromBody] SaveChildRowBody body,
        CancellationToken cancellationToken = default)
    {
        var requiredAction = !string.IsNullOrWhiteSpace(body.ChildKeyValue) ? PermissionAction.Edit : PermissionAction.Add;
        if (!await HasPermissionForTableIdAsync(tableId, requiredAction, cancellationToken))
            return Forbid();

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
    public async Task<IActionResult> DeleteChildRow(
        Guid tableId,
        Guid sectionId,
        [FromQuery] string parentKeyValue,
        [FromQuery] string childKeyValue,
        CancellationToken cancellationToken = default)
    {
        if (!await HasPermissionForTableIdAsync(tableId, PermissionAction.Delete, cancellationToken))
            return Forbid();

        var result = await tableService.DeleteChildRowAsync(tableId, sectionId, parentKeyValue, childKeyValue, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(new { deleted = true });
    }

    [HttpPost("{tableId:guid}/Child/{sectionId:guid}/Upload")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(104_857_600)]
    public async Task<IActionResult> UploadChildAttachments(
        Guid tableId,
        Guid sectionId,
        [FromForm] string parentKeyValue,
        [FromForm] string? childKeyValue,
        [FromForm] List<IFormFile> files,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAnyEditOrAddPermissionForTableIdAsync(tableId, cancellationToken))
            return Forbid();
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
        if (!await HasAnyEditOrAddPermissionForTableIdAsync(tableId, cancellationToken))
            return Forbid();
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
        if (!await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
        {
            var attMeta = await tableService.GetAttachmentMetadataAsync(attachmentId, cancellationToken);
            if (attMeta is not null && !await HasPermissionForTableIdAsync(attMeta.TableId, PermissionAction.View, cancellationToken))
                return Forbid();
        }

        var result = await tableService.DownloadAttachmentAsync(attachmentId, cancellationToken);
        if (result.IsFailure)
            return MapJsonError(result.Error);

        var (meta, stream) = result.Value;
        return File(stream, meta.ContentType, meta.OriginalFileName);
    }

    [HttpDelete("Attachments/{attachmentId:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAttachment(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        if (!await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
        {
            var attMeta = await tableService.GetAttachmentMetadataAsync(attachmentId, cancellationToken);
            if (attMeta is not null && !await HasPermissionForTableIdAsync(attMeta.TableId, PermissionAction.Delete, cancellationToken))
                return Forbid();
        }

        var result = await tableService.DeleteAttachmentAsync(attachmentId, cancellationToken);
        return result.IsFailure ? MapJsonError(result.Error) : Ok(new { deleted = true });
    }

    private async Task<bool> HasPermissionForTableIdAsync(Guid tableId, string action, CancellationToken cancellationToken)
    {
        if (await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
            return true;

        var table = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return false;

        return await WabTablePermissionHelper.HasTablePermissionAsync(
            User, permissionSetupState, table.IsLookup, table.AssetCategory, table.TableName,
            action, allowFormDesignerFallback: true, cancellationToken);
    }

    private async Task<bool> HasAnyEditOrAddPermissionForTableIdAsync(Guid tableId, CancellationToken cancellationToken)
    {
        if (await WabTablePermissionHelper.IsBypassedAsync(User, permissionSetupState, cancellationToken))
            return true;

        var table = await tableService.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return false;

        return await WabTablePermissionHelper.HasTablePermissionAsync(
                   User, permissionSetupState, table.IsLookup, table.AssetCategory, table.TableName,
                   PermissionAction.Add, allowFormDesignerFallback: true, cancellationToken)
               || await WabTablePermissionHelper.HasTablePermissionAsync(
                   User, permissionSetupState, table.IsLookup, table.AssetCategory, table.TableName,
                   PermissionAction.Edit, allowFormDesignerFallback: true, cancellationToken);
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
