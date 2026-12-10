using System.Text.RegularExpressions;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public sealed partial class WabTableDesignerService(
    IWabTableDesignerRepository repository,
    IPhysicalSchemaExecutor physicalSchemaExecutor,
    IWabSchemaService? schemaService = null) : IWabTableDesignerService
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
        Guid? schemaId = null,
        CancellationToken cancellationToken = default)
    {
        var tables = await repository.GetTablesAsync(schemaId, cancellationToken);
        return tables
            .Select(t => new WabTableSummaryDto(
                t.Id,
                t.SchemaId,
                t.Schema.SchemaName,
                t.Schema.Connection.ConnectionName,
                t.Schema.Connection.Environment.Code,
                t.TableName,
                t.DisplayName,
                t.ApplicationModule,
                t.TableType,
                t.Status,
                t.Version,
                t.Columns.Count,
                t.UpdatedAt ?? t.CreatedAt,
                t.IsLookup))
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
        var tables = await repository.GetTablesAsync(schemaId: null, cancellationToken);
        var activeTable = excludeTableId.HasValue
            ? tables.FirstOrDefault(t => t.Id == excludeTableId.Value)
            : null;
        var activeQualifiedName = activeTable is not null
            ? $"{activeTable.Schema.SchemaName}.{activeTable.TableName}"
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

            var qualified = $"{t.Schema.SchemaName}.{t.TableName}";
            merged[qualified] = new WabReferenceTableOptionDto(
                t.Id,
                t.Schema.SchemaName,
                t.TableName,
                t.DisplayName,
                qualified,
                targetCols);
        }

        var physicalTables = await physicalSchemaExecutor.GetPhysicalReferenceTablesAsync(
            activeTable?.Schema.Connection,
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
            connection = table?.Schema.Connection;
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

        var table = await repository.GetTableDetailAsync(tableId, cancellationToken);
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
            table.Schema.Connection,
            cancellationToken) ?? [];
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
            connection = table?.Schema.Connection;
        }

        var safeSchema = targetSchemaName.Trim();
        var safeTable = targetTableName.Trim();

        IReadOnlyList<string>? cols = connection is not null
            ? await physicalSchemaExecutor.GetExistingTableColumnsAsync(connection, safeSchema, safeTable, cancellationToken)
            : null;

        var allWabTables = await repository.GetTablesAsync(schemaId: null, cancellationToken);
        var wabTargetTable = allWabTables.FirstOrDefault(t =>
            string.Equals(t.Schema.SchemaName, safeSchema, StringComparison.OrdinalIgnoreCase) &&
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

        var schema = await ResolveSchemaAsync(request.SchemaId, createdBy, cancellationToken);
        if (schema is null)
            return Result.Failure<WabTableDetailDto>(Error.NotFound("wab.schema.not_found", "Selected schema was not found."));

        if (schema.IsSystem)
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.schema.system_protected", "Cannot create tables inside system schema."));

        var applicationModule = string.IsNullOrWhiteSpace(request.ApplicationModule)
            ? schema.ApplicationModule
            : request.ApplicationModule.Trim();

        var normalizedTable = request.TableName.Trim();
        if (await repository.TableExistsAsync(schema.Id, normalizedTable, null, cancellationToken))
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Conflict("wab.table.duplicate", $"Table '{schema.SchemaName}.{normalizedTable}' already exists."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var bigintType = dataTypes.FirstOrDefault(dt => string.Equals(dt.TypeName, "BIGINT", StringComparison.OrdinalIgnoreCase))
                         ?? dataTypes.First();

        var tableType = !string.IsNullOrWhiteSpace(request.TableType) && AllowedTableTypes.Contains(request.TableType)
            ? request.TableType.Trim()
            : "Transactional";
        var table = new WabTable(
            schema.Id,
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
            isLookup: request.IsLookup);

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

        var targetSchemaId = request.SchemaId.HasValue && request.SchemaId.Value != Guid.Empty
            ? request.SchemaId.Value
            : table.SchemaId;

        var targetSchema = await repository.GetSchemaWithConnectionAsync(targetSchemaId, cancellationToken);
        if (targetSchema is null)
            return Result.Failure<WabTableDetailDto>(Error.NotFound("wab.schema.not_found", "Selected schema was not found."));

        if (targetSchema.IsSystem)
            return Result.Failure<WabTableDetailDto>(Error.Validation("wab.schema.system_protected", "Cannot move table to system schema."));

        var applicationModule = string.IsNullOrWhiteSpace(request.ApplicationModule)
            ? (string.IsNullOrWhiteSpace(table.ApplicationModule) ? targetSchema.ApplicationModule : table.ApplicationModule)
            : request.ApplicationModule.Trim();

        var normalizedTableName = request.TableName.Trim();
        var duplicateTable = await repository.TableExistsAsync(targetSchema.Id, normalizedTableName, table.Id, cancellationToken);
        if (duplicateTable)
        {
            return Result.Failure<WabTableDetailDto>(
                Error.Conflict("wab.table.duplicate", $"Table '{targetSchema.SchemaName}.{normalizedTableName}' already exists."));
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

        var validation = WabPostgreSqlDdlGenerator.ValidateAndGenerateDdl(
            targetSchema.SchemaName,
            targetSchema.Connection.ConnectionName,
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
            table.RenameAndMoveSchema(targetSchema.Id, normalizedTableName, updatedBy);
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
            isLookup: request.IsLookup);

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
                cascadeFilterColumn: filterCol));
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

        if (string.IsNullOrWhiteSpace(manualSql))
        {
            var existingCols = await physicalSchemaExecutor.GetExistingTableColumnsAsync(
                table.Schema.Connection,
                table.Schema.SchemaName,
                table.TableName,
                cancellationToken);

            if (existingCols is not null)
            {
                var (alterSql, addedCount) = WabPostgreSqlDdlGenerator.BuildAlterAddMissingColumnsDdl(
                    table.Schema.SchemaName,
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
                        table.Schema.SchemaName,
                        table.TableName,
                        table.Status,
                        string.Empty,
                        $"Table '{table.Schema.SchemaName}.{table.TableName}' already exists on '{table.Schema.Connection.ConnectionName}' and all active columns are already in sync."));
                }

                sqlToExecute = alterSql;
                successMessage =
                    $"Updated existing table '{table.Schema.SchemaName}.{table.TableName}' on '{table.Schema.Connection.ConnectionName}' (added {addedCount} new column(s)).";
            }
            else
            {
                sqlToExecute = detail.Validation.GeneratedDdl;
                successMessage =
                    $"Executed DDL on '{table.Schema.Connection.ConnectionName}' and created '{table.Schema.SchemaName}.{table.TableName}'.";
            }
        }
        else
        {
            sqlToExecute = manualSql.Trim();
            successMessage =
                $"Executed DDL on '{table.Schema.Connection.ConnectionName}' and created '{table.Schema.SchemaName}.{table.TableName}'.";
        }

        var execResult = await physicalSchemaExecutor.ExecuteDdlAsync(
            table.Schema.Connection,
            sqlToExecute,
            ensureSchemaName: table.Schema.SchemaName,
            cancellationToken);

        if (execResult.IsFailure)
            return Result.Failure<ExecuteWabTableDdlResultDto>(execResult.Error);

        table.MarkCreated(executedBy);
        await repository.SaveChangesAsync(cancellationToken);

        return Result.Success(new ExecuteWabTableDdlResultDto(
            table.Id,
            table.Schema.SchemaName,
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

        var pkCol = orderedCols.FirstOrDefault(c => c.IsPrimaryKey)?.ColumnName;
        return await physicalSchemaExecutor.GetTableRecordsAsync(
            table.Schema.Connection,
            table.Schema.SchemaName,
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
        var pkCol = orderedCols.FirstOrDefault(c => c.IsPrimaryKey)?.ColumnName;

        return await physicalSchemaExecutor.GetTableRecordsAsync(
            table.Schema.Connection,
            table.Schema.SchemaName,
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
                Error.Validation("wab.table.not_created", $"Table '{table.Schema.SchemaName}.{table.TableName}' must be generated in PostgreSQL before updating data."));
        }

        var dataTypes = await repository.GetDataTypesAsync(cancellationToken);
        var byId = dataTypes.ToDictionary(dt => dt.Id);
        var detail = MapToDetailDto(table, byId, duplicateExists: false);

        var activeCols = detail.Columns.Where(c => c.IsActive).ToList();
        var pkCols = activeCols.Where(c => c.IsPrimaryKey).ToList();
        if (pkCols.Count != 1)
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.record.single_pk_required", "Updating records requires a table with a single primary key column."));
        }

        if (string.IsNullOrWhiteSpace(request.KeyValue))
        {
            return Result.Failure<SaveWabTableRecordResultDto>(
                Error.Validation("wab.record.key_required", "Primary key value is required to update a record."));
        }

        var pkCol = pkCols[0];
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

            if (!hasValue && !col.IsNullable && string.IsNullOrWhiteSpace(col.DefaultValue) &&
                string.Equals(col.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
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
            table.Schema.Connection,
            table.Schema.SchemaName,
            table.TableName,
            pkCol,
            request.KeyValue.Trim(),
            valuesToUpdate,
            returnCols,
            cancellationToken);

        if (updateResult.IsFailure)
            return Result.Failure<SaveWabTableRecordResultDto>(updateResult.Error);

        return Result.Success(new SaveWabTableRecordResultDto(
            $"Updated record in '{table.Schema.SchemaName}.{table.TableName}'.",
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
                Error.Validation("wab.table.not_created", $"Table '{table.Schema.SchemaName}.{table.TableName}' must be generated in PostgreSQL before inserting data."));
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

            if (!hasValue && !col.IsNullable && string.IsNullOrWhiteSpace(col.DefaultValue) &&
                string.Equals(col.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure<SaveWabTableRecordResultDto>(
                    Error.Validation("wab.record.required_field", $"Field '{col.DisplayName}' is required."));
            }

            if (!hasValue && (!string.IsNullOrWhiteSpace(col.DefaultValue) || !string.Equals(col.IdentityMode, WabIdentityModes.None, StringComparison.OrdinalIgnoreCase)))
                continue;

            valuesToInsert.Add((col, rawVal));
        }

        var cascadeError = await ValidateSubmittedCascadeValuesAsync(table, formCols, submitted, cancellationToken);
        if (cascadeError is not null)
            return Result.Failure<SaveWabTableRecordResultDto>(cascadeError);

        var returnCols = activeCols.Select(c => c.ColumnName).ToList();
        var insertResult = await physicalSchemaExecutor.InsertTableRecordAsync(
            table.Schema.Connection,
            table.Schema.SchemaName,
            table.TableName,
            valuesToInsert,
            returnCols,
            cancellationToken);

        if (insertResult.IsFailure)
            return Result.Failure<SaveWabTableRecordResultDto>(insertResult.Error);

        return Result.Success(new SaveWabTableRecordResultDto(
            $"Saved record into '{table.Schema.SchemaName}.{table.TableName}'.",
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
                c.CascadeFilterColumn);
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
            table.Schema.SchemaName,
            table.Schema.Connection.ConnectionName,
            table.TableName,
            table.ApplicationModule,
            table.Description,
            table.Status,
            table.Version,
            validationInput,
            duplicateExists);

        return new WabTableDetailDto(
            table.Id,
            table.SchemaId,
            table.Schema.SchemaName,
            table.Schema.ConnectionId,
            table.Schema.Connection.ConnectionName,
            table.Schema.Connection.Environment.Code,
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
            table.IsLookup);
    }

    private async Task<WabSchema?> ResolveSchemaAsync(
        Guid? schemaId,
        string? createdBy,
        CancellationToken cancellationToken)
    {
        if (schemaId.HasValue && schemaId.Value != Guid.Empty)
            return await repository.GetSchemaWithConnectionAsync(schemaId.Value, cancellationToken);

        if (schemaService is not null)
        {
            var ensured = await schemaService.EnsurePublicSchemaAsync(createdBy, cancellationToken);
            if (ensured is { IsSuccess: true })
            {
                var loaded = await repository.GetSchemaWithConnectionAsync(ensured.Value.Id, cancellationToken);
                if (loaded is not null)
                    return loaded;
            }
        }

        return await repository.GetSchemaByNameWithConnectionAsync("public", cancellationToken);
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
                table.Schema.Connection,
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
}
