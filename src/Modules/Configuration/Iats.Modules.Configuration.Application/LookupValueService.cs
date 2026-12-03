using Iats.Modules.Configuration.Domain;

namespace Iats.Modules.Configuration.Application;

public sealed class LookupValueService(ILookupValueRepository repository) : ILookupValueService
{
    public async Task<IReadOnlyList<LookupValueDto>> GetAllAsync(
        string? lookupType = null,
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        var values = await repository.GetAllAsync(lookupType, activeOnly, cancellationToken);
        return values.Select(v => v.ToDto()).ToList();
    }

    public Task<IReadOnlyList<string>> GetLookupTypesAsync(CancellationToken cancellationToken = default) =>
        repository.GetLookupTypesAsync(cancellationToken);
}
