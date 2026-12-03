using Iats.Modules.Assets.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Assets.Infrastructure;

public sealed class AssetRepository(AssetsDbContext dbContext) : IAssetRepository
{
    public async Task<Asset?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Assets.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Asset>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Assets.OrderBy(i => i.AssetName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Asset>> GetActiveAssetsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Assets.Where(i => i.IsActive).OrderBy(i => i.AssetName).ToListAsync(cancellationToken);

    public void Add(Asset entity) => dbContext.Assets.Add(entity);

    public void Update(Asset entity) => dbContext.Assets.Update(entity);

    public void Remove(Asset entity) => dbContext.Assets.Remove(entity);
}
