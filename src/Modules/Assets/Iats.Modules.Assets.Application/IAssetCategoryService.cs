using Iats.SharedKernel;

namespace Iats.Modules.Assets.Application;

public interface IAssetCategoryService
{
    Task<IReadOnlyList<AssetCategoryDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssetCategoryDto>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<Result<AssetCategoryDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<AssetCategoryDto>> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<Result<AssetCategoryDto>> CreateAsync(CreateAssetCategoryRequest request, CancellationToken cancellationToken = default);
    Task<Result<AssetCategoryDto>> UpdateAsync(Guid id, UpdateAssetCategoryRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
