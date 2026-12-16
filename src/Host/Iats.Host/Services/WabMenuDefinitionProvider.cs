using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Identity.Application;
using Iats.Modules.Wab.Application;
using Iats.Modules.Wab.Domain;

namespace Iats.Host.Services;

public sealed class WabMenuDefinitionProvider(
    IWabTableDesignerService wabTableService) : IWabMenuDefinitionProvider
{
    public async Task<IReadOnlyList<WabMenuGroupDefinition>> GetMenuGroupsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<WabTableSummaryDto> tables;
        try
        {
            tables = await wabTableService.GetTablesAsync(cancellationToken);
        }
        catch
        {
            return [];
        }

        var generatedTables = tables
            .Where(t => string.Equals(t.Status, "Created", StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => string.IsNullOrWhiteSpace(t.DisplayName) ? t.TableName : t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var itAssetItems = generatedTables
            .Where(t => !t.IsLookup && string.Equals(t.AssetCategory, WabAssetCategories.ItAssets, StringComparison.OrdinalIgnoreCase))
            .Select((t, idx) => ToMenuItem(t, idx + 1))
            .ToList();

        var nonItAssetItems = generatedTables
            .Where(t => !t.IsLookup && string.Equals(t.AssetCategory, WabAssetCategories.NonItAssets, StringComparison.OrdinalIgnoreCase))
            .Select((t, idx) => ToMenuItem(t, idx + 1))
            .ToList();

        var lookupItems = generatedTables
            .Where(t => t.IsLookup)
            .Select((t, idx) => ToMenuItem(t, idx + 1))
            .ToList();

        var studioItems = new List<WabMenuItemDefinition>
        {
            new(WabMenuCodes.TableDesigner, "Table Designer", "Design and generate WAB tables", 1),
            new(WabMenuCodes.TableFormDesigner, "Table Form Designer", "Manage forms and records for WAB tables", 2)
        };

        return
        [
            new(WabMenuCodes.ItAssets, "IT Asset", "WAB generated IT Asset tables", 10, itAssetItems),
            new(WabMenuCodes.NonItAssets, "Non-IT Asset", "WAB generated Non-IT Asset tables", 20, nonItAssetItems),
            new(WabMenuCodes.Lookup, "Lookup", "WAB generated Lookup tables", 30, lookupItems),
            new(WabMenuCodes.WabStudio, "WAB Studio", "WAB Table Designer and Form Designer", 40, studioItems)
        ];
    }

    private static WabMenuItemDefinition ToMenuItem(WabTableSummaryDto table, int sortOrder)
    {
        var displayName = string.IsNullOrWhiteSpace(table.DisplayName) ? table.TableName : table.DisplayName;
        var description = $"{table.SchemaName}.{table.TableName}";
        return new WabMenuItemDefinition(
            WabMenuCodes.ForTable(table.TableName),
            displayName,
            description,
            sortOrder);
    }
}
