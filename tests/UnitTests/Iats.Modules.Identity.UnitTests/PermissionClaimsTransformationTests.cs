using System.Security.Claims;
using FluentAssertions;
using Iats.Infrastructure.Common.Authorization;
using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Iats.Modules.Identity.Infrastructure;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace Iats.Modules.Identity.UnitTests;

public class PermissionClaimsTransformationTests
{
    private readonly Mock<IRolePermissionRepository> _rolePermissionRepository = new();
    private readonly Mock<IRoleModulePermissionRepository> _roleModulePermissionRepository = new();
    private readonly ICacheService _cacheService = new MemoryCacheService(new MemoryCache(new MemoryCacheOptions()));

    public PermissionClaimsTransformationTests()
    {
        _roleModulePermissionRepository
            .Setup(r => r.GetByRoleNameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    [Fact]
    public async Task TransformAsync_AddsPermissionClaimsForUsersRoles()
    {
        _rolePermissionRepository
            .Setup(r => r.GetPermissionsForRoleAsync("Admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["assets.read", "assets.write"]);

        var sut = new PermissionClaimsTransformation(
            _rolePermissionRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheService);

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var result = await sut.TransformAsync(principal);

        result.FindAll(PermissionAuthorizationHandler.ClaimType)
            .Select(c => c.Value)
            .Should().BeEquivalentTo(["assets.read", "assets.write"]);
    }

    [Fact]
    public async Task TransformAsync_WhenNotAuthenticated_DoesNotAddClaims()
    {
        var sut = new PermissionClaimsTransformation(
            _rolePermissionRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheService);
        var principal = new ClaimsPrincipal(new ClaimsIdentity());

        var result = await sut.TransformAsync(principal);

        result.FindAll(PermissionAuthorizationHandler.ClaimType).Should().BeEmpty();
    }

    [Fact]
    public async Task TransformAsync_CalledTwiceForSameRole_OnlyQueriesRepositoryOnce()
    {
        _rolePermissionRepository
            .Setup(r => r.GetPermissionsForRoleAsync("Admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["assets.read"]);

        var sut = new PermissionClaimsTransformation(
            _rolePermissionRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheService);

        var principal1 = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "TestAuth"));
        var principal2 = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "TestAuth"));

        await sut.TransformAsync(principal1);
        await sut.TransformAsync(principal2);

        _rolePermissionRepository.Verify(
            r => r.GetPermissionsForRoleAsync("Admin", It.IsAny<CancellationToken>()),
            Times.Once);
        _roleModulePermissionRepository.Verify(
            r => r.GetByRoleNameAsync("Admin", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TransformAsync_AddsModuleAndSubModulePermissionClaims()
    {
        _rolePermissionRepository
            .Setup(r => r.GetPermissionsForRoleAsync("Manager", It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var assetsModule = new AppModule("ASSETS", "Assets", null, 1, isActive: true);
        var allAssetsSub = new AppSubModule(1, "ALL_ASSETS", "All Assets", null, 1, isActive: true);
        var customModule = new AppModule("MAINTENANCE", "Maintenance", null, 2, isActive: true);
        var inactiveModule = new AppModule("ARCHIVED", "Archived", null, 3, isActive: false);

        var modPerm = CreateRoleModulePermission(Guid.NewGuid(), 1, null, true, false, false, false, assetsModule, null);
        var subPerm = CreateRoleModulePermission(Guid.NewGuid(), 1, 10, true, true, false, false, assetsModule, allAssetsSub);
        var customPerm = CreateRoleModulePermission(Guid.NewGuid(), 2, null, true, false, true, true, customModule, null);
        var inactivePerm = CreateRoleModulePermission(Guid.NewGuid(), 3, null, true, true, true, true, inactiveModule, null);

        _roleModulePermissionRepository
            .Setup(r => r.GetByRoleNameAsync("Manager", It.IsAny<CancellationToken>()))
            .ReturnsAsync([modPerm, subPerm, customPerm, inactivePerm]);

        var sut = new PermissionClaimsTransformation(
            _rolePermissionRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheService);

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Manager")], "TestAuth"));

        var result = await sut.TransformAsync(principal);

        result.HasPermission("assets.read").Should().BeTrue();
        result.HasPermission("assets.add").Should().BeTrue();
        result.HasPermission("assets.edit").Should().BeFalse();
        result.HasPermission("assets.delete").Should().BeFalse();

        result.HasModulePermission("MAINTENANCE", PermissionAction.View).Should().BeTrue();
        result.HasModulePermission("MAINTENANCE", PermissionAction.Add).Should().BeFalse();
        result.HasModulePermission("MAINTENANCE", PermissionAction.Edit).Should().BeTrue();
        result.HasModulePermission("MAINTENANCE", PermissionAction.Delete).Should().BeTrue();

        result.HasSubModulePermission("ASSETS", "ALL_ASSETS", PermissionAction.Add).Should().BeTrue();
        result.HasModulePermission("ARCHIVED", PermissionAction.View).Should().BeFalse();
    }

    [Fact]
    public async Task TransformAsync_WabFormDesignerSubModule_DoesNotGrantTableDesignerPermissions()
    {
        _rolePermissionRepository
            .Setup(r => r.GetPermissionsForRoleAsync("Operator", It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var wabStudio = new AppModule("WAB_STUDIO", "WAB Studio", null, 40, isActive: true);
        var formDesigner = new AppSubModule(1, "WAB_FORM_DESIGNER", "Table Form Designer", null, 2, isActive: true);
        var perm = CreateRoleModulePermission(Guid.NewGuid(), 1, 20, true, true, false, false, wabStudio, formDesigner);

        _roleModulePermissionRepository
            .Setup(r => r.GetByRoleNameAsync("Operator", It.IsAny<CancellationToken>()))
            .ReturnsAsync([perm]);

        var sut = new PermissionClaimsTransformation(
            _rolePermissionRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheService);

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Operator")], "TestAuth"));
        var result = await sut.TransformAsync(principal);

        result.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableFormDesigner, PermissionAction.View).Should().BeTrue();
        result.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableFormDesigner, PermissionAction.Add).Should().BeTrue();
        result.HasSubModulePermission(WabMenuCodes.WabStudio, WabMenuCodes.TableDesigner, PermissionAction.View).Should().BeFalse();
        result.HasPermission("wab.read").Should().BeFalse();
        result.HasPermission("wab.tables.design").Should().BeFalse();
    }

    private static RoleModulePermission CreateRoleModulePermission(
        Guid roleId,
        int moduleId,
        int? subModuleId,
        bool canView,
        bool canAdd,
        bool canEdit,
        bool canDelete,
        AppModule module,
        AppSubModule? subModule)
    {
        var entity = new RoleModulePermission(roleId, moduleId, subModuleId, canView, canAdd, canEdit, canDelete);
        typeof(RoleModulePermission).GetProperty(nameof(RoleModulePermission.Module))!.SetValue(entity, module);
        typeof(RoleModulePermission).GetProperty(nameof(RoleModulePermission.SubModule))!.SetValue(entity, subModule);
        return entity;
    }
}
