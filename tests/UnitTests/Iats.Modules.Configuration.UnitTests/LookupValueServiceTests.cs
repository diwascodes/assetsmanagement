using FluentAssertions;
using Iats.Modules.Configuration.Api.Controllers;
using Iats.Modules.Configuration.Api.Models;
using Iats.Modules.Configuration.Application;
using Iats.Modules.Configuration.Domain;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace Iats.Modules.Configuration.UnitTests;

public class LookupValueServiceTests
{
    private readonly Mock<ILookupValueRepository> _repository = new();
    private readonly LookupValueService _sut;

    public LookupValueServiceTests()
    {
        _sut = new LookupValueService(_repository.Object);
    }

    [Fact]
    public async Task GetAllAsync_MapsEntitiesToDtos()
    {
        _repository.Setup(r => r.GetAllAsync("AssetStatus", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new LookupValue
                {
                    LookupId = 5,
                    LookupType = "AssetStatus",
                    Code = "AVAILABLE",
                    Name = "Available",
                    SortOrder = 5,
                    IsActive = true,
                },
            ]);

        var result = await _sut.GetAllAsync("AssetStatus", activeOnly: true);

        result.Should().ContainSingle();
        result[0].Should().Be(new LookupValueDto(5, "AssetStatus", "AVAILABLE", "Available", 5, true));
    }

    [Fact]
    public async Task GetLookupTypesAsync_ReturnsRepositoryTypes()
    {
        _repository.Setup(r => r.GetLookupTypesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(["AcquisitionType", "AssetCondition", "AssetStatus"]);

        var types = await _sut.GetLookupTypesAsync();

        types.Should().Equal("AcquisitionType", "AssetCondition", "AssetStatus");
    }

    [Fact]
    public async Task ConfigurationUiController_Index_PopulatesViewModel()
    {
        var service = new Mock<ILookupValueService>();
        service.Setup(s => s.GetLookupTypesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(["AssetStatus"]);
        service.Setup(s => s.GetAllAsync("AssetStatus", false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LookupValueDto(1, "AssetStatus", "REQUESTED", "Requested", 1, true)]);

        var controller = new ConfigurationUiController(service.Object);

        var actionResult = await controller.Index("AssetStatus", false);

        var viewResult = actionResult.Should().BeOfType<ViewResult>().Subject;
        viewResult.ViewName.Should().Be("Index");
        var model = viewResult.Model.Should().BeOfType<LookupValuesIndexViewModel>().Subject;
        model.SelectedLookupType.Should().Be("AssetStatus");
        model.LookupTypes.Should().Equal("AssetStatus");
        model.Items.Should().ContainSingle(i => i.Code == "REQUESTED");
    }
}
