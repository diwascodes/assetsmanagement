namespace Iats.Modules.Configuration.Domain;

public interface ILookupValueRepository
{
    Task<IReadOnlyList<LookupValue>> GetAllAsync(
        string? lookupType = null,
        bool activeOnly = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetLookupTypesAsync(CancellationToken cancellationToken = default);
}
