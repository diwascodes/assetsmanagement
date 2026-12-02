using FluentAssertions;
using Iats.Modules.Assets.Application;
using Iats.Modules.Assets.Domain;
using Iats.SharedKernel;
using Moq;

namespace Iats.Modules.Assets.UnitTests;

public class AssetCategoryServiceTests
{
    private readonly Mock<IAssetCategoryRepository> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly AssetCategoryService _sut;

    public AssetCategoryServiceTests()
    {
        _sut = new AssetCategoryService(_repository.Object, _unitOfWork.Object);
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_NormalizesCodeAndReturnsSuccess()
    {
        _repository.Setup(r => r.GetByCodeAsync("IT-HW", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssetCategory?)null);

        var request = new CreateAssetCategoryRequest("  it-hw ", "IT Hardware", "Servers and laptops");

        var result = await _sut.CreateAsync(request);

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("IT-HW");
        result.Value.Name.Should().Be("IT Hardware");
        _repository.Verify(r => r.Add(It.IsAny<AssetCategory>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithDuplicateCode_ReturnsConflictFailure()
    {
        var existing = new AssetCategory("IT-HW", "IT Hardware", null);
        _repository.Setup(r => r.GetByCodeAsync("IT-HW", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var request = new CreateAssetCategoryRequest("it-hw", "Duplicate", null);

        var result = await _sut.CreateAsync(request);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _repository.Verify(r => r.Add(It.IsAny<AssetCategory>()), Times.Never);
    }

    [Fact]
    public async Task GetByIdAsync_WhenCategoryDoesNotExist_ReturnsNotFoundFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssetCategory?)null);

        var result = await _sut.GetByIdAsync(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task UpdateAsync_WhenValid_UpdatesAndSaves()
    {
        var category = new AssetCategory("IT-HW", "IT Hardware", null);
        _repository.Setup(r => r.GetByIdAsync(category.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(category);
        _repository.Setup(r => r.GetByCodeAsync("IT-NET", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssetCategory?)null);

        var result = await _sut.UpdateAsync(category.Id, new UpdateAssetCategoryRequest("it-net", "Networking", "Switches", false));

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("IT-NET");
        result.Value.Name.Should().Be("Networking");
        result.Value.IsActive.Should().BeFalse();
        _repository.Verify(r => r.Update(category), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WhenCategoryExists_RemovesAndSaves()
    {
        var category = new AssetCategory("IT-HW", "IT Hardware", null);
        _repository.Setup(r => r.GetByIdAsync(category.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(category);

        var result = await _sut.DeleteAsync(category.Id);

        result.IsSuccess.Should().BeTrue();
        _repository.Verify(r => r.Remove(category), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
