using FluentAssertions;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Iats.SharedKernel;
using Moq;

namespace Iats.Modules.Identity.UnitTests;

public class RolePermissionServiceTests
{
    private readonly Mock<IIdentityService> _identityService = new();
    private readonly Mock<IModuleRepository> _moduleRepository = new();
    private readonly Mock<IRoleModulePermissionRepository> _roleModulePermissionRepository = new();
    private readonly Mock<IPermissionCacheInvalidator> _cacheInvalidator = new();
    private readonly RolePermissionService _sut;

    public RolePermissionServiceTests()
    {
        _sut = new RolePermissionService(
            _identityService.Object,
            _moduleRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheInvalidator.Object);
    }

    [Fact]
    public async Task GetMatrixForRoleAsync_WhenRoleMissing_ReturnsNotFound()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRoleByIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<RoleDto>(Error.NotFound("Roles.NotFound", "Role not found.")));

        var result = await _sut.GetMatrixForRoleAsync(roleId);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetMatrixForRoleAsync_MergesModulesSubModulesAndSavedPermissions()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRoleByIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(roleId, "Manager")));

        var module = CreateModule(1, "ASSETS", "Assets");
        var sub1 = CreateSubModule(10, 1, "ALL_ASSETS", "All Assets");
        var sub2 = CreateSubModule(11, 1, "CREATE_ASSET", "Create Asset");
        module.SubModules.Add(sub1);
        module.SubModules.Add(sub2);

        _moduleRepository.Setup(r => r.GetTreeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([module]);

        _roleModulePermissionRepository.Setup(r => r.GetByRoleIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new RoleModulePermission(roleId, 1, null, canView: true, canAdd: false, canEdit: true, canDelete: false),
                new RoleModulePermission(roleId, 1, 10, canView: true, canAdd: true, canEdit: false, canDelete: false),
            ]);

        var result = await _sut.GetMatrixForRoleAsync(roleId);

        result.IsSuccess.Should().BeTrue();
        result.Value.RoleName.Should().Be("Manager");
        var modDto = result.Value.Modules.Should().ContainSingle().Subject;
        modDto.CanView.Should().BeTrue();
        modDto.CanEdit.Should().BeTrue();
        modDto.CanAdd.Should().BeFalse();
        modDto.CanDelete.Should().BeFalse();

        modDto.SubModules.Should().HaveCount(2);
        modDto.SubModules[0].SubModuleId.Should().Be(10);
        modDto.SubModules[0].CanView.Should().BeTrue();
        modDto.SubModules[0].CanAdd.Should().BeTrue();
        modDto.SubModules[1].SubModuleId.Should().Be(11);
        modDto.SubModules[1].CanView.Should().BeFalse();
    }

    [Fact]
    public async Task SaveForRoleAsync_PersistsCheckedEntriesAndInvalidatesCache()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRoleByIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(roleId, "Auditor")));

        var module = CreateModule(1, "ASSETS", "Assets");
        var sub = CreateSubModule(10, 1, "ALL_ASSETS", "All Assets");
        module.SubModules.Add(sub);

        _moduleRepository.Setup(r => r.GetTreeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([module]);

        var request = new SaveRoleModulePermissionsRequest(roleId, [
            new RoleModulePermissionEntryRequest(1, null, true, false, false, false),
            new RoleModulePermissionEntryRequest(1, 10, false, false, false, false),
        ]);

        var result = await _sut.SaveForRoleAsync(request);

        result.IsSuccess.Should().BeTrue();
        _roleModulePermissionRepository.Verify(
            r => r.SaveForRoleAsync(
                roleId,
                It.Is<IReadOnlyList<RoleModulePermission>>(list =>
                    list.Count == 1 && list[0].ModuleId == 1 && list[0].SubModuleId == null && list[0].CanView),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _cacheInvalidator.Verify(c => c.InvalidateRole("Auditor"), Times.Once);
    }

    [Fact]
    public async Task SaveForRoleAsync_WhenSubModuleDoesNotBelongToModule_ReturnsValidationError()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRoleByIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(roleId, "Auditor")));

        var mod1 = CreateModule(1, "ASSETS", "Assets");
        var mod2 = CreateModule(2, "CONFIG", "Config");
        mod2.SubModules.Add(CreateSubModule(20, 2, "LOOKUP", "Lookup"));

        _moduleRepository.Setup(r => r.GetTreeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([mod1, mod2]);

        var request = new SaveRoleModulePermissionsRequest(roleId, [
            new RoleModulePermissionEntryRequest(1, 20, true, false, false, false),
        ]);

        var result = await _sut.SaveForRoleAsync(request);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task GetMatrixForRoleAsync_SyncsWabMenuGroupsAndRemovesStaleSubModules()
    {
        var roleId = Guid.NewGuid();
        _identityService.Setup(s => s.GetRoleByIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new RoleDto(roleId, "Manager")));
        _identityService.Setup(s => s.GetRolesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new RoleDto(roleId, "Manager")]);

        var existingItMod = CreateModule(5, "IT_ASSETS", "Old IT Name");
        var staleSub = CreateSubModule(50, 5, "OLD_TABLE", "Old Table");
        var existingSub = CreateSubModule(51, 5, "LAPTOPS", "Old Laptops");
        existingItMod.SubModules.Add(staleSub);
        existingItMod.SubModules.Add(existingSub);

        _moduleRepository.Setup(r => r.GetTreeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([existingItMod]);
        _moduleRepository.Setup(r => r.GetModuleByIdAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingItMod);
        _moduleRepository.Setup(r => r.GetSubModuleByIdAsync(51, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingSub);
        _moduleRepository.Setup(r => r.GetSubModuleByIdAsync(50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(staleSub);
        _moduleRepository.Setup(r => r.AddModuleAsync(It.IsAny<AppModule>(), It.IsAny<CancellationToken>()))
            .Callback<AppModule, CancellationToken>((m, _) =>
                typeof(AppModule).GetProperty(nameof(AppModule.Id))!.SetValue(m, 6))
            .Returns(Task.CompletedTask);
        _roleModulePermissionRepository.Setup(r => r.GetByRoleIdAsync(roleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var wabProvider = new Mock<IWabMenuDefinitionProvider>();
        wabProvider.Setup(p => p.GetMenuGroupsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new WabMenuGroupDefinition(
                    "IT_ASSETS",
                    "IT Asset",
                    "IT Asset tables",
                    10,
                    [new WabMenuItemDefinition("LAPTOPS", "Laptops", "public.laptops", 1)]),
                new WabMenuGroupDefinition(
                    "LOOKUP",
                    "Lookup",
                    "Lookup tables",
                    30,
                    [new WabMenuItemDefinition("DEPARTMENTS", "Departments", "public.departments", 1)])
            ]);

        var sut = new RolePermissionService(
            _identityService.Object,
            _moduleRepository.Object,
            _roleModulePermissionRepository.Object,
            _cacheInvalidator.Object,
            wabProvider.Object);

        var result = await sut.GetMatrixForRoleAsync(roleId);

        result.IsSuccess.Should().BeTrue();
        _moduleRepository.Verify(r => r.UpdateModuleAsync(existingItMod, It.IsAny<CancellationToken>()), Times.Once);
        _moduleRepository.Verify(r => r.UpdateSubModuleAsync(existingSub, It.IsAny<CancellationToken>()), Times.Once);
        _moduleRepository.Verify(r => r.DeleteSubModuleAsync(staleSub, It.IsAny<CancellationToken>()), Times.Once);
        _moduleRepository.Verify(r => r.AddModuleAsync(It.Is<AppModule>(m => m.Code == "LOOKUP"), It.IsAny<CancellationToken>()), Times.Once);
        _moduleRepository.Verify(r => r.AddSubModuleAsync(It.Is<AppSubModule>(s => s.Code == "DEPARTMENTS" && s.ModuleId == 6), It.IsAny<CancellationToken>()), Times.Once);
        _cacheInvalidator.Verify(c => c.InvalidateRole("Manager"), Times.Once);
    }

    private static AppModule CreateModule(int id, string code, string name)
    {
        var module = new AppModule(code, name, null, id);
        typeof(AppModule).GetProperty(nameof(AppModule.Id))!.SetValue(module, id);
        return module;
    }

    private static AppSubModule CreateSubModule(int id, int moduleId, string code, string name)
    {
        var sub = new AppSubModule(moduleId, code, name, null, id);
        typeof(AppSubModule).GetProperty(nameof(AppSubModule.Id))!.SetValue(sub, id);
        return sub;
    }
}
