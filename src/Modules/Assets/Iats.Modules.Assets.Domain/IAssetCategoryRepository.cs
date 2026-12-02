using Iats.SharedKernel;

namespace Iats.Modules.Assets.Domain;

public interface IAssetCategoryRepository : IRepository<AssetCategory, Guid>
{
    Task<AssetCategory?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssetCategory>> GetActiveAsync(CancellationToken cancellationToken = default);
}
