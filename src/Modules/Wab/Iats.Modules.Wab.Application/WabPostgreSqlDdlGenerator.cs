using System.Text;
using System.Text.RegularExpressions;
using Iats.Modules.Wab.Domain;

namespace Iats.Modules.Wab.Application;

/// <summary>
/// Server-side PostgreSQL DDL generator and business rule validator (BR-001 to BR-005),
/// synchronized with the WAB Studio wireframe (<c>ddl.js</c>).
/// </summary>
public static partial class WabPostgreSqlDdlGenerator
{
    [GeneratedRegex("^[a-z_][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeLowerIdentRegex();

    [GeneratedRegex(@"^([a-z][a-z0-9_]{0,62}\.)?[a-z][a-z0-9_]{0,62}\([a-z][a-z0-9_]{0,62}\)(\s+ON\s+(DELETE|UPDATE)\s+(RESTRICT|CASCADE|SET NULL|SET DEFAULT|NO ACTION))*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FkReferenceRegex();

    public static string QuoteIdent(string? ident)
    {
        if (string.IsNullOrWhiteSpace(ident))
            return "\"\"";

        var trimmed = ident.Trim();
        return SafeLowerIdentRegex().IsMatch(trimmed)
            ? trimmed
            : $"\"{trimmed.Replace("\"", "\"\"")}\"";
    }

    public static string FormatColumnType(string dataTypeName, int? length, int? precision, int? scale)
    {
        var type = string.IsNullOrWhiteSpace(dataTypeName) ? "VARCHAR" : dataTypeName.Trim().ToUpperInvariant();

        if ((type is "VARCHAR" or "CHAR") && length is > 0)
            return $"{type}({length.Value})";

        if ((type is "NUMERIC" or "DECIMAL") && precision is > 0)
            return scale.HasValue ? $"{type}({precision.Value}, {scale.Value})" : $"{type}({precision.Value})";

        return type;
    }

    public static WabValidationResultDto ValidateAndGenerateDdl(
        string schemaName,
        string connectionName,
        string tableName,
        string applicationModule,
        string? description,
        string status,
        string version,
        IReadOnlyList<(string ColumnName, string DataTypeName, WabDataType? DataTypeMeta, int? Length, int? Precision, int? Scale, bool IsPrimaryKey, bool IsForeignKey, string? FkReference, bool IsNullable, bool IsUnique, string? DefaultValue, string IdentityMode, bool IsActive)> columns,
        bool duplicateTableExists = false)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!WabIdentifierRules.IsValidIdentifier(tableName, "Table name", out var tblErr))
            errors.Add(tblErr!);

        if (string.IsNullOrWhiteSpace(schemaName))
            errors.Add("BR-001: Table must belong to a valid schema.");

        if (string.IsNullOrWhiteSpace(applicationModule))
            errors.Add("BR-001: Table must belong to a valid application module.");

        if (duplicateTableExists)
            errors.Add($"BR-005: Table \"{schemaName}.{tableName}\" already exists.");

        var activeCols = columns.Where(c => c.IsActive).ToList();
        if (activeCols.Count == 0)
            errors.Add("BR-002: Every table must have at least one active column.");

        var seenCols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hasPk = false;

        for (var i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (!WabIdentifierRules.IsValidIdentifier(col.ColumnName, $"Column #{i + 1}", out var colErr))
                errors.Add(colErr!);

            if (!string.IsNullOrWhiteSpace(col.ColumnName) && !seenCols.Add(col.ColumnName.Trim()))
                errors.Add($"BR-004: Duplicate column name \"{col.ColumnName.Trim()}\".");

            if (col.IsPrimaryKey && col.IsActive)
            {
                hasPk = true;
                if (col.IsNullable)
                    errors.Add($"Primary key column \"{col.ColumnName}\" cannot be nullable.");
            }

            if (col.DataTypeMeta is not null)
            {
                if (!col.DataTypeMeta.ValidateColumnModifiers(col.Length, col.Precision, col.Scale, col.IdentityMode, out var modErr))
                    errors.Add($"Column \"{col.ColumnName}\": {modErr}");
            }
            else
            {
                errors.Add($"Column \"{col.ColumnName}\" uses unsupported data type '{col.DataTypeName}'.");
            }

            if (col.IsForeignKey)
            {
                if (string.IsNullOrWhiteSpace(col.FkReference))
                {
                    errors.Add($"Foreign key column \"{col.ColumnName}\" must specify a target reference (e.g. schema.table(column)).");
                }
                else if (!FkReferenceRegex().IsMatch(col.FkReference.Trim()))
                {
                    errors.Add($"Foreign key reference \"{col.FkReference}\" on column \"{col.ColumnName}\" must follow 'schema.table(column)' format.");
                }
            }
        }

        if (!hasPk)
            errors.Add("BR-003: Table is missing a Primary Key.");

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length < 5)
            warnings.Add("FR-TBL-004: Consider adding a clear business description for this table.");

        var ddl = BuildDdl(schemaName, connectionName, tableName, description, status, version, activeCols);
        return new WabValidationResultDto(errors.Count == 0, errors, warnings, ddl);
    }

    private static string BuildDdl(
        string schemaName,
        string connectionName,
        string tableName,
        string? description,
        string status,
        string version,
        IReadOnlyList<(string ColumnName, string DataTypeName, WabDataType? DataTypeMeta, int? Length, int? Precision, int? Scale, bool IsPrimaryKey, bool IsForeignKey, string? FkReference, bool IsNullable, bool IsUnique, string? DefaultValue, string IdentityMode, bool IsActive)> activeCols)
    {
        var schemaQ = QuoteIdent(string.IsNullOrWhiteSpace(schemaName) ? "public" : schemaName);
        var tableQ = QuoteIdent(string.IsNullOrWhiteSpace(tableName) ? "untitled_table" : tableName);

        var sb = new StringBuilder();
        sb.AppendLine($"-- Auto-generated PostgreSQL DDL by WAB Studio ({version})");
        sb.AppendLine($"-- Target: {connectionName} | Schema: {schemaName} | Status: {status}");
        sb.AppendLine($"CREATE TABLE {schemaQ}.{tableQ} (");

        var colLines = activeCols
            .Select(col => $"    {FormatColumnDefinition(col)}")
            .ToList();

        var pkCols = activeCols
            .Where(c => c.IsPrimaryKey)
            .Select(c => QuoteIdent(c.ColumnName))
            .ToList();

        if (pkCols.Count > 0)
            colLines.Add($"    CONSTRAINT {QuoteIdent($"pk_{tableName.Trim()}")} PRIMARY KEY ({string.Join(", ", pkCols)})");

        sb.AppendLine(string.Join(",\n", colLines));
        sb.Append(");");

        if (!string.IsNullOrWhiteSpace(description))
        {
            var escaped = description.Trim().Replace("'", "''");
            sb.AppendLine();
            sb.AppendLine();
            sb.Append($"COMMENT ON TABLE {schemaQ}.{tableQ} IS '{escaped}';");
        }

        return sb.ToString();
    }

    public static (string Sql, int AddedColumnCount) BuildAlterAddMissingColumnsDdl(
        string schemaName,
        string tableName,
        string? description,
        IReadOnlyList<WabColumnDto> activeCols,
        IReadOnlyCollection<string> existingColumnNames)
    {
        var schemaQ = QuoteIdent(string.IsNullOrWhiteSpace(schemaName) ? "public" : schemaName);
        var tableQ = QuoteIdent(string.IsNullOrWhiteSpace(tableName) ? "untitled_table" : tableName);
        var existingSet = new HashSet<string>(existingColumnNames, StringComparer.OrdinalIgnoreCase);

        var missingCols = activeCols
            .Where(c => c.IsActive && !existingSet.Contains(c.ColumnName.Trim()))
            .ToList();

        if (missingCols.Count == 0)
            return (string.Empty, 0);

        var sb = new StringBuilder();
        sb.AppendLine($"-- Incremental PostgreSQL DDL for existing table {schemaName}.{tableName}");
        foreach (var col in missingCols)
        {
            var colDef = FormatColumnDefinition((
                col.ColumnName,
                col.DataTypeName,
                null,
                col.Length,
                col.Precision,
                col.Scale,
                col.IsPrimaryKey,
                col.IsForeignKey,
                col.FkReference,
                col.IsNullable,
                col.IsUnique,
                col.DefaultValue,
                col.IdentityMode,
                col.IsActive));

            sb.AppendLine($"ALTER TABLE {schemaQ}.{tableQ} ADD COLUMN IF NOT EXISTS {colDef};");
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            var escaped = description.Trim().Replace("'", "''");
            sb.Append($"COMMENT ON TABLE {schemaQ}.{tableQ} IS '{escaped}';");
        }

        return (sb.ToString().TrimEnd(), missingCols.Count);
    }

    private static string FormatColumnDefinition(
        (string ColumnName, string DataTypeName, WabDataType? DataTypeMeta, int? Length, int? Precision, int? Scale, bool IsPrimaryKey, bool IsForeignKey, string? FkReference, bool IsNullable, bool IsUnique, string? DefaultValue, string IdentityMode, bool IsActive) col)
    {
        var line = new StringBuilder();
        line.Append(QuoteIdent(col.ColumnName));
        line.Append(' ');
        line.Append(FormatColumnType(col.DataTypeName, col.Length, col.Precision, col.Scale));

        var identity = string.IsNullOrWhiteSpace(col.IdentityMode) ? WabIdentityModes.None : col.IdentityMode.Trim().ToUpperInvariant();
        if (identity is WabIdentityModes.Always or WabIdentityModes.ByDefault)
            line.Append($" GENERATED {identity} AS IDENTITY");

        if (!col.IsNullable)
            line.Append(" NOT NULL");

        if (col.IsUnique && !col.IsPrimaryKey)
            line.Append(" UNIQUE");

        if (!string.IsNullOrWhiteSpace(col.DefaultValue) && identity == WabIdentityModes.None)
            line.Append($" DEFAULT {col.DefaultValue.Trim()}");

        if (col.IsForeignKey && !string.IsNullOrWhiteSpace(col.FkReference))
            line.Append($" REFERENCES {col.FkReference.Trim()}");

        return line.ToString();
    }
}
