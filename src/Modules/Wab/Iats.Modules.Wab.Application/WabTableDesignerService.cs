using System.Text.Json;
using System.Text.RegularExpressions;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public sealed partial class WabTableDesignerService(
    IWabTableDesignerRepository repository,
    IPhysicalSchemaExecutor physicalSchemaExecutor,
    IWabFileStorageService? fileStorage = null) : IWabTableDesignerService
{
    [GeneratedRegex(@"^([a-z0-9_]+)\.([a-z0-9_]+)\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FkTargetRegex();
    private static readonly IReadOnlySet<string> AllowedTableTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Transactional", "Master", "Reference", "Junction", "Log"
    };

    private static readonly IReadOnlySet<string> AllowedStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Draft", "Pending Review", "Approved", "Execution Pending", "Created", "Failed", "Modified", "Deprecated"
    };

    public async Task<IReadOnlyList<WabTableSummaryDto>> GetTablesAsync(
        CancellationToken cancellationToken = default)
    {
        var tables = await repository.GetTablesAsync(cancellationToken);
        return tables
            .Select(t => new WabTableSummaryDto(
                t.Id,
                WabTable.DefaultSchemaName,
                t.Connection?.ConnectionName ?? "Default",
                t.TableName,
                t.DisplayName,
                t.ApplicationModule,
                t.TableType,
                t.Status,
                t.Version,
                t.Columns.Count,
                t.UpdatedAt ?? t.CreatedAt,
                t.IsLookup,
                t.AssetCategory))
            .ToList();
    }

    public async Task<WabTableDetailDto?> GetTableDetailAsync(Guid tableId, CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return null;

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        return MapToDetailDto(table, byId, duplicateExists: false);
    }

    public async Task<IReadOnlyList<WabReferenceTableOptionDto>> GetReferenceTableOptionsAsync(
        Guid? excludeTableId = null,
        CancellationToken cancellationToken = default)
    {
        var tables = await repository.GetTablesAsync(cancellationToken);
        var activeTable = excludeTableId.HasValue
            ? tables.FirstOrDefault(t => t.Id == excludeTableId.Value)
            : null;
        var activeQualifiedName = activeTable is not null
            ? $"{WabTable.DefaultSchemaName}.{activeTable.TableName}"
            : null;

        var merged = new Dictionary<string, WabReferenceTableOptionDto>(StringComparer.OrdinalIgnoreCase);

        foreach (var t in tables.Where(t => !excludeTableId.HasValue || t.Id != excludeTableId.Value))
        {
            var targetCols = t.Columns
                .Where(c => c.IsActive && (c.IsPrimaryKey || c.IsUnique))
                .OrderByDescending(c => c.IsPrimaryKey)
                .ThenBy(c => c.OrdinalPosition)
                .Select(c => new WabReferenceColumnOptionDto(
                    c.ColumnName,
                    c.DataType?.TypeName ?? "BIGINT",
                    c.IsPrimaryKey,
                    c.IsUnique))
                .ToList();

            if (targetCols.Count == 0)
                continue;

            var qualified = $"{WabTable.DefaultSchemaName}.{t.TableName}";
            merged[qualified] = new WabReferenceTableOptionDto(
                t.Id,
                WabTable.DefaultSchemaName,
                t.TableName,
                t.DisplayName,
                qualified,
                targetCols);
        }

        var physicalTables = await physicalSchemaExecutor.GetPhysicalReferenceTablesAsync(
            activeTable?.Connection,
            cancellationToken) ?? [];

        foreach (var pt in physicalTables)
        {
            if (pt.TargetColumns.Count == 0)
                continue;

            if (activeQualifiedName is not null &&
                string.Equals(pt.QualifiedName, activeQualifiedName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            merged.TryAdd(pt.QualifiedName, pt);
        }

        return merged.Values
            .OrderBy(t => t.SchemaName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.TableName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<WabReferenceSampleRowDto>> GetReferenceSampleRowsAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        Guid? contextTableId = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out _) ||
            !WabIdentifierRules.IsValidIdentifier(keyColumnName, "Column name", out _))
        {
            return [];
        }

        WabDatabaseConnection? connection = null;
        if (contextTableId.HasValue && contextTableId.Value != Guid.Empty)
        {
            var table = await repository.GetTableDetailAsync(contextTableId.Value, cancellationToken);
            connection = table?.Connection;
        }

        return await physicalSchemaExecutor.GetReferenceSampleRowsAsync(
            schemaName.Trim(),
            tableName.Trim(),
            keyColumnName.Trim(),
            limit: 200,
            connection,
            cancellationToken) ?? [];
    }

    public async Task<IReadOnlyList<WabReferenceSampleRowDto>> GetFormCascadeLookupRowsAsync(
        Guid tableId,
        string columnName,
        string? parentValue,
        CancellationToken cancellationToken = default)
    {
        if (tableId == Guid.Empty || string.IsNullOrWhiteSpace(columnName))
            return [];

        try
        {
            var table = await repository.GetTableWithColumnsAsync(tableId, cancellationToken);
            if (table is null)
                return [];

            var targetCol = table.Columns.FirstOrDefault(c =>
                c.IsActive &&
                c.IsForeignKey &&
                !string.IsNullOrWhiteSpace(c.FkReference) &&
                string.Equals(c.ColumnName, columnName.Trim(), StringComparison.OrdinalIgnoreCase));

            if (targetCol is null || !TryParseFkTarget(targetCol.FkReference, out var refSchema, out var refTable, out var refKeyCol))
                return [];

            var hasCascade = !string.IsNullOrWhiteSpace(targetCol.ParentColumnName) &&
                             !string.IsNullOrWhiteSpace(targetCol.CascadeFilterColumn);

            if (hasCascade && string.IsNullOrWhiteSpace(parentValue))
                return [];

            return await physicalSchemaExecutor.GetFilteredReferenceRowsAsync(
                refSchema,
                refTable,
                refKeyCol,
                hasCascade ? targetCol.CascadeFilterColumn : null,
                hasCascade ? parentValue!.Trim() : null,
                limit: 200,
                table.Connection,
                cancellationToken) ?? [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<WabCascadeColumnCandidateDto>> GetCascadeFilterCandidatesAsync(
        string targetSchemaName,
        string targetTableName,
        string? parentFkReference = null,
        Guid? contextTableId = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(targetSchemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(targetTableName, "Table name", out _))
        {
            return [];
        }

        WabDatabaseConnection? connection = null;
        if (contextTableId.HasValue && contextTableId.Value != Guid.Empty)
        {
            var table = await repository.GetTableDetailAsync(contextTableId.Value, cancellationToken);
            connection = table?.Connection;
        }

        var safeSchema = targetSchemaName.Trim();
        var safeTable = targetTableName.Trim();

        IReadOnlyList<string>? cols = await physicalSchemaExecutor.GetExistingTableColumnsAsync(connection, safeSchema, safeTable, cancellationToken);

        var allWabTables = await repository.GetTablesAsync(cancellationToken);
        var wabTargetTable = allWabTables.FirstOrDefault(t =>
            string.Equals(WabTable.DefaultSchemaName, safeSchema, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(t.TableName, safeTable, StringComparison.OrdinalIgnoreCase));

        if (cols is null || cols.Count == 0)
        {
            if (wabTargetTable is null)
                return [];

            cols = wabTargetTable.Columns
                .Where(c => c.IsActive)
                .OrderBy(c => c.OrdinalPosition)
                .Select(c => c.ColumnName)
                .ToList();
        }

        var suggestedCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (TryParseFkTarget(parentFkReference, out var parentRefSchema, out var parentRefTable, out _))
        {
            var physicalLinks = await physicalSchemaExecutor.GetPhysicalForeignKeyLinksAsync(
                safeSchema,
                safeTable,
                connection,
                cancellationToken) ?? [];

            foreach (var link in physicalLinks)
            {
                if (string.Equals(link.ReferencedSchema, parentRefSchema, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(link.ReferencedTable, parentRefTable, StringComparison.OrdinalIgnoreCase))
                {
                    suggestedCols.Add(link.ColumnName);
                }
            }

            if (wabTargetTable is not null)
            {
                foreach (var c in wabTargetTable.Columns.Where(c => c.IsActive && c.IsForeignKey))
                {
                    if (TryParseFkTarget(c.FkReference, out var s, out var t, out _) &&
                        string.Equals(s, parentRefSchema, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(t, parentRefTable, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestedCols.Add(c.ColumnName);
                    }
                }
            }

            if (suggestedCols.Count == 0)
            {
                var heuristicName = $"{parentRefTable}_id";
                var strippedHeuristic = parentRefTable.StartsWith("asset_", StringComparison.OrdinalIgnoreCase)
                    ? $"{parentRefTable["asset_".Length..]}_id"
                    : heuristicName;

                foreach (var colName in cols)
                {
                    if (string.Equals(colName, heuristicName, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(colName, strippedHeuristic, StringComparison.OrdinalIgnoreCase))
                    {
                        suggestedCols.Add(colName);
                    }
                }
            }
        }

        return cols
            .Select(c => new WabCascadeColumnCandidateDto(c, suggestedCols.Contains(c)))
            .OrderByDescending(c => c.IsSuggested)
            .ThenBy(c => c.ColumnName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<Result<WabTableDetailDto>> CreateDraftTableAsync(
        CreateWabTableRequest request,
        string? createdBy = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidIdentifier(request.TableName, "Table name", out var nameError))
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.table.invalid_name", nameError!));

        if (string.IsNullOrWhiteSpace(request.DisplayName))
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.table.display_name_required", "Display name is required."));

        if (!TryResolveAssetCategory(request.IsLookup, request.AssetCategory, out var resolvedAssetCategory, out var assetCatErr))
            return Result.Failure<WabTableDetailDto>(assetCatErr!);

        var defaultConn = await repository.GetDefaultConnectionAsync(cancellationToken);
        var applicationModule = string.IsNullOrWhiteSpace(request.ApplicationModule)
            ? "General"
            : request.ApplicationModule.Trim();

        var normalizedTable = request.TableName.Trim();
        if (await repository.TableExistsAsync(normalizedTable, null, cancellationToken))
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Conflict("wab.table.duplicate", $"Table '{WabTable.DefaultSchemaName}.{normalizedTable}' already exists."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var bigintType = dataTypes.FirstOrDefault(dt => string.Equals(dt.TypeName, "BIGINT", StringComparison.OrdinalIgnoreCase))
                         ?? dataTypes.First();

        var tableType = !string.IsNullOrWhiteSpace(request.TableType) && AllowedTableTypes.Contains(request.TableType)
            ? request.TableType.Trim()
            : "Transactional";
        var table = new WabTable(
            normalizedTable,
            request.DisplayName.Trim(),
            applicationModule,
            tableType,
            request.Description,
            request.AuditEnabled,
            status: "Draft",
            version: "v1.0",
            isActive: true,
            createdBy: createdBy,
            isLookup: request.IsLookup,
            assetCategory: resolvedAssetCategory,
            connectionId: defaultConn?.Id);

        var defaultPk = new WabColumn(
            table.Id,
            bigintType.Id,
            ordinalPosition: 1,
            columnName: "id",
            displayName: "ID",
            description: "Auto-generated primary identifier",
            isPrimaryKey: true,
            isForeignKey: false,
            fkReference: null,
            isNullable: false,
            isUnique: true,
            defaultValue: null,
            identityMode: WabIdentityModes.Always,
            inGrid: true,
            inForm: false,
            isActive: true,
            createdBy: createdBy);

        table.Columns.Add(defaultPk);

        await repository.AddTableAsync(table, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var loaded = await repository.GetTableDetailAsync(table.Id, cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        return Result.Success(MapToDetailDto(loaded!, byId, duplicateExists: false));
    }

    public async Task<Result<WabTableDetailDto>> SaveDraftAsync(
        Guid tableId,
        SaveWabTableDraftRequest request,
        string? updatedBy = null,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableForUpdateAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<WabTableDetailDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!WabIdentifierRules.IsValidIdentifier(request.TableName, "Table name", out var tblErr))
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.table.invalid_name", tblErr!));

        if (string.IsNullOrWhiteSpace(request.DisplayName))
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.table.display_name_required", "Display name is required."));

        if (!TryResolveAssetCategory(request.IsLookup, request.AssetCategory, out var resolvedAssetCategory, out var assetCatErr))
            return Result.Failure<WabTableDetailDto>(assetCatErr!);

        var applicationModule = string.IsNullOrWhiteSpace(request.ApplicationModule)
            ? (string.IsNullOrWhiteSpace(table.ApplicationModule) ? "General" : table.ApplicationModule)
            : request.ApplicationModule.Trim();

        var normalizedTableName = request.TableName.Trim();
        var duplicateTable = await repository.TableExistsAsync(normalizedTableName, table.Id, cancellationToken);
        if (duplicateTable)
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Conflict("wab.table.duplicate", $"Table '{WabTable.DefaultSchemaName}.{normalizedTableName}' already exists."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var typesByName = dataTypes.ToDictionary(dt => dt.TypeName, StringComparer.OrdinalIgnoreCase);

        var validationInput = request.Columns.Select(c =>
        {
            typesByName.TryGetValue(c.DataTypeName?.Trim() ?? string.Empty, out var meta);
            var identityMode = string.IsNullOrWhiteSpace(c.IdentityMode) ? WabIdentityModes.None : c.IdentityMode.Trim().ToUpperInvariant();
            var isFk = c.IsForeignKey || !string.IsNullOrWhiteSpace(c.FkReference);
            return (
                c.ColumnName?.Trim() ?? string.Empty,
                meta?.TypeName ?? (c.DataTypeName ?? string.Empty),
                meta,
                c.Length,
                c.Precision,
                c.Scale,
                c.IsPrimaryKey,
                isFk,
                c.FkReference,
                c.IsPrimaryKey ? false : c.IsNullable,
                c.IsUnique,
                c.DefaultValue,
                identityMode,
                c.IsActive);
        }).ToList();

        var connectionName = table.Connection?.ConnectionName ?? "Default";
        var validation = WabPostgreSqlDdlGenerator.ValidateAndGenerateDdl(
            WabTable.DefaultSchemaName,
            connectionName,
            normalizedTableName,
            applicationModule,
            request.Description,
            request.Status,
            table.Version,
            validationInput,
            duplicateTableExists: false);

        if (!validation.IsValid)
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Validation("wab.table.validation_failed", string.Join(" ", validation.Errors)));
        }

        var cascadeValidationError = ValidateCascadeConfiguration(request.Columns);
        if (cascadeValidationError is not null)
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Validation("wab.table.invalid_cascade", cascadeValidationError));
        }

        if (string.Equals(table.Status, "Draft", StringComparison.OrdinalIgnoreCase))
        {
            table.Rename(normalizedTableName, updatedBy);
        }

        var nextTableType = !string.IsNullOrWhiteSpace(request.TableType) && AllowedTableTypes.Contains(request.TableType)
            ? request.TableType.Trim()
            : table.TableType;
        var nextStatus = AllowedStatuses.Contains(request.Status) ? request.Status.Trim() : table.Status;

        table.UpdateMetadata(
            request.DisplayName.Trim(),
            applicationModule,
            nextTableType,
            request.Description,
            request.AuditEnabled,
            nextStatus,
            table.Version,
            isActive: true,
            updatedBy: updatedBy,
            isLookup: request.IsLookup,
            assetCategory: resolvedAssetCategory);

        var newColumns = new List<WabColumn>(request.Columns.Count);
        for (var i = 0; i < request.Columns.Count; i++)
        {
            var c = request.Columns[i];
            var meta = typesByName[c.DataTypeName.Trim()];
            var isFk = c.IsForeignKey || !string.IsNullOrWhiteSpace(c.FkReference);
            var identityMode = string.IsNullOrWhiteSpace(c.IdentityMode) ? WabIdentityModes.None : c.IdentityMode.Trim().ToUpperInvariant();
            var parentCol = isFk && !string.IsNullOrWhiteSpace(c.ParentColumnName) ? c.ParentColumnName.Trim() : null;
            var filterCol = isFk && !string.IsNullOrWhiteSpace(c.CascadeFilterColumn) ? c.CascadeFilterColumn.Trim() : null;
            if (parentCol is null || filterCol is null)
            {
                parentCol = null;
                filterCol = null;
            }

            var isJsonType = string.Equals(meta.TypeName, "JSON", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(meta.TypeName, "JSONB", StringComparison.OrdinalIgnoreCase);
            var isJsonAttachment = isJsonType && c.IsJsonAttachment;
            var jsonAttachmentTypes = isJsonAttachment ? c.JsonAttachmentTypes?.Trim() : null;
            if (isJsonAttachment && !string.IsNullOrWhiteSpace(jsonAttachmentTypes) && jsonAttachmentTypes.StartsWith('{'))
            {
                try
                {
                    using var doc = JsonDocument.Parse(jsonAttachmentTypes);
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        return Result.Failure<WabTableDetailDto>(Error.Validation(
                            "wab.column.invalid_json_schema",
                            $"Column '{c.ColumnName}': JSON attachment schema must be a JSON object."));
                    }
                }
                catch (JsonException jex)
                {
                    return Result.Failure<WabTableDetailDto>(Error.Validation(
                        "wab.column.invalid_json_schema",
                        $"Column '{c.ColumnName}': invalid JSON attachment schema ({jex.Message})."));
                }
            }

            newColumns.Add(new WabColumn(
                table.Id,
                meta.Id,
                ordinalPosition: i + 1,
                columnName: c.ColumnName.Trim(),
                displayName: string.IsNullOrWhiteSpace(c.DisplayName) ? c.ColumnName.Trim() : c.DisplayName.Trim(),
                description: c.Description,
                length: meta.SupportsLength ? c.Length : null,
                precision: meta.SupportsPrecision ? c.Precision : null,
                scale: meta.SupportsScale ? c.Scale : null,
                isPrimaryKey: c.IsPrimaryKey,
                isForeignKey: isFk,
                fkReference: isFk ? c.FkReference?.Trim() : null,
                isNullable: !c.IsPrimaryKey && c.IsNullable,
                isUnique: c.IsUnique,
                defaultValue: identityMode == WabIdentityModes.None ? c.DefaultValue : null,
                identityMode: meta.SupportsIdentity ? identityMode : WabIdentityModes.None,
                inGrid: c.InGrid,
                inForm: c.InForm,
                isActive: c.IsActive,
                isFilterable: c.IsFilterable,
                isSortable: c.IsSortable,
                isEncrypted: c.IsEncrypted,
                createdBy: updatedBy,
                parentColumnName: parentCol,
                cascadeFilterColumn: filterCol,
                isJsonAttachment: isJsonAttachment,
                jsonAttachmentTypes: jsonAttachmentTypes,
                isRequired: c.IsRequired && !string.Equals(identityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase)));
        }

        await repository.ReplaceColumnsAsync(table, newColumns, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var reloaded = await repository.GetTableDetailAsync(table.Id, cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        return Result.Success(MapToDetailDto(reloaded!, byId, duplicateExists: false));
    }

    public async Task<Result<WabValidationResultDto>> ValidateTableAsync(Guid tableId, CancellationToken cancellationToken = default)
    {
        var detail = await GetTableDetailAsync(tableId, cancellationToken);
        if (detail is null)
            return Result.Failure<WabValidationResultDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        return Result.Success(detail.Validation);
    }

    public async Task<Result<ExecuteWabTableDdlResultDto>> ExecuteCreateTableDdlAsync(
        Guid tableId,
        string? manualSql = null,
        string? executedBy = null,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableForUpdateAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<ExecuteWabTableDdlResultDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var detail = MapToDetailDto(table, byId, duplicateExists: false);

        if (!detail.Validation.IsValid)
        {
            return Result.Failure<ExecuteWabTableDdlResultDto>(
                Error.Validation("wab.table.validation_failed", string.Join(" ", detail.Validation.Errors)));
        }

        string sqlToExecute;
        string successMessage;
        var connLabel = table.Connection?.ConnectionName ?? "Default";

        if (string.IsNullOrWhiteSpace(manualSql))
        {
            var existingCols = await physicalSchemaExecutor.GetExistingTableColumnsAsync(
                table.Connection,
                WabTable.DefaultSchemaName,
                table.TableName,
                cancellationToken);

            if (existingCols is not null)
            {
                var (alterSql, addedCount) = WabPostgreSqlDdlGenerator.BuildAlterAddMissingColumnsDdl(
                    WabTable.DefaultSchemaName,
                    table.TableName,
                    table.Description,
                    detail.Columns,
                    existingCols);

                if (addedCount == 0)
                {
                    table.MarkCreated(executedBy);
                    await repository.SaveChangesAsync(cancellationToken);

                    return Result.Success(new ExecuteWabTableDdlResultDto(
                        table.Id,
                        WabTable.DefaultSchemaName,
                        table.TableName,
                        table.Status,
                        string.Empty,
                        $"Table '{WabTable.DefaultSchemaName}.{table.TableName}' already exists on '{connLabel}' and all active columns are already in sync."));
                }

                sqlToExecute = alterSql;
                successMessage =
                    $"Updated existing table '{WabTable.DefaultSchemaName}.{table.TableName}' on '{connLabel}' (added {addedCount} new column(s)).";
            }
            else
            {
                sqlToExecute = detail.Validation.GeneratedDdl;
                successMessage =
                    $"Executed DDL on '{connLabel}' and created '{WabTable.DefaultSchemaName}.{table.TableName}'.";
            }
        }
        else
        {
            sqlToExecute = manualSql.Trim();
            successMessage =
                $"Executed DDL on '{connLabel}' and created '{WabTable.DefaultSchemaName}.{table.TableName}'.";
        }

        var execResult = await physicalSchemaExecutor.ExecuteDdlAsync(
            table.Connection,
            sqlToExecute,
            ensureSchemaName: WabTable.DefaultSchemaName,
            cancellationToken);

        if (execResult.IsFailure)
            return Result.Failure<ExecuteWabTableDdlResultDto>(execResult.Error);

        table.MarkCreated(executedBy);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(new ExecuteWabTableDdlResultDto(
            table.Id,
            WabTable.DefaultSchemaName,
            table.TableName,
            table.Status,
            sqlToExecute,
            successMessage));
    }

    public async Task<Result<WabTableRecordsDto>> GetTableRecordsAsync(
        Guid tableId,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<WabTableRecordsDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!string.Equals(table.Status, "Created", StringComparison.OrdinalIgnoreCase))
            return Result.Success(new WabTableRecordsDto([], []));

        var orderedCols = table.Columns
            .Where(c => c.IsActive)
            .OrderBy(c => c.OrdinalPosition)
            .ThenBy(c => c.ColumnName)
            .ToList();

        var displayCols = orderedCols.Where(c => c.InGrid).Select(c => c.ColumnName).ToList();
        if (displayCols.Count == 0)
            displayCols = orderedCols.Select(c => c.ColumnName).ToList();

        var pkCol = orderedCols
            .Where(c => c.IsPrimaryKey)
            .OrderByDescending(c => !string.Equals(c.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault()?.ColumnName;
        return await physicalSchemaExecutor.GetTableRecordsAsync(
            table.Connection,
            WabTable.DefaultSchemaName,
            table.TableName,
            displayCols,
            pkCol,
            limit: 50,
            cancellationToken);
    }

    public async Task<Result<WabTableRecordsDto>> GetLookupRecordsAsync(
        Guid tableId,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<WabTableRecordsDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!string.Equals(table.Status, "Created", StringComparison.OrdinalIgnoreCase))
            return Result.Success(new WabTableRecordsDto([], []));

        var orderedCols = table.Columns
            .Where(c => c.IsActive)
            .OrderBy(c => c.OrdinalPosition)
            .ThenBy(c => c.ColumnName)
            .ToList();

        var allActiveCols = orderedCols.Select(c => c.ColumnName).ToList();
        var pkCol = orderedCols
            .Where(c => c.IsPrimaryKey)
            .OrderByDescending(c => !string.Equals(c.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault()?.ColumnName;

        return await physicalSchemaExecutor.GetTableRecordsAsync(
            table.Connection,
            WabTable.DefaultSchemaName,
            table.TableName,
            allActiveCols,
            pkCol,
            limit: 200,
            cancellationToken);
    }

    public async Task<Result<SaveWabTableRecordResultDto>> UpdateTableRecordAsync(
        Guid tableId,
        UpdateWabTableRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<SaveWabTableRecordResultDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!string.Equals(table.Status, "Created", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.table.not_created", $"Table '{WabTable.DefaultSchemaName}.{table.TableName}' must be generated in PostgreSQL before updating data."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var detail = MapToDetailDto(table, byId, duplicateExists: false);

        var activeCols = detail.Columns.Where(c => c.IsActive).ToList();
        var pkCol = ResolveRowPrimaryKeyColumn(activeCols);
        if (pkCol is null)
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.record.single_pk_required", "Updating records requires a table with a single primary key column."));
        }

        if (string.IsNullOrWhiteSpace(request.KeyValue))
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.record.key_required", "Primary key value is required to update a record."));
        }
        var formCols = activeCols
            .Where(c => c.InForm && !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (formCols.Count == 0)
        {
            formCols = activeCols
                .Where(c => !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var editableCols = formCols
            .Where(c => !(c.IsPrimaryKey && !string.Equals(c.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (editableCols.Count == 0)
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.record.no_editable_columns", "No editable columns are available to update."));
        }

        var valuesToUpdate = new List<(WabColumnDto Column, string? RawValue)>();
        var submitted = request.Values ?? new Dictionary<string, string?>();

        foreach (var col in editableCols)
        {
            if (col.IsPrimaryKey && !submitted.ContainsKey(col.ColumnName))
                continue;

            submitted.TryGetValue(col.ColumnName, out var rawVal);
            var hasValue = !string.IsNullOrWhiteSpace(rawVal);

            if (!hasValue && IsColumnEffectivelyRequired(col))
            {
                return Result.Failure<SaveWabTableRecordResultDto>(
                    Error.Validation("wab.record.required_field", $"Field '{col.DisplayName}' is required."));
            }

            valuesToUpdate.Add((col, rawVal));
        }

        var cascadeError = await ValidateSubmittedCascadeValuesAsync(table, editableCols, submitted, cancellationToken);
        if (cascadeError is not null)
            return Result.Failure<SaveWabTableRecordResultDto>(cascadeError);

        var returnCols = activeCols.Select(c => c.ColumnName).ToList();
        var updateResult = await physicalSchemaExecutor.UpdateTableRecordAsync(
            table.Connection,
            WabTable.DefaultSchemaName,
            table.TableName,
            pkCol,
            request.KeyValue.Trim(),
            valuesToUpdate,
            returnCols,
            cancellationToken);

        if (updateResult.IsFailure)
            return Result.Failure<SaveWabTableRecordResultDto>(updateResult.Error);

        await ReassignPendingJsonAttachmentsAsync(activeCols, submitted, updateResult.Value, cancellationToken);

        return Result.Success(new SaveWabTableRecordResultDto(
            $"Updated record in '{WabTable.DefaultSchemaName}.{table.TableName}'.",
            updateResult.Value));
    }

    public async Task<Result<SaveWabTableRecordResultDto>> SaveTableRecordAsync(
        Guid tableId,
        SaveWabTableRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<SaveWabTableRecordResultDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!string.Equals(table.Status, "Created", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.table.not_created", $"Table '{WabTable.DefaultSchemaName}.{table.TableName}' must be generated in PostgreSQL before inserting data."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var detail = MapToDetailDto(table, byId, duplicateExists: false);

        var activeCols = detail.Columns.Where(c => c.IsActive).ToList();
        var formCols = activeCols.Where(c => c.InForm && !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase)).ToList();
        if (formCols.Count == 0)
            formCols = activeCols.Where(c => !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase)).ToList();

        var valuesToInsert = new List<(WabColumnDto Column, string? RawValue)>();
        var submitted = request.Values ?? new Dictionary<string, string?>();

        foreach (var col in formCols)
        {
            submitted.TryGetValue(col.ColumnName, out var rawVal);
            var hasValue = !string.IsNullOrWhiteSpace(rawVal);

            if (!hasValue && IsColumnEffectivelyRequired(col))
            {
                return Result.Failure<SaveWabTableRecordResultDto>(
                    Error.Validation("wab.record.required_field", $"Field '{col.DisplayName}' is required."));
            }

            if (!hasValue && !col.IsRequired && (!string.IsNullOrWhiteSpace(col.DefaultValue) || !string.Equals(col.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase)))
                continue;

            valuesToInsert.Add((col, rawVal));
        }

        var cascadeError = await ValidateSubmittedCascadeValuesAsync(table, formCols, submitted, cancellationToken);
        if (cascadeError is not null)
            return Result.Failure<SaveWabTableRecordResultDto>(cascadeError);

        var returnCols = activeCols.Select(c => c.ColumnName).ToList();
        var insertResult = await physicalSchemaExecutor.InsertTableRecordAsync(
            table.Connection,
            WabTable.DefaultSchemaName,
            table.TableName,
            valuesToInsert,
            returnCols,
            cancellationToken);

        if (insertResult.IsFailure)
            return Result.Failure<SaveWabTableRecordResultDto>(insertResult.Error);

        await ReassignPendingJsonAttachmentsAsync(activeCols, submitted, insertResult.Value, cancellationToken);

        return Result.Success(new SaveWabTableRecordResultDto(
            $"Saved record into '{WabTable.DefaultSchemaName}.{table.TableName}'.",
            insertResult.Value));
    }

    private static WabTableDetailDto MapToDetailDto(
        WabTable table,
        IReadOnlyDictionary<Guid, WabDataType> dataTypesById,
        bool duplicateExists)
    {
        var orderedCols = table.Columns
            .OrderBy(c => c.OrdinalPosition)
            .ThenBy(c => c.ColumnName)
            .ToList();

        var colDtos = orderedCols.Select(c =>
        {
            dataTypesById.TryGetValue(c.DataTypeId, out var dt);
            return new WabColumnDto(
                c.Id,
                c.DataTypeId,
                dt?.TypeName ?? "VARCHAR",
                c.OrdinalPosition,
                c.ColumnName,
                c.DisplayName,
                c.Description,
                c.Length,
                c.Precision,
                c.Scale,
                c.IsPrimaryKey,
                c.IsForeignKey,
                c.FkReference,
                c.IsNullable,
                c.IsUnique,
                c.DefaultValue,
                c.IdentityMode,
                c.InGrid,
                c.InForm,
                c.IsActive,
                c.IsFilterable,
                c.IsSortable,
                c.IsEncrypted,
                c.ParentColumnName,
                c.CascadeFilterColumn,
                c.IsJsonAttachment,
                c.JsonAttachmentTypes,
                c.IsRequired);
        }).ToList();

        var validationInput = orderedCols.Select(c =>
        {
            dataTypesById.TryGetValue(c.DataTypeId, out var dt);
            return (
                c.ColumnName,
                dt?.TypeName ?? string.Empty,
                dt,
                c.Length,
                c.Precision,
                c.Scale,
                c.IsPrimaryKey,
                c.IsForeignKey,
                c.FkReference,
                c.IsNullable,
                c.IsUnique,
                c.DefaultValue,
                c.IdentityMode,
                c.IsActive);
        }).ToList();

        var validation = WabPostgreSqlDdlGenerator.ValidateAndGenerateDdl(
            WabTable.DefaultSchemaName,
            table.Connection?.ConnectionName ?? "Default",
            table.TableName,
            table.ApplicationModule,
            table.Description,
            table.Status,
            table.Version,
            validationInput,
            duplicateExists);

        var childSections = table.ChildSections
            .OrderBy(cs => cs.SortOrder)
            .ThenBy(cs => cs.SectionTitle)
            .Select(cs => MapChildSectionDto(cs, dataTypesById))
            .ToList();

        return new WabTableDetailDto(
            table.Id,
            WabTable.DefaultSchemaName,
            table.ConnectionId,
            table.Connection?.ConnectionName ?? "Default",
            table.TableName,
            table.DisplayName,
            table.ApplicationModule,
            table.TableType,
            table.Description,
            table.AuditEnabled,
            table.Status,
            table.Version,
            table.IsActive,
            table.UpdatedAt ?? table.CreatedAt,
            colDtos,
            validation,
            table.IsLookup,
            childSections,
            table.AssetCategory);
    }

    private static bool TryResolveAssetCategory(
        bool isLookup,
        string? rawAssetCategory,
        out string? resolved,
        out Error? error)
    {
        if (isLookup || string.IsNullOrWhiteSpace(rawAssetCategory))
        {
            resolved = null;
            error = null;
            return true;
        }

        var normalized = WabAssetCategories.Normalize(rawAssetCategory);
        if (normalized is null || !WabAssetCategories.All.Contains(normalized))
        {
            resolved = null;
            error = Error.Validation(
                "wab.table.invalid_asset_category",
                "Asset category must be 'IT Assets' or 'Non-IT Assets'.");
            return false;
        }

        resolved = normalized;
        error = null;
        return true;
    }

    private static WabChildSectionDto MapChildSectionDto(
        WabChildSection cs,
        IReadOnlyDictionary<Guid, WabDataType> dataTypesById)
    {
        var childTable = cs.ChildTable;
        var childCols = childTable?.Columns
            .Where(c => c.IsActive)
            .OrderBy(c => c.OrdinalPosition)
            .ThenBy(c => c.ColumnName)
            .Select(c =>
            {
                dataTypesById.TryGetValue(c.DataTypeId, out var dt);
                return new WabColumnDto(
                    c.Id,
                    c.DataTypeId,
                    dt?.TypeName ?? c.DataType?.TypeName ?? "VARCHAR",
                    c.OrdinalPosition,
                    c.ColumnName,
                    c.DisplayName,
                    c.Description,
                    c.Length,
                    c.Precision,
                    c.Scale,
                    c.IsPrimaryKey,
                    c.IsForeignKey,
                    c.FkReference,
                    c.IsNullable,
                    c.IsUnique,
                    c.DefaultValue,
                    c.IdentityMode,
                    c.InGrid,
                    c.InForm,
                    c.IsActive,
                    c.IsFilterable,
                    c.IsSortable,
                    c.IsEncrypted,
                    c.ParentColumnName,
                    c.CascadeFilterColumn,
                    c.IsJsonAttachment,
                    c.JsonAttachmentTypes);
            })
            .ToList() ?? [];

        var childPk = childCols.FirstOrDefault(c => c.IsPrimaryKey)?.ColumnName;
        var childFormFields = childCols
            .Where(c => !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(c.ColumnName, cs.ChildFkColumnName, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(cs.FilterColumnName) ||
                         !string.Equals(c.ColumnName, cs.FilterColumnName, StringComparison.OrdinalIgnoreCase)) &&
                        c.InForm)
            .ToList();

        if (childFormFields.Count == 0)
        {
            childFormFields = childCols
                .Where(c => !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(c.ColumnName, cs.ChildFkColumnName, StringComparison.OrdinalIgnoreCase) &&
                            (string.IsNullOrWhiteSpace(cs.FilterColumnName) ||
                             !string.Equals(c.ColumnName, cs.FilterColumnName, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        return new WabChildSectionDto(
            cs.Id,
            cs.ParentTableId,
            cs.ChildTableId,
            WabTable.DefaultSchemaName,
            childTable?.TableName ?? string.Empty,
            childTable?.DisplayName ?? string.Empty,
            childTable?.Status ?? "Draft",
            cs.ChildFkColumnName,
            cs.SectionTitle,
            cs.SupportsUpload,
            cs.AllowMultipleFiles,
            cs.AllowedExtensions,
            cs.MaxFileSizeMb,
            cs.AllowAdd,
            cs.AllowEdit,
            cs.AllowDelete,
            cs.SortOrder,
            cs.IsActive,
            childPk,
            childFormFields,
            cs.FilterColumnName,
            cs.FilterValue);
    }

    private static bool TryParseFkTarget(
        string? fkReference,
        out string schemaName,
        out string tableName,
        out string keyColumnName)
    {
        schemaName = string.Empty;
        tableName = string.Empty;
        keyColumnName = string.Empty;

        if (string.IsNullOrWhiteSpace(fkReference))
            return false;

        var match = FkTargetRegex().Match(fkReference.Trim());
        if (!match.Success)
            return false;

        schemaName = match.Groups[1].Value;
        tableName = match.Groups[2].Value;
        keyColumnName = match.Groups[3].Value;
        return true;
    }

    private static string? ValidateCascadeConfiguration(IReadOnlyList<SaveWabColumnRequest> columns)
    {
        var activeFkCols = columns
            .Where(c => c.IsActive && (c.IsForeignKey || !string.IsNullOrWhiteSpace(c.FkReference)))
            .ToDictionary(c => c.ColumnName.Trim(), StringComparer.OrdinalIgnoreCase);

        foreach (var col in columns)
        {
            var isFk = col.IsForeignKey || !string.IsNullOrWhiteSpace(col.FkReference);
            var hasParent = !string.IsNullOrWhiteSpace(col.ParentColumnName);
            var hasFilter = !string.IsNullOrWhiteSpace(col.CascadeFilterColumn);

            if (!isFk)
                continue;

            if (hasParent != hasFilter)
                return $"Column '{col.ColumnName}': both Cascade Parent Field and Target Filter Column must be specified together.";

            if (!hasParent)
                continue;

            var parentName = col.ParentColumnName!.Trim();
            var filterName = col.CascadeFilterColumn!.Trim();

            if (string.Equals(parentName, col.ColumnName.Trim(), StringComparison.OrdinalIgnoreCase))
                return $"Column '{col.ColumnName}' cannot cascade from itself.";

            if (!activeFkCols.ContainsKey(parentName))
                return $"Column '{col.ColumnName}' specifies cascade parent '{parentName}', which is not an active foreign key column on this table.";

            if (!WabIdentifierRules.IsValidIdentifier(filterName, "Cascade filter column", out var idErr))
                return $"Column '{col.ColumnName}': {idErr}";
        }

        // Cycle detection across active FK cascade edges.
        foreach (var col in activeFkCols.Values)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { col.ColumnName.Trim() };
            var current = col.ParentColumnName?.Trim();
            while (!string.IsNullOrWhiteSpace(current))
            {
                if (!visited.Add(current))
                    return $"Circular cascade dependency detected involving column '{current}'.";

                if (!activeFkCols.TryGetValue(current, out var parentCol))
                    break;

                current = parentCol.ParentColumnName?.Trim();
            }
        }

        return null;
    }

    private async Task<Error?> ValidateSubmittedCascadeValuesAsync(
        WabTable table,
        IReadOnlyList<WabColumnDto> columns,
        IReadOnlyDictionary<string, string?> submitted,
        CancellationToken cancellationToken)
    {
        var byName = columns.ToDictionary(c => c.ColumnName, StringComparer.OrdinalIgnoreCase);

        foreach (var col in columns)
        {
            if (!col.IsForeignKey ||
                string.IsNullOrWhiteSpace(col.ParentColumnName) ||
                string.IsNullOrWhiteSpace(col.CascadeFilterColumn))
            {
                continue;
            }

            submitted.TryGetValue(col.ColumnName, out var childVal);
            if (string.IsNullOrWhiteSpace(childVal))
                continue;

            submitted.TryGetValue(col.ParentColumnName, out var parentVal);
            var parentDisplay = byName.TryGetValue(col.ParentColumnName, out var pCol)
                ? pCol.DisplayName
                : col.ParentColumnName;

            if (string.IsNullOrWhiteSpace(parentVal))
            {
                return Error.Validation(
                    "wab.record.cascade_parent_required",
                    $"Please select '{parentDisplay}' before selecting '{col.DisplayName}'.");
            }

            if (!TryParseFkTarget(col.FkReference, out var refSchema, out var refTable, out var refKeyCol))
                continue;

            var matched = await physicalSchemaExecutor.HasMatchingReferenceRowAsync(
                refSchema,
                refTable,
                refKeyCol,
                childVal.Trim(),
                col.CascadeFilterColumn,
                parentVal.Trim(),
                table.Connection,
                cancellationToken);

            if (matched == false)
            {
                return Error.Validation(
                    "wab.record.cascade_mismatch",
                    $"Selected '{col.DisplayName}' does not belong to the selected '{parentDisplay}'.");
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<WabChildSectionCandidateDto>> GetChildSectionCandidatesAsync(
        Guid parentTableId,
        CancellationToken cancellationToken = default)
    {
        var parentTable = await repository.GetTableDetailAsync(parentTableId, cancellationToken);
        if (parentTable is null)
            return [];

        var allTables = await repository.GetTablesAsync(cancellationToken);
        var candidates = new List<WabChildSectionCandidateDto>();

        foreach (var candidate in allTables.Where(t => t.Id != parentTableId && t.IsActive))
        {
            foreach (var col in candidate.Columns.Where(c => c.IsActive && c.IsForeignKey && !string.IsNullOrWhiteSpace(c.FkReference)))
            {
                if (!TryParseFkTarget(col.FkReference, out var targetSchema, out var targetTable, out var targetKeyCol))
                    continue;

                if (string.Equals(targetSchema, WabTable.DefaultSchemaName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(targetTable, parentTable.TableName, StringComparison.OrdinalIgnoreCase))
                {
                    var filterCols = candidate.Columns
                        .Where(c => c.IsActive &&
                                    !c.IsPrimaryKey &&
                                    !string.Equals(c.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase) &&
                                    !string.Equals(c.ColumnName, col.ColumnName, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(c => c.OrdinalPosition)
                        .Select(c => new WabChildFilterColumnDto(
                            c.ColumnName,
                            c.DisplayName,
                            c.DataType?.TypeName ?? "VARCHAR",
                            c.IsForeignKey,
                            c.FkReference))
                        .ToList();

                    candidates.Add(new WabChildSectionCandidateDto(
                        candidate.Id,
                        WabTable.DefaultSchemaName,
                        candidate.TableName,
                        candidate.DisplayName,
                        candidate.Status,
                        col.ColumnName,
                        targetKeyCol,
                        filterCols));
                }
            }
        }

        return candidates
            .OrderBy(c => c.SchemaName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.TableName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.FkColumnName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<Result<WabChildSectionDto>> SaveChildSectionAsync(
        Guid parentTableId,
        SaveWabChildSectionRequest request,
        string? updatedBy = null,
        CancellationToken cancellationToken = default)
    {
        if (parentTableId == Guid.Empty || request.ChildTableId == Guid.Empty)
            return Result.Failure<WabChildSectionDto>(Error.Validation("wab.child_section.invalid_table", "Parent and child tables are required."));

        if (parentTableId == request.ChildTableId)
            return Result.Failure<WabChildSectionDto>(Error.Validation("wab.child_section.self_reference", "A table cannot reference itself as a 1-to-many child section."));

        if (string.IsNullOrWhiteSpace(request.SectionTitle))
            return Result.Failure<WabChildSectionDto>(Error.Validation("wab.child_section.title_required", "Section title is required."));

        if (string.IsNullOrWhiteSpace(request.ChildFkColumnName))
            return Result.Failure<WabChildSectionDto>(Error.Validation("wab.child_section.fk_required", "Child foreign key column is required."));

        var parentTable = await repository.GetTableDetailAsync(parentTableId, cancellationToken);
        if (parentTable is null)
            return Result.Failure<WabChildSectionDto>(Error.NotFound("wab.table.not_found", "Parent table definition was not found."));

        var childTable = await repository.GetTableDetailAsync(request.ChildTableId, cancellationToken);
        if (childTable is null)
            return Result.Failure<WabChildSectionDto>(Error.NotFound("wab.child_section.child_not_found", "Selected child table definition was not found."));

        var fkCol = childTable.Columns.FirstOrDefault(c =>
            c.IsActive &&
            c.IsForeignKey &&
            string.Equals(c.ColumnName, request.ChildFkColumnName.Trim(), StringComparison.OrdinalIgnoreCase));

        if (fkCol is null ||
            !TryParseFkTarget(fkCol.FkReference, out var targetSchema, out var targetTable, out _) ||
            !string.Equals(targetSchema, WabTable.DefaultSchemaName, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(targetTable, parentTable.TableName, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<WabChildSectionDto>(Error.Validation(
                "wab.child_section.fk_mismatch",
                $"Column '{request.ChildFkColumnName}' on '{WabTable.DefaultSchemaName}.{childTable.TableName}' must be a foreign key referencing '{WabTable.DefaultSchemaName}.{parentTable.TableName}'."));
        }

        var filterColName = string.IsNullOrWhiteSpace(request.FilterColumnName) ? null : request.FilterColumnName.Trim();
        var filterVal = string.IsNullOrWhiteSpace(request.FilterValue) ? null : request.FilterValue.Trim();
        if ((filterColName is null) != (filterVal is null))
        {
            return Result.Failure<WabChildSectionDto>(Error.Validation(
                "wab.child_section.invalid_filter",
                "Both Filter Column and Filter Value must be specified together (or leave both blank)."));
        }

        if (filterColName is not null)
        {
            if (string.Equals(filterColName, fkCol.ColumnName, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure<WabChildSectionDto>(Error.Validation(
                    "wab.child_section.invalid_filter",
                    "Filter Column cannot be the same as the parent foreign key column."));
            }

            var filterColMeta = childTable.Columns.FirstOrDefault(c =>
                c.IsActive && string.Equals(c.ColumnName, filterColName, StringComparison.OrdinalIgnoreCase));
            if (filterColMeta is null)
            {
                return Result.Failure<WabChildSectionDto>(Error.Validation(
                    "wab.child_section.filter_col_not_found",
                    $"Filter Column '{filterColName}' was not found on '{WabTable.DefaultSchemaName}.{childTable.TableName}'."));
            }

            filterColName = filterColMeta.ColumnName;
        }

        var existingSections = await repository.GetChildSectionsAsync(parentTableId, cancellationToken);
        var normalizedTitle = request.SectionTitle.Trim();
        if (existingSections.Any(s =>
                (!request.Id.HasValue || s.Id != request.Id.Value) &&
                string.Equals(s.SectionTitle, normalizedTitle, StringComparison.OrdinalIgnoreCase)))
        {
            return Result.Failure<WabChildSectionDto>(Error.Conflict(
                "wab.child_section.duplicate_title",
                $"A 1-to-many section titled '{normalizedTitle}' already exists on this table."));
        }

        var duplicateTarget = existingSections.Any(s =>
            (!request.Id.HasValue || s.Id != request.Id.Value) &&
            s.ChildTableId == request.ChildTableId &&
            string.Equals(s.ChildFkColumnName, fkCol.ColumnName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(s.FilterColumnName ?? string.Empty, filterColName ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(s.FilterValue ?? string.Empty, filterVal ?? string.Empty, StringComparison.OrdinalIgnoreCase));

        if (duplicateTarget)
        {
            var hint = filterColName is null
                ? $"A 1-to-many section for '{childTable.TableName}' via '{fkCol.ColumnName}' already exists without a filter. To add multiple sections sharing '{childTable.TableName}' (e.g. Manual, Screenshot, Invoice), set a Filter Column and Filter Value."
                : $"A 1-to-many section for '{childTable.TableName}' with {filterColName} = '{filterVal}' already exists.";

            return Result.Failure<WabChildSectionDto>(Error.Conflict(
                "wab.child_section.duplicate",
                hint));
        }

        var safeMaxSize = Math.Clamp(request.MaxFileSizeMb, 1, 100);
        var safeSort = request.SortOrder > 0 ? request.SortOrder : existingSections.Count + 1;

        WabChildSection section;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            var existing = await repository.GetChildSectionAsync(request.Id.Value, cancellationToken);
            if (existing is null || existing.ParentTableId != parentTableId)
                return Result.Failure<WabChildSectionDto>(Error.NotFound("wab.child_section.not_found", "Child section was not found."));

            existing.Update(
                fkCol.ColumnName,
                request.SectionTitle,
                request.SupportsUpload,
                request.AllowMultipleFiles,
                request.AllowedExtensions,
                safeMaxSize,
                request.AllowAdd,
                request.AllowEdit,
                request.AllowDelete,
                safeSort,
                request.IsActive,
                updatedBy,
                filterColName,
                filterVal);
            section = existing;
        }
        else
        {
            section = new WabChildSection(
                parentTableId,
                request.ChildTableId,
                fkCol.ColumnName,
                request.SectionTitle,
                request.SupportsUpload,
                request.AllowMultipleFiles,
                request.AllowedExtensions,
                safeMaxSize,
                request.AllowAdd,
                request.AllowEdit,
                request.AllowDelete,
                safeSort,
                request.IsActive,
                updatedBy,
                filterColName,
                filterVal);
            await repository.AddChildSectionAsync(section, cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        typeof(WabChildSection).GetProperty(nameof(WabChildSection.ChildTable))!.SetValue(section, childTable);
        return Result.Success(MapChildSectionDto(section, byId));
    }

    public async Task<Result> DeleteChildSectionAsync(
        Guid parentTableId,
        Guid sectionId,
        CancellationToken cancellationToken = default)
    {
        var section = await repository.GetChildSectionAsync(sectionId, cancellationToken);
        if (section is null || section.ParentTableId != parentTableId)
            return Result.Failure(Error.NotFound("wab.child_section.not_found", "Child section was not found."));

        await repository.RemoveChildSectionAsync(section, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<WabParentRecordDetailDto>> GetParentRecordDetailAsync(
        Guid parentTableId,
        string keyValue,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(keyValue))
            return Result.Failure<WabParentRecordDetailDto>(Error.Validation("wab.record.key_required", "Primary key value is required."));

        var parentTable = await repository.GetTableDetailAsync(parentTableId, cancellationToken);
        if (parentTable is null)
            return Result.Failure<WabParentRecordDetailDto>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        if (!string.Equals(parentTable.Status, "Created", StringComparison.OrdinalIgnoreCase))
            return Result.Failure<WabParentRecordDetailDto>(Error.Validation("wab.table.not_created", "Table has not been created in PostgreSQL yet."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var parentDetail = MapToDetailDto(parentTable, byId, duplicateExists: false);

        var parentActiveCols = parentDetail.Columns.Where(c => c.IsActive).ToList();
        var parentPk = ResolveRowPrimaryKeyColumn(parentActiveCols);
        if (parentPk is null)
            return Result.Failure<WabParentRecordDetailDto>(Error.Validation("wab.record.single_pk_required", "Loading record details requires a single primary key column."));
        var parentAllColNames = parentActiveCols.Select(c => c.ColumnName).ToList();
        var parentQuery = await physicalSchemaExecutor.GetFilteredTableRecordsAsync(
            parentTable.Connection,
            WabTable.DefaultSchemaName,
            parentTable.TableName,
            parentAllColNames,
            parentPk,
            keyValue.Trim(),
            parentPk.ColumnName,
            limit: 1,
            cancellationToken);

        if (parentQuery.IsFailure)
            return Result.Failure<WabParentRecordDetailDto>(parentQuery.Error);

        if (parentQuery.Value.Rows.Count == 0)
            return Result.Failure<WabParentRecordDetailDto>(Error.NotFound("wab.record.not_found", $"Record '{keyValue}' was not found."));

        var parentRow = parentQuery.Value.Rows[0];
        var sectionDtos = new List<WabChildSectionDataDto>();

        var activeSections = (parentDetail.ChildSections ?? [])
            .Where(s => s.IsActive && string.Equals(s.ChildTableStatus, "Created", StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.SortOrder)
            .ToList();

        foreach (var sec in activeSections)
        {
            var childTable = await repository.GetTableDetailAsync(sec.ChildTableId, cancellationToken);
            if (childTable is null)
                continue;

            var childDetail = MapToDetailDto(childTable, byId, duplicateExists: false);
            var childActiveCols = childDetail.Columns.Where(c => c.IsActive).ToList();
            var childFkCol = childActiveCols.FirstOrDefault(c => string.Equals(c.ColumnName, sec.ChildFkColumnName, StringComparison.OrdinalIgnoreCase));
            var childPkCol = childActiveCols.FirstOrDefault(c => c.IsPrimaryKey);
            if (childFkCol is null || childPkCol is null)
                continue;

            var filters = new List<(WabColumnDto Column, string Value)>
            {
                (childFkCol, keyValue.Trim())
            };
            if (!string.IsNullOrWhiteSpace(sec.FilterColumnName) && !string.IsNullOrWhiteSpace(sec.FilterValue))
            {
                var filterColDto = childActiveCols.FirstOrDefault(c =>
                    string.Equals(c.ColumnName, sec.FilterColumnName, StringComparison.OrdinalIgnoreCase));
                if (filterColDto is not null)
                    filters.Add((filterColDto, sec.FilterValue.Trim()));
            }

            var childColNames = childActiveCols.Select(c => c.ColumnName).ToList();
            var childRecordsRes = await physicalSchemaExecutor.GetMultiFilteredTableRecordsAsync(
                childTable.Connection,
                WabTable.DefaultSchemaName,
                childTable.TableName,
                childColNames,
                filters,
                childPkCol.ColumnName,
                limit: 100,
                cancellationToken);

            var childRecords = childRecordsRes.IsSuccess
                ? childRecordsRes.Value
                : new WabTableRecordsDto(childColNames, []);

            var fkLookups = new Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>>(StringComparer.OrdinalIgnoreCase);
            foreach (var col in sec.ChildFormFields.Where(c =>
                         c.IsForeignKey &&
                         !string.IsNullOrWhiteSpace(c.FkReference) &&
                         string.IsNullOrWhiteSpace(c.ParentColumnName)))
            {
                if (!TryParseFkTarget(col.FkReference, out var refSchema, out var refTable, out var refKeyCol))
                    continue;

                fkLookups[col.ColumnName] = await GetReferenceSampleRowsAsync(
                    refSchema,
                    refTable,
                    refKeyCol,
                    childTable.Id,
                    cancellationToken);
            }

            var childKeys = childRecords.Rows
                .Select(r => r.TryGetValue(childPkCol.ColumnName, out var kv) ? kv : null)
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Select(k => k!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var rawAttachments = await repository.GetRecordAttachmentsAsync(childTable.Id, childKeys, cancellationToken);
            var attachmentsByKey = rawAttachments
                .GroupBy(a => a.RecordKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<WabRecordAttachmentDto>)g.Select(MapAttachmentDto).ToList(),
                    StringComparer.OrdinalIgnoreCase);

            sectionDtos.Add(new WabChildSectionDataDto(sec, childRecords, fkLookups, attachmentsByKey));
        }

        return Result.Success(new WabParentRecordDetailDto(keyValue.Trim(), parentRow, sectionDtos));
    }

    public async Task<Result<SaveWabTableRecordResultDto>> SaveChildRowAsync(
        Guid parentTableId,
        Guid sectionId,
        string parentKeyValue,
        string? childKeyValue,
        SaveWabTableRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(parentKeyValue))
            return Result.Failure<SaveWabTableRecordResultDto>(Error.Validation("wab.record.key_required", "Parent record key is required."));

        var section = await repository.GetChildSectionAsync(sectionId, cancellationToken);
        if (section is null || section.ParentTableId != parentTableId || !section.IsActive)
            return Result.Failure<SaveWabTableRecordResultDto>(Error.NotFound("wab.child_section.not_found", "Child section was not found."));

        var isUpdate = !string.IsNullOrWhiteSpace(childKeyValue);
        if (!isUpdate && !section.AllowAdd)
            return Result.Failure<SaveWabTableRecordResultDto>(Error.Validation("wab.child_section.add_disabled", "Adding rows is disabled for this section."));

        if (isUpdate && !section.AllowEdit)
            return Result.Failure<SaveWabTableRecordResultDto>(Error.Validation("wab.child_section.edit_disabled", "Editing rows is disabled for this section."));

        if (isUpdate)
        {
            var ownershipCheck = await VerifyChildRowBelongsToParentAsync(section, parentKeyValue.Trim(), childKeyValue!.Trim(), cancellationToken);
            if (ownershipCheck.IsFailure)
                return Result.Failure<SaveWabTableRecordResultDto>(ownershipCheck.Error);
        }

        var mergedValues = new Dictionary<string, string?>(request.Values ?? new Dictionary<string, string?>(), StringComparer.OrdinalIgnoreCase)
        {
            [section.ChildFkColumnName] = parentKeyValue.Trim()
        };

        if (!string.IsNullOrWhiteSpace(section.FilterColumnName) && !string.IsNullOrWhiteSpace(section.FilterValue))
        {
            mergedValues[section.FilterColumnName] = section.FilterValue.Trim();
        }

        if (isUpdate)
        {
            return await UpdateTableRecordAsync(
                section.ChildTableId,
                new UpdateWabTableRecordRequest(childKeyValue!.Trim(), mergedValues),
                cancellationToken);
        }

        return await SaveTableRecordAsync(
            section.ChildTableId,
            new SaveWabTableRecordRequest(mergedValues),
            cancellationToken);
    }

    public async Task<Result> DeleteChildRowAsync(
        Guid parentTableId,
        Guid sectionId,
        string parentKeyValue,
        string childKeyValue,
        CancellationToken cancellationToken = default)
    {
        var section = await repository.GetChildSectionAsync(sectionId, cancellationToken);
        if (section is null || section.ParentTableId != parentTableId || !section.IsActive)
            return Result.Failure(Error.NotFound("wab.child_section.not_found", "Child section was not found."));

        if (!section.AllowDelete)
            return Result.Failure(Error.Validation("wab.child_section.delete_disabled", "Deleting rows is disabled for this section."));

        var ownershipCheck = await VerifyChildRowBelongsToParentAsync(section, parentKeyValue.Trim(), childKeyValue.Trim(), cancellationToken);
        if (ownershipCheck.IsFailure)
            return ownershipCheck;

        var childTable = await repository.GetTableDetailAsync(section.ChildTableId, cancellationToken);
        if (childTable is null)
            return Result.Failure(Error.NotFound("wab.table.not_found", "Child table definition was not found."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var childDetail = MapToDetailDto(childTable, byId, duplicateExists: false);
        var childPk = childDetail.Columns.FirstOrDefault(c => c.IsActive && c.IsPrimaryKey);
        if (childPk is null)
            return Result.Failure(Error.Validation("wab.record.single_pk_required", "Child table requires a primary key column."));

        var attachments = await repository.GetRecordAttachmentsAsync(section.ChildTableId, [childKeyValue.Trim()], cancellationToken);
        foreach (var att in attachments)
        {
            if (fileStorage is not null)
                await fileStorage.DeleteIfExistsAsync(att.RelativePath, cancellationToken);

            var tracked = await repository.GetRecordAttachmentByIdAsync(att.Id, cancellationToken);
            if (tracked is not null)
                await repository.RemoveRecordAttachmentAsync(tracked, cancellationToken);
        }

        var delResult = await physicalSchemaExecutor.DeleteTableRecordAsync(
            childTable.Connection,
            WabTable.DefaultSchemaName,
            childTable.TableName,
            childPk,
            childKeyValue.Trim(),
            cancellationToken);

        if (delResult.IsFailure)
            return delResult;

        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<WabRecordAttachmentDto>>> UploadChildAttachmentsAsync(
        Guid parentTableId,
        Guid sectionId,
        string parentKeyValue,
        string? childKeyValue,
        IReadOnlyList<WabUploadFileInput> files,
        string? uploadedBy = null,
        CancellationToken cancellationToken = default)
    {
        if (fileStorage is null)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.upload.unavailable", "File storage service is not configured."));

        if (files.Count == 0)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.upload.no_files", "Select at least one file to upload."));

        var section = await repository.GetChildSectionAsync(sectionId, cancellationToken);
        if (section is null || section.ParentTableId != parentTableId || !section.IsActive)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.NotFound("wab.child_section.not_found", "Child section was not found."));

        if (!section.SupportsUpload)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.upload.not_supported", $"Section '{section.SectionTitle}' does not have file upload enabled."));

        if (!section.AllowMultipleFiles && files.Count > 1)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.upload.single_file_only", $"Section '{section.SectionTitle}' only allows a single file upload at a time."));

        var childTable = await repository.GetTableDetailAsync(section.ChildTableId, cancellationToken);
        if (childTable is null)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.NotFound("wab.table.not_found", "Child table definition was not found."));

        if (!string.Equals(childTable.Status, "Created", StringComparison.OrdinalIgnoreCase))
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.table.not_created", "Child table must be created in PostgreSQL before uploading files."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var childDetail = MapToDetailDto(childTable, byId, duplicateExists: false);
        var childPk = childDetail.Columns.FirstOrDefault(c => c.IsActive && c.IsPrimaryKey);
        if (childPk is null)
            return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.record.single_pk_required", "Child table requires a primary key column."));

        var uploadedDtos = new List<WabRecordAttachmentDto>(files.Count);

        if (!string.IsNullOrWhiteSpace(childKeyValue))
        {
            var trimmedChildKey = childKeyValue.Trim();
            var ownership = await VerifyChildRowBelongsToParentAsync(section, parentKeyValue.Trim(), trimmedChildKey, cancellationToken);
            if (ownership.IsFailure)
                return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(ownership.Error);

            if (!section.AllowMultipleFiles)
            {
                var existingAtts = await repository.GetRecordAttachmentsAsync(section.ChildTableId, [trimmedChildKey], cancellationToken);
                if (existingAtts.Count + files.Count > 1)
                    return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.upload.single_file_only", "Only one file is allowed per row in this section."));
            }

            foreach (var file in files)
            {
                var stored = await fileStorage.SaveAsync(
                    section.ChildTableId,
                    trimmedChildKey,
                    file.FileName,
                    file.ContentType,
                    file.Content,
                    file.Length,
                    section.AllowedExtensions,
                    section.MaxFileSizeMb,
                    cancellationToken);

                if (stored.IsFailure)
                    return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(stored.Error);

                var qualifiedChildTable = $"{WabTable.DefaultSchemaName}.{childTable.TableName}";
                var docType = !string.IsNullOrWhiteSpace(section.FilterValue)
                    ? section.FilterValue.Trim()
                    : section.SectionTitle;

                var entity = new WabRecordAttachment(
                    section.ChildTableId,
                    trimmedChildKey,
                    section.Id,
                    Path.GetFileName(file.FileName),
                    stored.Value.StoredFileName,
                    stored.Value.RelativePath,
                    stored.Value.ContentType,
                    stored.Value.SizeBytes,
                    uploadedBy,
                    qualifiedChildTable,
                    docType);

                await repository.AddRecordAttachmentAsync(entity, cancellationToken);
                uploadedDtos.Add(MapAttachmentDto(entity));
            }
        }
        else
        {
            if (!section.AllowAdd)
                return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.child_section.add_disabled", "Adding rows is disabled for this section."));

            foreach (var file in files)
            {
                var autoValues = BuildAutoChildRowValues(
                    childDetail,
                    section.ChildFkColumnName,
                    parentKeyValue.Trim(),
                    section.FilterColumnName,
                    section.FilterValue,
                    file.FileName);
                var insertRes = await SaveTableRecordAsync(section.ChildTableId, new SaveWabTableRecordRequest(autoValues), cancellationToken);
                if (insertRes.IsFailure)
                    return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(insertRes.Error);

                if (!insertRes.Value.SavedRow.TryGetValue(childPk.ColumnName, out var newKey) || string.IsNullOrWhiteSpace(newKey))
                    return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(Error.Validation("wab.record.key_missing", "Inserted child row did not return a primary key."));

                var stored = await fileStorage.SaveAsync(
                    section.ChildTableId,
                    newKey,
                    file.FileName,
                    file.ContentType,
                    file.Content,
                    file.Length,
                    section.AllowedExtensions,
                    section.MaxFileSizeMb,
                    cancellationToken);

                if (stored.IsFailure)
                {
                    await physicalSchemaExecutor.DeleteTableRecordAsync(
                        childTable.Connection,
                        WabTable.DefaultSchemaName,
                        childTable.TableName,
                        childPk,
                        newKey,
                        cancellationToken);
                    return Result.Failure<IReadOnlyList<WabRecordAttachmentDto>>(stored.Error);
                }

                var qualifiedChildTable = $"{WabTable.DefaultSchemaName}.{childTable.TableName}";
                var docType = !string.IsNullOrWhiteSpace(section.FilterValue)
                    ? section.FilterValue.Trim()
                    : section.SectionTitle;

                var entity = new WabRecordAttachment(
                    section.ChildTableId,
                    newKey,
                    section.Id,
                    Path.GetFileName(file.FileName),
                    stored.Value.StoredFileName,
                    stored.Value.RelativePath,
                    stored.Value.ContentType,
                    stored.Value.SizeBytes,
                    uploadedBy,
                    qualifiedChildTable,
                    docType);

                await repository.AddRecordAttachmentAsync(entity, cancellationToken);
                uploadedDtos.Add(MapAttachmentDto(entity));
            }
        }

        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success<IReadOnlyList<WabRecordAttachmentDto>>(uploadedDtos);
    }

    public async Task<Result<IReadOnlyList<WabJsonAttachmentItemDto>>> UploadJsonColumnAttachmentsAsync(
        Guid tableId,
        string columnName,
        string attachmentType,
        string? name,
        string? description,
        string? recordKey,
        IReadOnlyList<WabUploadFileInput> files,
        string? uploadedBy = null,
        CancellationToken cancellationToken = default,
        string? fieldName = null)
    {
        if (fileStorage is null)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.unavailable", "File storage service is not configured."));

        if (files.Count == 0)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.no_files", "Select at least one file to upload."));

        var normalizedType = NormalizeJsonGroupKey(attachmentType);
        if (string.IsNullOrWhiteSpace(normalizedType))
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.type_required", "Attachment type is required (e.g. invoice, screenshot)."));

        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
        if (table is null)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.NotFound("wab.table.not_found", "Table definition was not found."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var detail = MapToDetailDto(table, byId, duplicateExists: false);
        var targetCol = detail.Columns.FirstOrDefault(c =>
            c.IsActive &&
            string.Equals(c.ColumnName, columnName?.Trim(), StringComparison.OrdinalIgnoreCase));

        if (targetCol is null)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.NotFound("wab.column.not_found", $"Column '{columnName}' was not found."));

        var upperType = targetCol.DataTypeName.Trim().ToUpperInvariant();
        if (upperType is not ("JSON" or "JSONB"))
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.invalid_column_type", $"Column '{targetCol.ColumnName}' must be JSON or JSONB."));

        var (allowedExts, maxSizeMb, allowMultiple, maxFiles) = ResolveJsonFieldUploadRules(targetCol.JsonAttachmentTypes, normalizedType, fieldName);
        if (!allowMultiple && files.Count > 1)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.single_file_only", "This attachment field only allows a single file."));

        if (maxFiles is > 0 && files.Count > maxFiles.Value)
            return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(Error.Validation("wab.upload.too_many_files", $"At most {maxFiles.Value} file(s) can be uploaded at once."));

        var effectiveKey = string.IsNullOrWhiteSpace(recordKey) ? "pending" : recordKey.Trim();
        var qualifiedTable = $"{WabTable.DefaultSchemaName}.{table.TableName}";
        var items = new List<WabJsonAttachmentItemDto>(files.Count);
        var trimmedName = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        var trimmedDesc = string.IsNullOrWhiteSpace(description) ? string.Empty : description.Trim();

        foreach (var file in files)
        {
            var stored = await fileStorage.SaveAsync(
                table.Id,
                effectiveKey,
                file.FileName,
                file.ContentType,
                file.Content,
                file.Length,
                allowedExts,
                maxSizeMb,
                cancellationToken);

            if (stored.IsFailure)
                return Result.Failure<IReadOnlyList<WabJsonAttachmentItemDto>>(stored.Error);

            var safeOriginalName = Path.GetFileName(file.FileName);
            var itemName = trimmedName ?? (Path.GetFileNameWithoutExtension(safeOriginalName) is { Length: > 0 } baseName ? baseName : safeOriginalName);

            var entity = new WabRecordAttachment(
                table.Id,
                effectiveKey,
                childSectionId: null,
                safeOriginalName,
                stored.Value.StoredFileName,
                stored.Value.RelativePath,
                stored.Value.ContentType,
                stored.Value.SizeBytes,
                uploadedBy,
                qualifiedTable,
                normalizedType);

            await repository.AddRecordAttachmentAsync(entity, cancellationToken);

            items.Add(new WabJsonAttachmentItemDto(
                entity.Id,
                normalizedType,
                safeOriginalName,
                stored.Value.ContentType,
                stored.Value.SizeBytes,
                itemName,
                trimmedDesc,
                $"/Wab/FormDesigner/Attachments/{entity.Id}",
                entity.CreatedAt));
        }

        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success<IReadOnlyList<WabJsonAttachmentItemDto>>(items);
    }

    public async Task<Result<(WabRecordAttachmentDto Metadata, Stream Content)>> DownloadAttachmentAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        if (fileStorage is null)
            return Result.Failure<(WabRecordAttachmentDto, Stream)>(Error.Validation("wab.upload.unavailable", "File storage service is not configured."));

        var att = await repository.GetRecordAttachmentByIdAsync(attachmentId, cancellationToken);
        if (att is null)
            return Result.Failure<(WabRecordAttachmentDto, Stream)>(Error.NotFound("wab.upload.not_found", "Attachment was not found."));

        var streamResult = await fileStorage.OpenReadAsync(att.RelativePath, cancellationToken);
        if (streamResult.IsFailure)
            return Result.Failure<(WabRecordAttachmentDto, Stream)>(streamResult.Error);

        return Result.Success((MapAttachmentDto(att), streamResult.Value));
    }

    public async Task<WabRecordAttachmentDto?> GetAttachmentMetadataAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var att = await repository.GetRecordAttachmentByIdAsync(attachmentId, cancellationToken);
        return att is null ? null : MapAttachmentDto(att);
    }

    public async Task<Result> DeleteAttachmentAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var att = await repository.GetRecordAttachmentByIdAsync(attachmentId, cancellationToken);
        if (att is null)
            return Result.Failure(Error.NotFound("wab.upload.not_found", "Attachment was not found."));

        if (fileStorage is not null)
            await fileStorage.DeleteIfExistsAsync(att.RelativePath, cancellationToken);

        await repository.RemoveRecordAttachmentAsync(att, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> VerifyChildRowBelongsToParentAsync(
        WabChildSection section,
        string parentKeyValue,
        string childKeyValue,
        CancellationToken cancellationToken)
    {
        var childTable = await repository.GetTableDetailAsync(section.ChildTableId, cancellationToken);
        if (childTable is null)
            return Result.Failure(Error.NotFound("wab.table.not_found", "Child table definition was not found."));

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var childDetail = MapToDetailDto(childTable, byId, duplicateExists: false);
        var childPk = childDetail.Columns.FirstOrDefault(c => c.IsActive && c.IsPrimaryKey);
        var childFk = childDetail.Columns.FirstOrDefault(c => c.IsActive && string.Equals(c.ColumnName, section.ChildFkColumnName, StringComparison.OrdinalIgnoreCase));

        if (childPk is null || childFk is null)
            return Result.Failure(Error.Validation("wab.child_section.invalid_keys", "Child table must have active primary key and foreign key columns."));

        var selectCols = new List<string> { childPk.ColumnName, childFk.ColumnName };
        if (!string.IsNullOrWhiteSpace(section.FilterColumnName) &&
            !selectCols.Contains(section.FilterColumnName, StringComparer.OrdinalIgnoreCase))
        {
            selectCols.Add(section.FilterColumnName);
        }

        var res = await physicalSchemaExecutor.GetFilteredTableRecordsAsync(
            childTable.Connection,
            WabTable.DefaultSchemaName,
            childTable.TableName,
            selectCols,
            childPk,
            childKeyValue,
            childPk.ColumnName,
            limit: 1,
            cancellationToken);

        if (res.IsFailure)
            return Result.Failure(res.Error);

        if (res.Value.Rows.Count == 0)
            return Result.Failure(Error.NotFound("wab.record.not_found", "Child record was not found."));

        res.Value.Rows[0].TryGetValue(childFk.ColumnName, out var actualParentKey);
        if (!string.Equals(actualParentKey?.Trim(), parentKeyValue, StringComparison.OrdinalIgnoreCase))
            return Result.Failure(Error.Validation("wab.child_section.parent_mismatch", "Child record does not belong to the selected parent record."));

        if (!string.IsNullOrWhiteSpace(section.FilterColumnName) && !string.IsNullOrWhiteSpace(section.FilterValue))
        {
            res.Value.Rows[0].TryGetValue(section.FilterColumnName, out var actualFilterVal);
            if (!string.Equals(actualFilterVal?.Trim(), section.FilterValue.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure(Error.Validation(
                    "wab.child_section.filter_mismatch",
                    $"Child record does not belong to section '{section.SectionTitle}'."));
            }
        }

        return Result.Success();
    }

    private static Dictionary<string, string?> BuildAutoChildRowValues(
        WabTableDetailDto childDetail,
        string fkColumnName,
        string parentKeyValue,
        string? filterColumnName,
        string? filterValue,
        string originalFileName)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            [fkColumnName] = parentKeyValue
        };

        if (!string.IsNullOrWhiteSpace(filterColumnName) && !string.IsNullOrWhiteSpace(filterValue))
        {
            values[filterColumnName] = filterValue.Trim();
        }

        var safeFileName = Path.GetFileName(originalFileName);
        var titleWithoutExt = Path.GetFileNameWithoutExtension(safeFileName);
        if (string.IsNullOrWhiteSpace(titleWithoutExt))
            titleWithoutExt = safeFileName;

        var labelCol = childDetail.Columns.FirstOrDefault(c =>
            c.IsActive &&
            !c.IsPrimaryKey &&
            !c.IsForeignKey &&
            !string.Equals(c.ColumnName, fkColumnName, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(filterColumnName) ||
             !string.Equals(c.ColumnName, filterColumnName, StringComparison.OrdinalIgnoreCase)) &&
            c.DataTypeName.ToUpperInvariant() is "VARCHAR" or "CHAR" or "TEXT" &&
            (c.ColumnName.Contains("name", StringComparison.OrdinalIgnoreCase) ||
             c.ColumnName.Contains("title", StringComparison.OrdinalIgnoreCase) ||
             c.ColumnName.Contains("file", StringComparison.OrdinalIgnoreCase) ||
             c.ColumnName.Contains("label", StringComparison.OrdinalIgnoreCase) ||
             c.ColumnName.Contains("description", StringComparison.OrdinalIgnoreCase)))
            ?? childDetail.Columns.FirstOrDefault(c =>
                c.IsActive &&
                !c.IsPrimaryKey &&
                !c.IsForeignKey &&
                !string.Equals(c.ColumnName, fkColumnName, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(filterColumnName) ||
                 !string.Equals(c.ColumnName, filterColumnName, StringComparison.OrdinalIgnoreCase)) &&
                c.DataTypeName.ToUpperInvariant() is "VARCHAR" or "CHAR" or "TEXT");

        if (labelCol is not null)
        {
            var rawVal = labelCol.ColumnName.Contains("file", StringComparison.OrdinalIgnoreCase)
                ? safeFileName
                : titleWithoutExt;

            if (labelCol.Length is > 0 && rawVal.Length > labelCol.Length.Value)
                rawVal = rawVal[..labelCol.Length.Value];

            values[labelCol.ColumnName] = rawVal;
        }

        return values;
    }

    private async Task ReassignPendingJsonAttachmentsAsync(
        IReadOnlyList<WabColumnDto> activeCols,
        IReadOnlyDictionary<string, string?> submitted,
        IReadOnlyDictionary<string, string?> savedRow,
        CancellationToken cancellationToken)
    {
        var pkCol = ResolveRowPrimaryKeyColumn(activeCols)?.ColumnName;
        if (string.IsNullOrWhiteSpace(pkCol) ||
            !savedRow.TryGetValue(pkCol, out var newKey) ||
            string.IsNullOrWhiteSpace(newKey))
        {
            return;
        }

        var attachmentIds = new HashSet<Guid>();
        foreach (var col in activeCols.Where(c => c.IsJsonAttachment))
        {
            if (!submitted.TryGetValue(col.ColumnName, out var rawJson) || string.IsNullOrWhiteSpace(rawJson))
                continue;

            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                CollectAttachmentIds(doc.RootElement, attachmentIds);
            }
            catch
            {
                // Ignore malformed JSON here; DB insert already validated JSON syntax.
            }
        }

        if (attachmentIds.Count == 0)
            return;

        var rows = await repository.GetAttachmentsByIdsAsync(attachmentIds, cancellationToken);
        var changed = false;
        foreach (var att in rows.Where(r => string.Equals(r.RecordKey, "pending", StringComparison.OrdinalIgnoreCase)))
        {
            att.ReassignRecordKey(newKey);
            changed = true;
        }

        if (changed)
            await repository.SaveChangesAsync(cancellationToken);
    }

    private static void CollectAttachmentIds(JsonElement element, HashSet<Guid> ids)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                CollectAttachmentIds(item, ids);
            return;
        }

        if (element.ValueKind != JsonValueKind.Object)
            return;

        foreach (var prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, "attachmentId", StringComparison.OrdinalIgnoreCase) &&
                prop.Value.ValueKind == JsonValueKind.String &&
                Guid.TryParse(prop.Value.GetString(), out var attId))
            {
                ids.Add(attId);
            }
            else if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                CollectAttachmentIds(prop.Value, ids);
            }
        }
    }

    private static (string AllowedExtensions, int MaxSizeMb, bool AllowMultiple, int? MaxFiles) ResolveJsonFieldUploadRules(
        string? rawSchema,
        string sectionKey,
        string? fieldName)
    {
        const string defaultExts = WabChildSection.DefaultAllowedExtensions;
        const int defaultMaxMb = 25;

        if (string.IsNullOrWhiteSpace(rawSchema) || !rawSchema.TrimStart().StartsWith('{'))
            return (defaultExts, defaultMaxMb, true, null);

        try
        {
            using var doc = JsonDocument.Parse(rawSchema);
            if (!doc.RootElement.TryGetProperty("sections", out var sectionsEl) ||
                sectionsEl.ValueKind != JsonValueKind.Array)
            {
                return (defaultExts, defaultMaxMb, true, null);
            }

            foreach (var sec in sectionsEl.EnumerateArray())
            {
                if (sec.ValueKind != JsonValueKind.Object)
                    continue;

                var secKey = sec.TryGetProperty("key", out var kEl) ? NormalizeJsonGroupKey(kEl.GetString()) : string.Empty;
                if (!string.Equals(secKey, sectionKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!sec.TryGetProperty("fields", out var fieldsEl) || fieldsEl.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var fld in fieldsEl.EnumerateArray())
                {
                    if (fld.ValueKind != JsonValueKind.Object)
                        continue;

                    var fType = fld.TryGetProperty("type", out var tEl) ? tEl.GetString() : null;
                    if (!string.Equals(fType, "file", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fName = fld.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(fieldName) &&
                        !string.Equals(fName, fieldName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var exts = defaultExts;
                    if (fld.TryGetProperty("acceptedTypes", out var accEl) && accEl.ValueKind == JsonValueKind.Array)
                    {
                        var list = accEl.EnumerateArray()
                            .Where(x => x.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(x.GetString()))
                            .Select(x => x.GetString()!.Trim())
                            .ToList();
                        if (list.Count > 0)
                            exts = string.Join(",", list);
                    }

                    var maxMb = defaultMaxMb;
                    if (fld.TryGetProperty("maxSizeMB", out var mbEl) && mbEl.TryGetInt32(out var parsedMb) && parsedMb > 0)
                        maxMb = Math.Clamp(parsedMb, 1, 100);

                    var multiple = !fld.TryGetProperty("multiple", out var mulEl) || mulEl.ValueKind != JsonValueKind.False;

                    int? maxFiles = null;
                    if (fld.TryGetProperty("maxFiles", out var mfEl) && mfEl.TryGetInt32(out var parsedMaxFiles) && parsedMaxFiles > 0)
                        maxFiles = parsedMaxFiles;

                    return (exts, maxMb, multiple, maxFiles);
                }
            }
        }
        catch
        {
            // Fallback to defaults if custom/unparseable
        }

        return (defaultExts, defaultMaxMb, true, null);
    }

    private static WabColumnDto? ResolveRowPrimaryKeyColumn(IReadOnlyList<WabColumnDto> activeCols)
    {
        var pkCols = activeCols.Where(c => c.IsPrimaryKey).ToList();
        if (pkCols.Count == 1)
            return pkCols[0];

        if (pkCols.Count > 1)
        {
            var identityPks = pkCols
                .Where(c => !string.Equals(c.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (identityPks.Count == 1)
                return identityPks[0];
        }

        return null;
    }

    private static bool IsColumnEffectivelyRequired(WabColumnDto col) =>
        (col.IsRequired && !string.Equals(col.IdentityMode, WabIdentityModes.Always, StringComparison.OrdinalIgnoreCase)) ||
        (!col.IsNullable &&
         string.IsNullOrWhiteSpace(col.DefaultValue) &&
         string.Equals(col.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase));

    private static string NormalizeJsonGroupKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var lowered = raw.Trim().ToLowerInvariant();
        var chars = lowered
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')
            .ToArray();
        var collapsed = Regex.Replace(new string(chars), "_+", "_").Trim('_');
        return collapsed;
    }

    private static WabRecordAttachmentDto MapAttachmentDto(WabRecordAttachment a) =>
        new(
            a.Id,
            a.TableId,
            a.RecordKey,
            a.ChildSectionId,
            a.OriginalFileName,
            a.ContentType,
            a.SizeBytes,
            a.CreatedAt,
            a.TableName,
            a.DocumentType);

    public async Task<WabDashboardAssetSummaryDto> GetDashboardAssetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var tables = await repository.GetTablesAsync(cancellationToken);
        var createdMainTables = tables
            .Where(t => !t.IsLookup && string.Equals(t.Status, "Created", StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => string.IsNullOrWhiteSpace(t.DisplayName) ? t.TableName : t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var itAssetTables = new List<WabAssetTableCountDto>();
        var nonItAssetTables = new List<WabAssetTableCountDto>();
        long itTotal = 0;
        long nonItTotal = 0;
        int failedCount = 0;

        foreach (var table in createdMainTables)
        {
            var isItAsset = string.Equals(table.AssetCategory, WabAssetCategories.ItAssets, StringComparison.OrdinalIgnoreCase);
            var isNonItAsset = string.Equals(table.AssetCategory, WabAssetCategories.NonItAssets, StringComparison.OrdinalIgnoreCase);
            if (!isItAsset && !isNonItAsset)
                continue;

            var countResult = await physicalSchemaExecutor.GetTableRecordCountAsync(
                table.Connection,
                WabTable.DefaultSchemaName,
                table.TableName,
                cancellationToken);

            long count = 0;
            if (countResult.IsSuccess)
                count = countResult.Value;
            else
                failedCount++;

            var displayName = string.IsNullOrWhiteSpace(table.DisplayName) ? table.TableName : table.DisplayName;
            var item = new WabAssetTableCountDto(
                table.Id,
                table.TableName,
                displayName,
                isItAsset ? WabAssetCategories.ItAssets : WabAssetCategories.NonItAssets,
                count);

            if (isItAsset)
            {
                itAssetTables.Add(item);
                itTotal += count;
            }
            else
            {
                nonItAssetTables.Add(item);
                nonItTotal += count;
            }
        }

        return new WabDashboardAssetSummaryDto(
            itTotal,
            itAssetTables.Count,
            nonItTotal,
            nonItAssetTables.Count,
            itAssetTables,
            nonItAssetTables,
            failedCount);
    }
}
