using Iats.Modules.Configuration.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Configuration.Infrastructure;

public sealed class LookupValueRepository(ConfigurationDbContext dbContext) : ILookupValueRepository
{
    public async Task<IReadOnlyList<LookupValue>> GetAllAsync(
        string? lookupType = null,
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.LookupValues.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(lookupType))
        {
            var trimmedType = lookupType.Trim();
            query = query.Where(v => v.LookupType == trimmedType);
        }

        if (activeOnly)
            query = query.Where(v => v.IsActive);

        return await query
            .OrderBy(v => v.LookupType)
            .ThenBy(v => v.SortOrder)
            .ThenBy(v => v.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetLookupTypesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.LookupValues.AsNoTracking()
            .Select(v => v.LookupType)
            .Distinct()
            .OrderBy(t => t)
            .ToListAsync(cancellationToken);
}
