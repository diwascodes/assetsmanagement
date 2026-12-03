namespace Iats.Modules.Configuration.Application;

public interface ILookupValueService
{
    Task<IReadOnlyList<LookupValueDto>> GetAllAsync(
        string? lookupType = null,
        bool activeOnly = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetLookupTypesAsync(CancellationToken cancellationToken = default);
}
