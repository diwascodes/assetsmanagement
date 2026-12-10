using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Models;

public sealed record WabTableDesignerIndexViewModel(
    IReadOnlyList<WabTableSummaryDto> Tables,
    WabTableDetailDto? ActiveTable,
    IReadOnlyList<WabSchemaItemDto> Schemas,
    IReadOnlyList<WabDataTypeDto> DataTypes,
    IReadOnlyList<WabReferenceTableOptionDto> ReferenceTables,
    string ActiveTab,
    Guid? FilterSchemaId,
    IReadOnlyList<WabConnectionOptionDto> Connections,
    string ActiveCategory = "main");
