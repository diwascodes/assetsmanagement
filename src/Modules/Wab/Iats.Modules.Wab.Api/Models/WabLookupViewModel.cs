using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Models;

public sealed record WabLookupIndexViewModel(
    IReadOnlyList<WabTableSummaryDto> LookupTables,
    WabTableDetailDto? ActiveTable,
    IReadOnlyList<WabColumnDto> FormFields,
    IReadOnlyDictionary<string, IReadOnlyList<WabReferenceSampleRowDto>> ForeignKeyLookups,
    WabTableRecordsDto Records,
    string? PrimaryKeyColumn,
    string? LoadError,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? ForeignKeyDisplayMaps = null,
    bool CanAdd = true,
    bool CanEdit = true);
