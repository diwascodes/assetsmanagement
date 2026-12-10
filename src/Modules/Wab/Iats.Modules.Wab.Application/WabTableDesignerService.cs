using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Wab.Application;

public sealed class WabTableDesignerService(
    IWabTableDesignerRepository repository,
    IPhysicalSchemaExecutor physicalSchemaExecutor) : IWabTableDesignerService
{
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
                t.UpdatedAt ?? t.CreatedAt))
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
            limit: 25,
            connection,
            cancellationToken) ?? [];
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

        var schema = await repository.GetSchemaWithConnectionAsync(request.SchemaId, cancellationToken);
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
            createdBy: createdBy);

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

        var targetSchema = await repository.GetSchemaWithConnectionAsync(request.SchemaId, cancellationToken);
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
            updatedBy: updatedBy);

        var newColumns = new List<WabColumn>(request.Columns.Count);
        for (var i = 0; i < request.Columns.Count; i++)
        {
            var c = request.Columns[i];
            var meta = typesByName[c.DataTypeName.Trim()];
            var isFk = c.IsForeignKey || !string.IsNullOrWhiteSpace(c.FkReference);
            var identityMode = string.IsNullOrWhiteSpace(c.IdentityMode) ? WabIdentityModes.None : c.IdentityMode.Trim().ToUpperInvariant();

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
                createdBy: updatedBy));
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
                c.IsEncrypted);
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
            validation);
    }
}
