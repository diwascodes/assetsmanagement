using Iats.Modules.Assets.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Assets.Application;

public sealed class AssetService(IAssetRepository repository, IUnitOfWork unitOfWork) : IAssetService
{
    public async Task<IReadOnlyList<AssetDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var assets = await repository.GetAllAsync(cancellationToken);
        return assets.Select(i => i.ToDto()).ToList();
    }

    public async Task<Result<AssetDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var asset = await repository.GetByIdAsync(id, cancellationToken);
        return asset is null
            ? Result.Failure<AssetDto>(Error.NotFound("Assets.NotFound", $"Asset '{id}' was not found."))
            : Result.Success(asset.ToDto());
    }

    public async Task<Result<AssetDto>> CreateAsync(CreateAssetRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<AssetDto>(Error.Validation("Assets.InvalidName", "Name is required."));

        var asset = new Asset(request.Name, request.Description);
        repository.Add(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(asset.ToDto());
    }

    public async Task<Result<AssetDto>> UpdateAsync(Guid id, UpdateAssetRequest request, CancellationToken cancellationToken = default)
    {
        var asset = await repository.GetByIdAsync(id, cancellationToken);
        if (asset is null)
            return Result.Failure<AssetDto>(Error.NotFound("Assets.NotFound", $"Asset '{id}' was not found."));

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<AssetDto>(Error.Validation("Assets.InvalidName", "Name is required."));

        asset.Update(request.Name, request.Description, request.IsActive);
        repository.Update(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(asset.ToDto());
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var asset = await repository.GetByIdAsync(id, cancellationToken);
        if (asset is null)
            return Result.Failure(Error.NotFound("Assets.NotFound", $"Asset '{id}' was not found."));

        repository.Remove(asset);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
