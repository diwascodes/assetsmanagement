using Iats.SharedKernel;

namespace Iats.Modules.Assets.Application;

public interface IAssetService
{
    Task<IReadOnlyList<AssetDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result<AssetDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<AssetDto>> CreateAsync(CreateAssetRequest request, CancellationToken cancellationToken = default);
    Task<Result<AssetDto>> UpdateAsync(Guid id, UpdateAssetRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
