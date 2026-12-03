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

public class AccountControllerRoleTests
{
    private readonly Mock<IIdentityService> _identityService = new();
    private readonly AccountController _sut;

    public AccountControllerRoleTests()
    {
        _sut = new AccountController(_identityService.Object)
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>()),
        };
    }

    [Fact]
    public async Task RoleManagement_LoadsRolesAndOptionalEditRole()
    {
        var editId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRolesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RoleDto(editId, "Manager"), new RoleDto(Guid.NewGuid(), "User")]);
        _identityService.Setup(s => s.GetRoleByIdAsync(editId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(editId, "Manager")));

        var result = await _sut.RoleManagement(editId);

        var viewResult = result.Should().BeOfType<ViewResult>().Subject;
        var model = viewResult.Model.Should().BeOfType<RoleManagementViewModel>().Subject;
        model.Roles.Should().HaveCount(2);
        model.EditRoleId.Should().Be(editId);
        model.EditRoleName.Should().Be("Manager");
    }

    [Fact]
    public async Task CreateRole_WhenSuccess_SetsSuccessMessageAndRedirects()
    {
        _identityService.Setup(s => s.CreateRoleAsync("Auditor", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(Guid.NewGuid(), "Auditor")));

        var result = await _sut.CreateRole("Auditor");

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be(nameof(AccountController.RoleManagement));
        _sut.TempData["SuccessMessage"].Should().Be("Role 'Auditor' created.");
    }

    [Fact]
    public async Task UpdateRole_WhenDuplicateName_SetsErrorAndRedirectsWithEditId()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.UpdateRoleAsync(roleId, "Admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<RoleDto>(Error.Conflict("Roles.DuplicateName", "Role 'Admin' already exists.")));

        var result = await _sut.UpdateRole(roleId, "Admin");

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be(nameof(AccountController.RoleManagement));
        redirect.RouteValues!["editId"].Should().Be(roleId);
        _sut.TempData["ErrorMessage"].Should().Be("Role 'Admin' already exists.");
    }

    [Fact]
    public async Task DeleteRole_WhenSuccess_SetsSuccessMessageAndRedirects()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.DeleteRoleAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _sut.DeleteRole(roleId);

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be(nameof(AccountController.RoleManagement));
        _sut.TempData["SuccessMessage"].Should().Be("Role deleted.");
    }
}
