using Iats.Modules.Assets.Application;
using Iats.Modules.Assets.Domain;
using Iats.SharedKernel;
using FluentAssertions;
using Moq;

namespace Iats.Modules.Assets.UnitTests;

public class AssetServiceTests
{
    private readonly Mock<IAssetRepository> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly AssetService _sut;

    public AssetServiceTests()
    {
        _sut = new AssetService(_repository.Object, _unitOfWork.Object);
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_AddsAssetAndReturnsSuccess()
    {
        var request = new CreateAssetRequest("Widget", "A test widget");

        var result = await _sut.CreateAsync(request);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Widget");
        _repository.Verify(r => r.Add(It.IsAny<Asset>()), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithEmptyName_ReturnsFailure()
    {
        var request = new CreateAssetRequest("", null);

        var result = await _sut.CreateAsync(request);

        result.IsFailure.Should().BeTrue();
        _repository.Verify(r => r.Add(It.IsAny<Asset>()), Times.Never);
    }

    [Fact]
    public async Task GetByIdAsync_WhenAssetDoesNotExist_ReturnsNotFoundFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Asset?)null);

        var result = await _sut.GetByIdAsync(Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task DeleteAsync_WhenAssetExists_RemovesAndSaves()
    {
        var asset = new Asset("Widget", null);
        _repository.Setup(r => r.GetByIdAsync(asset.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(asset);

        var result = await _sut.DeleteAsync(asset.Id);

        result.IsSuccess.Should().BeTrue();
        _repository.Verify(r => r.Remove(asset), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
