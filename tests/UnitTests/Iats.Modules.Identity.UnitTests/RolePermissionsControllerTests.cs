using FluentAssertions;
using Iats.Modules.Identity.Api.Controllers;
using Iats.Modules.Identity.Api.ViewModels;
using Iats.Modules.Identity.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace Iats.Modules.Identity.UnitTests;

public class RolePermissionsControllerTests
{
    private readonly Mock<IIdentityService> _identityService = new();
    private readonly Mock<IRolePermissionService> _rolePermissionService = new();
    private readonly RolePermissionsController _sut;

    public RolePermissionsControllerTests()
    {
        _sut = new RolePermissionsController(_identityService.Object, _rolePermissionService.Object)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>()),
        };
    }

    [Fact]
    public async Task Index_LoadsRolesAndFirstRoleMatrixByDefault()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRolesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RoleDto(roleId, "Manager")]);
        _rolePermissionService.Setup(s => s.GetMatrixForRoleAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleModulePermissionMatrixDto(roleId, "Manager", [])));

        var result = await _sut.Index();

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var model = viewResult.Model.Should().BeOfType<RolePermissionsViewModel>().Subject;
        model.Roles.Should().ContainSingle();
        model.SelectedRoleId.Should().Be(roleId);
        model.Matrix.Should().NotBeNull();
    }

    [Fact]
    public async Task Save_WhenValid_ReturnsOk()
    {
        var roleId = Guid.NewGuid();
        var request = new SaveRoleModulePermissionsRequest(roleId, []);
        _rolePermissionService.Setup(s => s.SaveForRoleAsync(request, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _sut.Save(request);

        result.Should().BeOfType<OkObjectResult>();
    }
}
