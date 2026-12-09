namespace Iats.Modules.Wab.Application;

public interface IWabMetadataCatalogService
{
    Task<IReadOnlyList<WabEnvironmentDto>> GetEnvironmentsAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabDataTypeDto>> GetDataTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WabFoundationTableDto>> GetFoundationTableSummariesAsync(CancellationToken cancellationToken = default);
}

public interface IWabSchemaProvisioner
{
    Task<WabSchemaProvisionStatusDto> EnsureProvisionedAsync(CancellationToken cancellationToken = default);
}
