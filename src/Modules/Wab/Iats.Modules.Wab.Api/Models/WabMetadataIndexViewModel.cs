using Iats.Modules.Wab.Application;

namespace Iats.Modules.Wab.Api.Models;

public sealed record WabMetadataIndexViewModel(
    string SchemaName,
    IReadOnlyList<WabFoundationTableDto> FoundationTables,
    IReadOnlyList<WabEnvironmentDto> Environments,
    IReadOnlyList<WabDataTypeDto> DataTypes,
    IReadOnlyList<WabConnectionOptionDto> Connections,
    IReadOnlyList<WabSchemaItemDto> Schemas,
    IReadOnlyList<string> Categories,
    string? SelectedCategory,
    bool IsProvisioned,
    string? LoadError);

public sealed class CreateWabSchemaFormModel
{
    public Guid? ConnectionId { get; set; }
    public string SchemaName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ApplicationModule { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool CreatePhysicalSchema { get; set; } = true;
}
