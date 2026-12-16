using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Models;

public sealed record WabTableFormDesignerViewModel(
    IReadOnlyList<WabTableSummaryDto> GeneratedTables,
    WabTableDetailDto? ActiveTable,
    IReadOnlyList<WabColumnDto> FormFields,
    IReadOnlyDictionary<string, IReadOnlyList<WabReferenceSampleRowDto>> ForeignKeyLookups,
    WabTableRecordsDto Records,
    string? LoadError,
    string? PrimaryKeyColumn = null,
    string? SelectedRecordKey = null,
    WabParentRecordDetailDto? SelectedRecordDetail = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? ForeignKeyDisplayMaps = null,
    bool CanAdd = true,
    bool CanEdit = true,
    bool CanDelete = true);
