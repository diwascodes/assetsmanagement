using Iats.Modules.Wab.Domain;

namespace Iats.Modules.Wab.Application;

public sealed class WabMetadataCatalogService(IWabMetadataCatalogRepository repository) : IWabMetadataCatalogService
{
    public async Task<IReadOnlyList<WabEnvironmentDto>> GetEnvironmentsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var items = await repository.GetEnvironmentsAsync(activeOnly, cancellationToken);
        return items
            .Select(e => new WabEnvironmentDto(
                e.Id,
                e.Code,
                e.Name,
                e.Description,
                e.SortOrder,
                e.IsProduction,
                e.RequiresApproval,
                e.BadgeCssClass,
                e.IsActive))
            .ToList();
    }

    public async Task<IReadOnlyList<WabDataTypeDto>> GetDataTypesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var items = await repository.GetDataTypesAsync(activeOnly, cancellationToken);
        return items
            .Select(dt => new WabDataTypeDto(
                dt.Id,
                dt.TypeName,
                dt.PgKeyword,
                dt.Category,
                dt.SupportsLength,
                dt.DefaultLength,
                dt.MaxLength,
                dt.SupportsPrecision,
                dt.DefaultPrecision,
                dt.MaxPrecision,
                dt.SupportsScale,
                dt.DefaultScale,
                dt.MinScale,
                dt.MaxScale,
                dt.SupportsIdentity,
                dt.AllowedIdentityModes,
                dt.UiInputHint,
                dt.SortOrder,
                dt.IsActive))
            .ToList();
    }

    public async Task<IReadOnlyList<WabFoundationTableDto>> GetFoundationTableSummariesAsync(
        CancellationToken cancellationToken = default)
    {
        var summaries = await repository.GetFoundationTableSummariesAsync(cancellationToken);
        return summaries
            .Select(t => new WabFoundationTableDto(t.SchemaName, t.TableName, t.Purpose, t.RowCount))
            .ToList();
    }
}
