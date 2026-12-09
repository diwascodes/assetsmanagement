using System.Text.RegularExpressions;

namespace Iats.Modules.Wab.Domain;

/// <summary>
/// PostgreSQL identifier naming validation rules aligned with WAB Studio settings
/// (<c>^[a-z][a-z0-9_]{0,62}$</c>) and reserved schema protection.
/// </summary>
public static partial class WabIdentifierRules
{
    public const int MaxIdentifierLength = 63;
    public const string NamingPattern = "^[a-z][a-z0-9_]{0,62}$";

    private static readonly HashSet<string> ReservedSchemas = new(StringComparer.OrdinalIgnoreCase)
    {
        "pg_catalog",
        "pg_toast",
        "information_schema",
        "wab_meta"
    };

    [GeneratedRegex(NamingPattern, RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();

    public static bool IsValidIdentifier(string? identifier, string label, out string? error)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            error = $"{label} is required.";
            return false;
        }

        var trimmed = identifier.Trim();
        if (trimmed.Length > MaxIdentifierLength)
        {
            error = $"{label} '{trimmed}' exceeds PostgreSQL's {MaxIdentifierLength}-character limit.";
            return false;
        }

        if (!IdentifierRegex().IsMatch(trimmed))
        {
            error = $"{label} '{trimmed}' must start with a lowercase letter and contain only lowercase letters, digits, or underscores ({NamingPattern}).";
            return false;
        }

        error = null;
        return true;
    }

    public static bool IsValidSchemaName(string? schemaName, out string? error)
    {
        if (!IsValidIdentifier(schemaName, "Schema name", out error))
            return false;

        var trimmed = schemaName!.Trim();
        if (trimmed.StartsWith("pg_", StringComparison.OrdinalIgnoreCase) || ReservedSchemas.Contains(trimmed))
        {
            error = $"Schema name '{trimmed}' is reserved and cannot be managed as an application schema.";
            return false;
        }

        error = null;
        return true;
    }
}
