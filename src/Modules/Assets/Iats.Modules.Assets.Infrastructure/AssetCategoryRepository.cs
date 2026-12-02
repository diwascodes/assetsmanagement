using Iats.Modules.Assets.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Assets.Infrastructure;

public sealed class AssetCategoryRepository(AssetsDbContext dbContext) : IAssetCategoryRepository
{
    public async Task<AssetCategory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<AssetCategory?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        await dbContext.AssetCategories.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Code == code, cancellationToken);

    public async Task<IReadOnlyList<AssetCategory>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.AssetCategories.AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AssetCategory>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await dbContext.AssetCategories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public void Add(AssetCategory entity) => dbContext.AssetCategories.Add(entity);

    public void Update(AssetCategory entity) => dbContext.AssetCategories.Update(entity);

    public void Remove(AssetCategory entity) => dbContext.AssetCategories.Remove(entity);
}
