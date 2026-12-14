using System.Text.RegularExpressions;
using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Controllers;

internal static partial class WabFkDisplayLookupHelper
{
    [GeneratedRegex(@"^([a-z0-9_]+)\.([a-z0-9_]+)\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FkTargetRegex();

    public static async Task<(
        Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>> FormLookups,
        Dictionary<string, IReadOnlyDictionary<string, string>> GridDisplayMaps)>
        LoadForeignKeyLookupsAsync(
            IWabTableDesignerService tableService,
            WabTableDetailDto? activeTable,
            IReadOnlyList<WabColumnDto> formFields,
            WabTableRecordsDto records,
            CancellationToken cancellationToken)
    {
        var formLookups = new Dictionary<string, IReadOnlyList<WabReferenceSampleRowDto>>(StringComparer.OrdinalIgnoreCase);
        var gridDisplayMaps = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (activeTable is null)
            return (formLookups, gridDisplayMaps);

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

            formLookups[col.ColumnName] = rows ?? [];
        }

        if (records.Rows.Count == 0 || records.Columns.Count == 0)
            return (formLookups, gridDisplayMaps);

        var gridColSet = new HashSet<string>(records.Columns, StringComparer.OrdinalIgnoreCase);
        foreach (var col in activeTable.Columns.Where(c => c.IsActive && c.IsForeignKey && !string.IsNullOrWhiteSpace(c.FkReference)))
        {
            if (!gridColSet.Contains(col.ColumnName))
                continue;

            IReadOnlyList<WabReferenceSampleRowDto>? rows;
            if (!formLookups.TryGetValue(col.ColumnName, out rows))
            {
                var match = FkTargetRegex().Match(col.FkReference!.Trim());
                if (!match.Success)
                    continue;

                rows = await tableService.GetReferenceSampleRowsAsync(
                    match.Groups[1].Value,
                    match.Groups[2].Value,
                    match.Groups[3].Value,
                    activeTable.Id,
                    cancellationToken);
            }

            if (rows is null || rows.Count == 0)
                continue;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows)
            {
                if (string.IsNullOrWhiteSpace(r.KeyValue))
                    continue;

                map.TryAdd(r.KeyValue, ExtractCleanDisplayName(r.DisplayLabel, r.KeyValue));
            }

            if (map.Count > 0)
                gridDisplayMaps[col.ColumnName] = map;
        }

        return (formLookups, gridDisplayMaps);
    }

    private static string ExtractCleanDisplayName(string? displayLabel, string keyValue)
    {
        if (string.IsNullOrWhiteSpace(displayLabel))
            return keyValue;

        var suffix = $" ({keyValue})";
        return displayLabel.EndsWith(suffix, StringComparison.Ordinal)
            ? displayLabel[..^suffix.Length].Trim()
            : displayLabel.Trim();
    }
}
