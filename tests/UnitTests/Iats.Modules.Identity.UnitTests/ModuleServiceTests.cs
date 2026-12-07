using FluentAssertions;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Iats.SharedKernel;
using Moq;

namespace Iats.Modules.Identity.UnitTests;

public class ModuleServiceTests
{
    private readonly Mock<IModuleRepository> _repository = new();
    private readonly ModuleService _sut;

    public ModuleServiceTests()
    {
        _sut = new ModuleService(_repository.Object);
    }

    [Fact]
    public async Task CreateModuleAsync_WithValidRequest_NormalizesCodeAndSaves()
    {
        _repository.Setup(r => r.ExistsModuleCodeAsync("ASSETS_ALLOCATION", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.CreateModuleAsync(new SaveModuleRequest("assets allocation", "Assets Allocation", null, 2));

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("ASSETS_ALLOCATION");
        result.Value.Name.Should().Be("Assets Allocation");
        _repository.Verify(r => r.AddModuleAsync(It.IsAny<AppModule>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateModuleAsync_WithDuplicateCode_ReturnsConflict()
    {
        _repository.Setup(r => r.ExistsModuleCodeAsync("LOOKUP", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.CreateModuleAsync(new SaveModuleRequest("lookup", "Lookup", null, 3));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task DeleteModuleAsync_WhenSubModulesExist_ReturnsConflict()
    {
        var module = new AppModule("LOOKUP", "Lookup", null, 3);
        _repository.Setup(r => r.GetModuleByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(module);
        _repository.Setup(r => r.HasSubModulesAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _sut.DeleteModuleAsync(3);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        _repository.Verify(r => r.DeleteModuleAsync(It.IsAny<AppModule>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateSubModuleAsync_WithValidParent_SavesSubModule()
    {
        var parent = new AppModule("LOOKUP", "Lookup", null, 3);
        _repository.Setup(r => r.GetModuleByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(parent);
        _repository.Setup(r => r.ExistsSubModuleCodeAsync(3, "LOOKUP_VALUES", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.CreateSubModuleAsync(new SaveSubModuleRequest(3, "lookup values", "Lookup Values", null, 1));

        result.IsSuccess.Should().BeTrue();
        result.Value.ModuleId.Should().Be(3);
        result.Value.Code.Should().Be("LOOKUP_VALUES");
        _repository.Verify(r => r.AddSubModuleAsync(It.IsAny<AppSubModule>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
