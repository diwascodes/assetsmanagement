using System.Globalization;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;
using Iats.SharedKernel;
using Microsoft.Extensions.Configuration;
using Npgsql;
using NpgsqlTypes;

namespace Iats.Modules.Wab.Infrastructure;

public sealed class NpgsqlPhysicalSchemaExecutor(IConfiguration configuration)
    : IPhysicalSchemaExecutor, IWabDefaultConnectionProvider
{
    public const string DefaultSecretRef = "ConnectionStrings:Default";

    public WabDefaultConnectionMetadata? GetDefaultDevConnectionMetadata()
    {
        var raw = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new NpgsqlConnectionStringBuilder(raw);
        return new WabDefaultConnectionMetadata(
            "pg_core_dev",
            string.IsNullOrWhiteSpace(builder.Host) ? "localhost" : builder.Host,
            builder.Port > 0 ? builder.Port : 5432,
            string.IsNullOrWhiteSpace(builder.Database) ? "iats" : builder.Database,
            string.IsNullOrWhiteSpace(builder.Username) ? "postgres" : builder.Username,
            DefaultSecretRef);
    }

    public async Task<Result> CreateSchemaIfNotExistsAsync(
        WabDatabaseConnection connection,
        string schemaName,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var validationError))
            return Result.Failure(Error.Validation("wab.schema.invalid_name", validationError!));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot execute physical DDL on '{connection.ConnectionName}': no credential secret is configured for '{connection.PasswordSecretRef ?? "(none)"}'. Uncheck physical creation to save metadata only."));
        }

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var tx = await conn.BeginTransactionAsync(cancellationToken);

            var quotedSchema = $"\"{schemaName.Trim().Replace("\"", "\"\"")}\"";
            await using var cmd = new NpgsqlCommand($"CREATE SCHEMA IF NOT EXISTS {quotedSchema};", conn, tx);
            await cmd.ExecuteNonQueryAsync(cancellationToken);

            await tx.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error(
                "wab.ddl.execution_failed",
                $"PostgreSQL CREATE SCHEMA failed on '{connection.ConnectionName}': {ex.Message}"));
        }
    }

    public async Task<Result> ExecuteDdlAsync(
        WabDatabaseConnection? connection,
        string ddlSql,
        string? ensureSchemaName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ddlSql))
            return Result.Failure(Error.Validation("wab.ddl.empty", "DDL SQL cannot be empty."));

        var connLabel = connection?.ConnectionName ?? "Default";
        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot execute physical DDL on '{connLabel}': no credential secret is configured for '{connection?.PasswordSecretRef ?? "(none)"}'."));
        }

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var tx = await conn.BeginTransactionAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(ensureSchemaName)
                && !string.Equals(ensureSchemaName.Trim(), "public", StringComparison.OrdinalIgnoreCase)
                && WabIdentifierRules.IsValidSchemaName(ensureSchemaName, out _))
            {
                var quotedSchema = $"\"{ensureSchemaName.Trim().Replace("\"", "\"\"")}\"";
                await using var schemaCmd = new NpgsqlCommand($"CREATE SCHEMA IF NOT EXISTS {quotedSchema};", conn, tx);
                await schemaCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await using var ddlCmd = new NpgsqlCommand(ddlSql, conn, tx);
            await ddlCmd.ExecuteNonQueryAsync(cancellationToken);

            await tx.CommitAsync(cancellationToken);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error(
                "wab.ddl.execution_failed",
                $"PostgreSQL DDL execution failed on '{connLabel}': {ex.Message}"));
        }
    }

    public async Task<IReadOnlyList<WabReferenceTableOptionDto>> GetPhysicalReferenceTablesAsync(
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default)
    {
        var connectionString = connection is not null
            ? ResolveConnectionString(connection)
            : configuration.GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(connectionString))
            return [];

        const string sql = """
            SELECT
                n.nspname AS schema_name,
                c.relname AS table_name,
                a.attname AS column_name,
                UPPER(pg_catalog.format_type(a.atttypid, a.atttypmod)) AS data_type,
                bool_or(con.contype = 'p') AS is_primary_key,
                bool_or(con.contype = 'u') AS is_unique
            FROM pg_catalog.pg_constraint con
            JOIN pg_catalog.pg_class c ON c.oid = con.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_catalog.pg_attribute a ON a.attrelid = c.oid AND a.attnum = ANY(con.conkey)
            WHERE con.contype IN ('p', 'u')
              AND array_length(con.conkey, 1) = 1
              AND c.relkind IN ('r', 'p')
              AND n.nspname NOT IN ('pg_catalog', 'information_schema', 'wab_meta')
              AND n.nspname NOT LIKE 'pg_%'
              AND NOT a.attisdropped
            GROUP BY n.nspname, c.relname, a.attname, a.atttypid, a.atttypmod, a.attnum
            ORDER BY n.nspname, c.relname, bool_or(con.contype = 'p') DESC, a.attnum;
            """;

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

            var grouped = new Dictionary<string, (string Schema, string Table, List<WabReferenceColumnOptionDto> Cols)>(
                StringComparer.OrdinalIgnoreCase);

            while (await reader.ReadAsync(cancellationToken))
            {
                var schemaName = reader.GetString(0);
                var tableName = reader.GetString(1);
                var columnName = reader.GetString(2);
                var dataType = reader.GetString(3);
                var isPk = reader.GetBoolean(4);
                var isUnique = reader.GetBoolean(5);

                var qualified = $"{schemaName}.{tableName}";
                if (!grouped.TryGetValue(qualified, out var entry))
                {
                    entry = (schemaName, tableName, []);
                    grouped[qualified] = entry;
                }

                entry.Cols.Add(new WabReferenceColumnOptionDto(columnName, dataType, isPk, isUnique));
            }

            return grouped.Values
                .Select(g => new WabReferenceTableOptionDto(
                    Guid.Empty,
                    g.Schema,
                    g.Table,
                    $"DB table ({g.Schema})",
                    $"{g.Schema}.{g.Table}",
                    g.Cols))
                .ToList();
        }
        catch
        {
            // Physical database may not be reachable during design-time/offline scenarios.
            return [];
        }
    }

    public Task<IReadOnlyList<WabReferenceSampleRowDto>> GetReferenceSampleRowsAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        int limit = 25,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default) =>
        GetFilteredReferenceRowsAsync(
            schemaName,
            tableName,
            keyColumnName,
            filterColumnName: null,
            filterValue: null,
            limit,
            connection,
            cancellationToken);

    public async Task<IReadOnlyList<WabReferenceSampleRowDto>> GetFilteredReferenceRowsAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        string? filterColumnName,
        string? filterValue,
        int limit = 200,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out _) ||
            !WabIdentifierRules.IsValidIdentifier(keyColumnName, "Column name", out _))
        {
            return [];
        }

        var hasFilter = !string.IsNullOrWhiteSpace(filterColumnName);
        if (hasFilter)
        {
            if (!WabIdentifierRules.IsValidIdentifier(filterColumnName!, "Filter column name", out _))
                return [];
            if (string.IsNullOrWhiteSpace(filterValue))
                return [];
        }

        var connectionString = connection is not null
            ? ResolveConnectionString(connection)
            : configuration.GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(connectionString))
            return [];

        var safeSchema = schemaName.Trim();
        var safeTable = tableName.Trim();
        var safeKeyCol = keyColumnName.Trim();
        var safeFilterCol = hasFilter ? filterColumnName!.Trim() : null;
        var safeLimit = Math.Clamp(limit, 1, 500);

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);

            // Verify table + key column (+ optional filter column) exist and pick a friendly display column if available.
            const string colSql = """
                SELECT a.attname
                FROM pg_catalog.pg_attribute a
                JOIN pg_catalog.pg_class c ON c.oid = a.attrelid
                JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = @schema
                  AND c.relname = @table
                  AND c.relkind IN ('r', 'p')
                  AND a.attnum > 0
                  AND NOT a.attisdropped
                ORDER BY a.attnum;
                """;

            var cols = new List<string>();
            await using (var colCmd = new NpgsqlCommand(colSql, conn))
            {
                colCmd.Parameters.AddWithValue("schema", safeSchema);
                colCmd.Parameters.AddWithValue("table", safeTable);
                await using var rdr = await colCmd.ExecuteReaderAsync(cancellationToken);
                while (await rdr.ReadAsync(cancellationToken))
                    cols.Add(rdr.GetString(0));
            }

            if (!cols.Contains(safeKeyCol, StringComparer.Ordinal))
                return [];

            string? matchedFilterCol = null;
            if (hasFilter)
            {
                matchedFilterCol = cols.FirstOrDefault(c => string.Equals(c, safeFilterCol, StringComparison.OrdinalIgnoreCase));
                if (matchedFilterCol is null)
                    return [];
            }

            string? labelCol = cols.FirstOrDefault(c =>
                !string.Equals(c, safeKeyCol, StringComparison.Ordinal) &&
                !string.Equals(c, matchedFilterCol, StringComparison.Ordinal) &&
                (c.Contains("name", StringComparison.OrdinalIgnoreCase) ||
                 c.Contains("title", StringComparison.OrdinalIgnoreCase) ||
                 c.Contains("label", StringComparison.OrdinalIgnoreCase) ||
                 c.Contains("code", StringComparison.OrdinalIgnoreCase) ||
                 c.Contains("email", StringComparison.OrdinalIgnoreCase) ||
                 c.Contains("description", StringComparison.OrdinalIgnoreCase)))
                ?? cols.FirstOrDefault(c =>
                    !string.Equals(c, safeKeyCol, StringComparison.Ordinal) &&
                    !string.Equals(c, matchedFilterCol, StringComparison.Ordinal))
                ?? cols.FirstOrDefault(c => !string.Equals(c, safeKeyCol, StringComparison.Ordinal));

            var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(safeSchema);
            var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(safeTable);
            var quotedKey = WabPostgreSqlDdlGenerator.QuoteIdent(safeKeyCol);

            var whereClause = matchedFilterCol is not null
                ? $" WHERE {WabPostgreSqlDdlGenerator.QuoteIdent(matchedFilterCol)}::text = @filterVal"
                : string.Empty;

            var selectSql = labelCol is not null
                ? $"SELECT {quotedKey}::text, COALESCE({WabPostgreSqlDdlGenerator.QuoteIdent(labelCol)}::text, '') FROM {quotedSchema}.{quotedTable}{whereClause} ORDER BY {quotedKey} LIMIT {safeLimit};"
                : $"SELECT {quotedKey}::text, '' FROM {quotedSchema}.{quotedTable}{whereClause} ORDER BY {quotedKey} LIMIT {safeLimit};";

            var rows = new List<WabReferenceSampleRowDto>();
            await using var dataCmd = new NpgsqlCommand(selectSql, conn);
            if (matchedFilterCol is not null)
                dataCmd.Parameters.AddWithValue("filterVal", filterValue!.Trim());

            await using var dataRdr = await dataCmd.ExecuteReaderAsync(cancellationToken);
            while (await dataRdr.ReadAsync(cancellationToken))
            {
                var keyVal = dataRdr.IsDBNull(0) ? string.Empty : dataRdr.GetString(0);
                var rawLabel = dataRdr.IsDBNull(1) ? string.Empty : dataRdr.GetString(1);
                var label = string.IsNullOrWhiteSpace(rawLabel) ? keyVal : $"{rawLabel} ({keyVal})";
                rows.Add(new WabReferenceSampleRowDto(keyVal, label));
            }

            return rows;
        }
        catch
        {
            return [];
        }
    }

    public async Task<bool?> HasMatchingReferenceRowAsync(
        string schemaName,
        string tableName,
        string keyColumnName,
        string keyValue,
        string filterColumnName,
        string filterValue,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out _) ||
            !WabIdentifierRules.IsValidIdentifier(keyColumnName, "Column name", out _) ||
            !WabIdentifierRules.IsValidIdentifier(filterColumnName, "Filter column name", out _))
        {
            return null;
        }

        var connectionString = connection is not null
            ? ResolveConnectionString(connection)
            : configuration.GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(connectionString))
            return null;

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);

            var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName.Trim());
            var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName.Trim());
            var quotedKey = WabPostgreSqlDdlGenerator.QuoteIdent(keyColumnName.Trim());
            var quotedFilter = WabPostgreSqlDdlGenerator.QuoteIdent(filterColumnName.Trim());

            var sql = $"SELECT 1 FROM {quotedSchema}.{quotedTable} WHERE {quotedKey}::text = @keyVal AND {quotedFilter}::text = @filterVal LIMIT 1;";
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("keyVal", keyValue.Trim());
            cmd.Parameters.AddWithValue("filterVal", filterValue.Trim());

            var scalar = await cmd.ExecuteScalarAsync(cancellationToken);
            return scalar is not null && scalar != DBNull.Value;
        }
        catch
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<WabPhysicalForeignKeyDto>> GetPhysicalForeignKeyLinksAsync(
        string schemaName,
        string tableName,
        WabDatabaseConnection? connection = null,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out _))
        {
            return [];
        }

        var connectionString = connection is not null
            ? ResolveConnectionString(connection)
            : configuration.GetConnectionString("Default");

        if (string.IsNullOrWhiteSpace(connectionString))
            return [];

        const string sql = """
            SELECT
                src_a.attname AS column_name,
                ref_n.nspname AS referenced_schema,
                ref_c.relname AS referenced_table,
                ref_a.attname AS referenced_column
            FROM pg_catalog.pg_constraint con
            JOIN pg_catalog.pg_class src_c ON src_c.oid = con.conrelid
            JOIN pg_catalog.pg_namespace src_n ON src_n.oid = src_c.relnamespace
            JOIN pg_catalog.pg_attribute src_a ON src_a.attrelid = src_c.oid AND src_a.attnum = con.conkey[1]
            JOIN pg_catalog.pg_class ref_c ON ref_c.oid = con.confrelid
            JOIN pg_catalog.pg_namespace ref_n ON ref_n.oid = ref_c.relnamespace
            JOIN pg_catalog.pg_attribute ref_a ON ref_a.attrelid = ref_c.oid AND ref_a.attnum = con.confkey[1]
            WHERE con.contype = 'f'
              AND array_length(con.conkey, 1) = 1
              AND array_length(con.confkey, 1) = 1
              AND src_n.nspname = @schema
              AND src_c.relname = @table
              AND NOT src_a.attisdropped
              AND NOT ref_a.attisdropped;
            """;

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("schema", schemaName.Trim());
            cmd.Parameters.AddWithValue("table", tableName.Trim());

            var links = new List<WabPhysicalForeignKeyDto>();
            await using var rdr = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await rdr.ReadAsync(cancellationToken))
            {
                links.Add(new WabPhysicalForeignKeyDto(
                    rdr.GetString(0),
                    rdr.GetString(1),
                    rdr.GetString(2),
                    rdr.GetString(3)));
            }

            return links;
        }
        catch
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<string>?> GetExistingTableColumnsAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out _) ||
            !WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out _))
        {
            return null;
        }

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
            return null;

        const string sql = """
            SELECT a.attname
            FROM pg_catalog.pg_class c
            JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
            LEFT JOIN pg_catalog.pg_attribute a
              ON a.attrelid = c.oid
             AND a.attnum > 0
             AND NOT a.attisdropped
            WHERE n.nspname = @schema
              AND c.relname = @table
              AND c.relkind IN ('r', 'p')
            ORDER BY a.attnum;
            """;

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);

            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("schema", schemaName.Trim());
            cmd.Parameters.AddWithValue("table", tableName.Trim());

            await using var rdr = await cmd.ExecuteReaderAsync(cancellationToken);
            if (!await rdr.ReadAsync(cancellationToken))
                return null;

            var cols = new List<string>();
            do
            {
                if (!rdr.IsDBNull(0))
                    cols.Add(rdr.GetString(0));
            } while (await rdr.ReadAsync(cancellationToken));

            return cols;
        }
        catch
        {
            return null;
        }
    }

    public async Task<Result<IReadOnlyDictionary<string, string?>>> InsertTableRecordAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        IReadOnlyList<(WabColumnDto Column, string? RawValue)> values,
        IReadOnlyList<string> returnColumns,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var schemaErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.schema.invalid_name", schemaErr!));

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.table.invalid_name", tblErr!));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot insert record on '{connection?.ConnectionName ?? "Default"}': no credential secret is configured."));
        }

        var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName);
        var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName);

        var colClauses = new List<string>(values.Count);
        var paramNames = new List<string>(values.Count);
        var parameters = new List<NpgsqlParameter>(values.Count);

        for (var i = 0; i < values.Count; i++)
        {
            var (col, rawVal) = values[i];
            if (!WabIdentifierRules.IsValidIdentifier(col.ColumnName, "Column name", out var colErr))
                return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.column.invalid_name", colErr!));

            if (!TryCreateTypedParameter($"@p{i}", col, rawVal, out var param, out var convErr))
                return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.record.invalid_value", convErr!));

            colClauses.Add(WabPostgreSqlDdlGenerator.QuoteIdent(col.ColumnName));
            paramNames.Add($"@p{i}");
            parameters.Add(param!);
        }

        var validReturnCols = returnColumns
            .Where(c => WabIdentifierRules.IsValidIdentifier(c, "Column name", out _))
            .ToList();

        var returningClause = validReturnCols.Count > 0
            ? $" RETURNING {string.Join(", ", validReturnCols.Select(c => $"{WabPostgreSqlDdlGenerator.QuoteIdent(c)}::text"))}"
            : string.Empty;

        var sql = colClauses.Count > 0
            ? $"INSERT INTO {quotedSchema}.{quotedTable} ({string.Join(", ", colClauses)}) VALUES ({string.Join(", ", paramNames)}){returningClause};"
            : $"INSERT INTO {quotedSchema}.{quotedTable} DEFAULT VALUES{returningClause};";

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            foreach (var p in parameters)
                cmd.Parameters.Add(p);

            var savedRow = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            if (validReturnCols.Count > 0)
            {
                await using var rdr = await cmd.ExecuteReaderAsync(cancellationToken);
                if (await rdr.ReadAsync(cancellationToken))
                {
                    for (var i = 0; i < validReturnCols.Count; i++)
                        savedRow[validReturnCols[i]] = rdr.IsDBNull(i) ? null : rdr.GetString(i);
                }
            }
            else
            {
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }

            return Result.Success<IReadOnlyDictionary<string, string?>>(savedRow);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyDictionary<string, string?>>(new Error(
                "wab.record.insert_failed",
                $"Failed to save record in '{schemaName}.{tableName}': {ex.Message}"));
        }
    }

    public async Task<Result<IReadOnlyDictionary<string, string?>>> UpdateTableRecordAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        WabColumnDto keyColumn,
        string rawKeyValue,
        IReadOnlyList<(WabColumnDto Column, string? RawValue)> values,
        IReadOnlyList<string> returnColumns,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var schemaErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.schema.invalid_name", schemaErr!));

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.table.invalid_name", tblErr!));

        if (!WabIdentifierRules.IsValidIdentifier(keyColumn.ColumnName, "Primary key column", out var pkErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.column.invalid_name", pkErr!));

        if (values.Count == 0)
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.record.no_values", "No column values provided for update."));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot update record on '{connection?.ConnectionName ?? "Default"}': no credential secret is configured."));
        }

        if (!TryCreateTypedParameter("@pk", keyColumn, rawKeyValue, out var pkParam, out var pkConvErr))
            return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.record.invalid_key", pkConvErr!));

        var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName);
        var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName);
        var quotedPk = WabPostgreSqlDdlGenerator.QuoteIdent(keyColumn.ColumnName);

        var setClauses = new List<string>(values.Count);
        var parameters = new List<NpgsqlParameter>(values.Count + 1) { pkParam! };

        for (var i = 0; i < values.Count; i++)
        {
            var (col, rawVal) = values[i];
            if (!WabIdentifierRules.IsValidIdentifier(col.ColumnName, "Column name", out var colErr))
                return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.column.invalid_name", colErr!));

            if (!TryCreateTypedParameter($"@p{i}", col, rawVal, out var param, out var convErr))
                return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.Validation("wab.record.invalid_value", convErr!));

            setClauses.Add($"{WabPostgreSqlDdlGenerator.QuoteIdent(col.ColumnName)} = @p{i}");
            parameters.Add(param!);
        }

        var validReturnCols = returnColumns
            .Where(c => WabIdentifierRules.IsValidIdentifier(c, "Column name", out _))
            .ToList();

        var returningClause = validReturnCols.Count > 0
            ? $" RETURNING {string.Join(", ", validReturnCols.Select(c => $"{WabPostgreSqlDdlGenerator.QuoteIdent(c)}::text"))}"
            : string.Empty;

        var sql = $"UPDATE {quotedSchema}.{quotedTable} SET {string.Join(", ", setClauses)} WHERE {quotedPk} = @pk{returningClause};";

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            foreach (var p in parameters)
                cmd.Parameters.Add(p);

            var savedRow = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            if (validReturnCols.Count > 0)
            {
                await using var rdr = await cmd.ExecuteReaderAsync(cancellationToken);
                if (!await rdr.ReadAsync(cancellationToken))
                {
                    return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.NotFound(
                        "wab.record.not_found",
                        $"Record with key '{rawKeyValue}' was not found in '{schemaName}.{tableName}'."));
                }

                for (var i = 0; i < validReturnCols.Count; i++)
                    savedRow[validReturnCols[i]] = rdr.IsDBNull(i) ? null : rdr.GetString(i);
            }
            else
            {
                var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
                if (affected == 0)
                {
                    return Result.Failure<IReadOnlyDictionary<string, string?>>(Error.NotFound(
                        "wab.record.not_found",
                        $"Record with key '{rawKeyValue}' was not found in '{schemaName}.{tableName}'."));
                }
            }

            return Result.Success<IReadOnlyDictionary<string, string?>>(savedRow);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyDictionary<string, string?>>(new Error(
                "wab.record.update_failed",
                $"Failed to update record in '{schemaName}.{tableName}': {ex.Message}"));
        }
    }

    public Task<Result<WabTableRecordsDto>> GetTableRecordsAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        string? orderByColumn = null,
        int limit = 50,
        CancellationToken cancellationToken = default) =>
        QueryTableRecordsCoreAsync(
            connection,
            schemaName,
            tableName,
            columns,
            filters: [],
            orderByColumn,
            limit,
            cancellationToken);

    public async Task<Result<long>> GetTableRecordCountAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var schemaErr))
            return Result.Failure<long>(Error.Validation("wab.schema.invalid_name", schemaErr!));

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            return Result.Failure<long>(Error.Validation("wab.table.invalid_name", tblErr!));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure<long>(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot count records on '{connection?.ConnectionName ?? "Default"}': no credential secret is configured."));
        }

        var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName);
        var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName);
        var sql = $"SELECT COUNT(*)::bigint FROM {quotedSchema}.{quotedTable};";

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            var scalar = await cmd.ExecuteScalarAsync(cancellationToken);
            var count = scalar is null or DBNull ? 0L : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<long>(new Error(
                "wab.record.count_failed",
                $"Could not count records in '{schemaName}.{tableName}': {ex.Message}"));
        }
    }

    public Task<Result<WabTableRecordsDto>> GetFilteredTableRecordsAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        WabColumnDto filterColumn,
        string filterValue,
        string? orderByColumn = null,
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        QueryTableRecordsCoreAsync(
            connection,
            schemaName,
            tableName,
            columns,
            filters: [(filterColumn, filterValue)],
            orderByColumn,
            limit,
            cancellationToken);

    public Task<Result<WabTableRecordsDto>> GetMultiFilteredTableRecordsAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        IReadOnlyList<(WabColumnDto Column, string Value)> filters,
        string? orderByColumn = null,
        int limit = 100,
        CancellationToken cancellationToken = default) =>
        QueryTableRecordsCoreAsync(
            connection,
            schemaName,
            tableName,
            columns,
            filters,
            orderByColumn,
            limit,
            cancellationToken);

    public async Task<Result> DeleteTableRecordAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        WabColumnDto keyColumn,
        string rawKeyValue,
        CancellationToken cancellationToken = default)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var schemaErr))
            return Result.Failure(Error.Validation("wab.schema.invalid_name", schemaErr!));

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            return Result.Failure(Error.Validation("wab.table.invalid_name", tblErr!));

        if (!WabIdentifierRules.IsValidIdentifier(keyColumn.ColumnName, "Primary key column", out var pkErr))
            return Result.Failure(Error.Validation("wab.column.invalid_name", pkErr!));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot delete record on '{connection?.ConnectionName ?? "Default"}': no credential secret is configured."));
        }

        if (!TryCreateTypedParameter("@pk", keyColumn, rawKeyValue, out var pkParam, out var pkConvErr))
            return Result.Failure(Error.Validation("wab.record.invalid_key", pkConvErr!));

        var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName);
        var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName);
        var quotedPk = WabPostgreSqlDdlGenerator.QuoteIdent(keyColumn.ColumnName);
        var sql = $"DELETE FROM {quotedSchema}.{quotedTable} WHERE {quotedPk} = @pk;";

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.Add(pkParam!);

            var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return Result.Failure(Error.NotFound(
                    "wab.record.not_found",
                    $"Record with key '{rawKeyValue}' was not found in '{schemaName}.{tableName}'."));
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error(
                "wab.record.delete_failed",
                $"Failed to delete record from '{schemaName}.{tableName}': {ex.Message}"));
        }
    }

    private async Task<Result<WabTableRecordsDto>> QueryTableRecordsCoreAsync(
        WabDatabaseConnection? connection,
        string schemaName,
        string tableName,
        IReadOnlyList<string> columns,
        IReadOnlyList<(WabColumnDto Column, string Value)> filters,
        string? orderByColumn,
        int limit,
        CancellationToken cancellationToken)
    {
        if (!WabIdentifierRules.IsValidSchemaName(schemaName, out var schemaErr))
            return Result.Failure<WabTableRecordsDto>(Error.Validation("wab.schema.invalid_name", schemaErr!));

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            return Result.Failure<WabTableRecordsDto>(Error.Validation("wab.table.invalid_name", tblErr!));

        var validCols = columns
            .Where(c => WabIdentifierRules.IsValidIdentifier(c, "Column name", out _))
            .ToList();

        if (validCols.Count == 0)
            return Result.Success(new WabTableRecordsDto([], []));

        var connectionString = ResolveConnectionString(connection);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return Result.Failure<WabTableRecordsDto>(Error.Validation(
                "wab.connection.secret_missing",
                $"Cannot query records on '{connection?.ConnectionName ?? "Default"}': no credential secret is configured."));
        }

        var filterParams = new List<NpgsqlParameter>(filters.Count);
        var filterClauses = new List<string>(filters.Count);
        for (var i = 0; i < filters.Count; i++)
        {
            var (fCol, fVal) = filters[i];
            if (!WabIdentifierRules.IsValidIdentifier(fCol.ColumnName, "Filter column", out var fErr))
                return Result.Failure<WabTableRecordsDto>(Error.Validation("wab.column.invalid_name", fErr!));

            if (!TryCreateTypedParameter($"@filterVal{i}", fCol, fVal, out var fParam, out var fConvErr))
                return Result.Failure<WabTableRecordsDto>(Error.Validation("wab.record.invalid_filter", fConvErr!));

            filterClauses.Add($"{WabPostgreSqlDdlGenerator.QuoteIdent(fCol.ColumnName)} = @filterVal{i}");
            filterParams.Add(fParam!);
        }

        var whereClause = filterClauses.Count > 0
            ? $" WHERE {string.Join(" AND ", filterClauses)}"
            : string.Empty;

        var quotedSchema = WabPostgreSqlDdlGenerator.QuoteIdent(schemaName);
        var quotedTable = WabPostgreSqlDdlGenerator.QuoteIdent(tableName);
        var selectCols = string.Join(", ", validCols.Select(c => $"{WabPostgreSqlDdlGenerator.QuoteIdent(c)}::text"));
        var orderClause = !string.IsNullOrWhiteSpace(orderByColumn) && validCols.Contains(orderByColumn, StringComparer.OrdinalIgnoreCase)
            ? $" ORDER BY {WabPostgreSqlDdlGenerator.QuoteIdent(orderByColumn)} DESC"
            : string.Empty;
        var safeLimit = Math.Clamp(limit, 1, 200);

        var sql = $"SELECT {selectCols} FROM {quotedSchema}.{quotedTable}{whereClause}{orderClause} LIMIT {safeLimit};";

        try
        {
            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand(sql, conn);
            foreach (var fp in filterParams)
                cmd.Parameters.Add(fp);

            await using var rdr = await cmd.ExecuteReaderAsync(cancellationToken);

            var rows = new List<IReadOnlyDictionary<string, string?>>();
            while (await rdr.ReadAsync(cancellationToken))
            {
                var row = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < validCols.Count; i++)
                    row[validCols[i]] = rdr.IsDBNull(i) ? null : rdr.GetString(i);

                rows.Add(row);
            }

            return Result.Success(new WabTableRecordsDto(validCols, rows));
        }
        catch (Exception ex)
        {
            return Result.Failure<WabTableRecordsDto>(new Error(
                "wab.record.query_failed",
                $"Could not load records from '{schemaName}.{tableName}': {ex.Message}"));
        }
    }

    private static bool TryCreateTypedParameter(
        string paramName,
        WabColumnDto col,
        string? rawValue,
        out NpgsqlParameter? parameter,
        out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            parameter = new NpgsqlParameter(paramName, DBNull.Value);
            return true;
        }

        var trimmed = rawValue.Trim();
        var dt = col.DataTypeName.Trim().ToUpperInvariant();

        switch (dt)
        {
            case "SMALLINT":
                if (!short.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var sVal))
                {
                    error = $"{col.DisplayName} must be a valid 16-bit integer.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Smallint) { Value = sVal };
                return true;

            case "INTEGER":
                if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iVal))
                {
                    error = $"{col.DisplayName} must be a valid integer.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Integer) { Value = iVal };
                return true;

            case "BIGINT":
                if (!long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lVal))
                {
                    error = $"{col.DisplayName} must be a valid 64-bit integer.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Bigint) { Value = lVal };
                return true;

            case "NUMERIC":
            case "DECIMAL":
                if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out var decVal))
                {
                    error = $"{col.DisplayName} must be a valid decimal number.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Numeric) { Value = decVal };
                return true;

            case "REAL":
                if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var fVal))
                {
                    error = $"{col.DisplayName} must be a valid floating-point number.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Real) { Value = fVal };
                return true;

            case "DOUBLE PRECISION":
                if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var dVal))
                {
                    error = $"{col.DisplayName} must be a valid double-precision number.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Double) { Value = dVal };
                return true;

            case "BOOLEAN":
                if (bool.TryParse(trimmed, out var bVal))
                {
                    parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Boolean) { Value = bVal };
                    return true;
                }
                if (trimmed is "1" or "on" or "yes")
                {
                    parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Boolean) { Value = true };
                    return true;
                }
                if (trimmed is "0" or "off" or "no")
                {
                    parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Boolean) { Value = false };
                    return true;
                }
                error = $"{col.DisplayName} must be true or false.";
                parameter = null;
                return false;

            case "UUID":
                if (!Guid.TryParse(trimmed, out var guidVal))
                {
                    error = $"{col.DisplayName} must be a valid UUID.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Uuid) { Value = guidVal };
                return true;

            case "DATE":
                if (!DateOnly.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateVal))
                {
                    error = $"{col.DisplayName} must be a valid date.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Date) { Value = dateVal };
                return true;

            case "TIME":
                if (!TimeOnly.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeVal))
                {
                    error = $"{col.DisplayName} must be a valid time.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Time) { Value = timeVal };
                return true;

            case "TIMESTAMP":
                if (!DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var tsVal))
                {
                    error = $"{col.DisplayName} must be a valid timestamp.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Timestamp) { Value = DateTime.SpecifyKind(tsVal, DateTimeKind.Unspecified) };
                return true;

            case "TIMESTAMPTZ":
                if (!DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dtoVal))
                {
                    error = $"{col.DisplayName} must be a valid timestamp with time zone.";
                    parameter = null;
                    return false;
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.TimestampTz) { Value = dtoVal.ToUniversalTime() };
                return true;

            case "JSON":
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Json) { Value = trimmed };
                return true;

            case "JSONB":
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Jsonb) { Value = trimmed };
                return true;

            case "TEXT[]":
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Array | NpgsqlDbType.Text)
                {
                    Value = trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                };
                return true;

            case "INTEGER[]":
                var intItems = new List<int>();
                foreach (var part in trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    {
                        error = $"{col.DisplayName} must be a comma-separated list of integers.";
                        parameter = null;
                        return false;
                    }
                    intItems.Add(parsed);
                }
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Array | NpgsqlDbType.Integer)
                {
                    Value = intItems.ToArray()
                };
                return true;

            default:
                parameter = new NpgsqlParameter(paramName, NpgsqlDbType.Text) { Value = trimmed };
                return true;
        }
    }

    private string? ResolveConnectionString(WabDatabaseConnection? connection)
    {
        if (connection is null)
            return configuration.GetConnectionString("Default");

        if (string.Equals(connection.PasswordSecretRef, DefaultSecretRef, StringComparison.OrdinalIgnoreCase))
        {
            var baseConnStr = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(baseConnStr))
                return null;

            var builder = new NpgsqlConnectionStringBuilder(baseConnStr)
            {
                Host = connection.Host,
                Port = connection.Port,
                Database = connection.DatabaseName,
                Username = connection.Username
            };
            return builder.ConnectionString;
        }

        if (!string.IsNullOrWhiteSpace(connection.PasswordSecretRef))
        {
            var fromConfig = configuration[connection.PasswordSecretRef];
            if (!string.IsNullOrWhiteSpace(fromConfig))
            {
                var builder = new NpgsqlConnectionStringBuilder
                {
                    Host = connection.Host,
                    Port = connection.Port,
                    Database = connection.DatabaseName,
                    Username = connection.Username,
                    Password = fromConfig
                };
                return builder.ConnectionString;
            }
        }

        return null;
    }
}
