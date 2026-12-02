using Iats.SharedKernel;

namespace Iats.Modules.Assets.Domain;

public interface IAssetRepository : IRepository<Asset, Guid>
{
    Task<IReadOnlyList<Asset>> GetActiveAssetsAsync(CancellationToken cancellationToken = default);
}
