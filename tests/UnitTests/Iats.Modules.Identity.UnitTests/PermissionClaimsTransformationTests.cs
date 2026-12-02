using System.Security.Claims;
using Iats.Infrastructure.Common.Authorization;
using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace Iats.Modules.Identity.UnitTests;

public class PermissionClaimsTransformationTests
{
    private readonly Mock<IRolePermissionRepository> _rolePermissionRepository = new();
    private readonly ICacheService _cacheService = new MemoryCacheService(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task TransformAsync_AddsPermissionClaimsForUsersRoles()
    {
        _rolePermissionRepository
            .Setup(r => r.GetPermissionsForRoleAsync("Admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(["assets.read", "assets.write"]);

        var sut = new PermissionClaimsTransformation(_rolePermissionRepository.Object, _cacheService);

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
        var sut = new PermissionClaimsTransformation(_rolePermissionRepository.Object, _cacheService);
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

        var sut = new PermissionClaimsTransformation(_rolePermissionRepository.Object, _cacheService);

        var principal1 = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "TestAuth"));
        var principal2 = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "TestAuth"));

        await sut.TransformAsync(principal1);
        await sut.TransformAsync(principal2);

        _rolePermissionRepository.Verify(
            r => r.GetPermissionsForRoleAsync("Admin", It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
