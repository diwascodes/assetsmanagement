namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Read-only accessors for foundational WAB metadata reference tables.
/// </summary>
public interface IWabMetadataCatalogRepository
{
    Task<IReadOnlyList<WabEnvironment>> GetEnvironmentsAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabDataType>> GetDataTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabFoundationTableSummary>> GetFoundationTableSummariesAsync(CancellationToken cancellationToken = default);
}
