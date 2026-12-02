using Iats.Modules.Assets.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Assets.Application;

public sealed class AssetCategoryService(IAssetCategoryRepository repository, IUnitOfWork unitOfWork) : IAssetCategoryService
{
    public async Task<IReadOnlyList<AssetCategoryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var categories = await repository.GetAllAsync(cancellationToken);
        return categories.Select(c => c.ToDto()).ToList();
    }

    public async Task<IReadOnlyList<AssetCategoryDto>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        var categories = await repository.GetActiveAsync(cancellationToken);
        return categories.Select(c => c.ToDto()).ToList();
    }

    public async Task<Result<AssetCategoryDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await repository.GetByIdAsync(id, cancellationToken);
        return category is null
            ? Result.Failure<AssetCategoryDto>(Error.NotFound("AssetCategories.NotFound", $"Asset category '{id}' was not found."))
            : Result.Success(category.ToDto());
    }

    public async Task<Result<AssetCategoryDto>> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Result.Failure<AssetCategoryDto>(Error.Validation("AssetCategories.InvalidCode", "Code is required."));

        var normalizedCode = code.Trim().ToUpperInvariant();
        var category = await repository.GetByCodeAsync(normalizedCode, cancellationToken);

        return category is null
            ? Result.Failure<AssetCategoryDto>(Error.NotFound("AssetCategories.NotFound", $"Asset category '{normalizedCode}' was not found."))
            : Result.Success(category.ToDto());
    }

    public async Task<Result<AssetCategoryDto>> CreateAsync(CreateAssetCategoryRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return Result.Failure<AssetCategoryDto>(Error.Validation("AssetCategories.InvalidCode", "Code is required."));

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<AssetCategoryDto>(Error.Validation("AssetCategories.InvalidName", "Name is required."));

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var existing = await repository.GetByCodeAsync(normalizedCode, cancellationToken);
        if (existing is not null)
            return Result.Failure<AssetCategoryDto>(Error.Conflict("AssetCategories.DuplicateCode", $"Asset category with code '{normalizedCode}' already exists."));

        var category = new AssetCategory(normalizedCode, request.Name, request.Description);
        repository.Add(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(category.ToDto());
    }

    public async Task<Result<AssetCategoryDto>> UpdateAsync(Guid id, UpdateAssetCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var category = await repository.GetByIdAsync(id, cancellationToken);
        if (category is null)
            return Result.Failure<AssetCategoryDto>(Error.NotFound("AssetCategories.NotFound", $"Asset category '{id}' was not found."));

        if (string.IsNullOrWhiteSpace(request.Code))
            return Result.Failure<AssetCategoryDto>(Error.Validation("AssetCategories.InvalidCode", "Code is required."));

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<AssetCategoryDto>(Error.Validation("AssetCategories.InvalidName", "Name is required."));

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var existingWithCode = await repository.GetByCodeAsync(normalizedCode, cancellationToken);
        if (existingWithCode is not null && existingWithCode.Id != id)
            return Result.Failure<AssetCategoryDto>(Error.Conflict("AssetCategories.DuplicateCode", $"Asset category with code '{normalizedCode}' already exists."));

        category.Update(normalizedCode, request.Name, request.Description, request.IsActive);
        repository.Update(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(category.ToDto());
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await repository.GetByIdAsync(id, cancellationToken);
        if (category is null)
            return Result.Failure(Error.NotFound("AssetCategories.NotFound", $"Asset category '{id}' was not found."));

        repository.Remove(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
