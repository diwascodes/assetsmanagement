using Iats.Infrastructure.Common.Caching;
using Iats.Modules.Identity.Application;
using Iats.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class IdentityService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    RoleManager<ApplicationRole> roleManager,
    IdentityDbContext dbContext,
    ICacheService cacheService) : IIdentityService
{
    public async Task<LoginResult> RegisterUserAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await userManager.FindByEmailAsync(request.Email);
        if (existing is not null)
            return new LoginResult(false, "A user with this email already exists.");

        var user = new ApplicationUser { UserName = request.Email, Email = request.Email };
        var result = await userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
            return new LoginResult(false, string.Join(", ", result.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, "User");
        return new LoginResult(true);
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var result = await signInManager.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded ? new LoginResult(true) : new LoginResult(false, "Invalid email or password.");
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) => signInManager.SignOutAsync();

    public async Task AssignRoleAsync(string email, string role, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is not null)
            await userManager.AddToRoleAsync(user, role);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken cancellationToken = default) =>
        await roleManager.Roles.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name ?? string.Empty))
            .ToListAsync(cancellationToken);

    public async Task<Result<RoleDto>> GetRoleByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await roleManager.FindByIdAsync(id.ToString());
        return role is null
            ? Result.Failure<RoleDto>(Error.NotFound("Roles.NotFound", $"Role '{id}' was not found."))
            : Result.Success(new RoleDto(role.Id, role.Name ?? string.Empty));
    }

    public async Task<Result<RoleDto>> CreateRoleAsync(string roleName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            return Result.Failure<RoleDto>(Error.Validation("Roles.InvalidName", "Role name is required."));

        var trimmedName = roleName.Trim();
        if (await roleManager.RoleExistsAsync(trimmedName))
            return Result.Failure<RoleDto>(Error.Conflict("Roles.DuplicateName", $"Role '{trimmedName}' already exists."));

        var role = new ApplicationRole(trimmedName);
        var createResult = await roleManager.CreateAsync(role);
        if (!createResult.Succeeded)
        {
            var message = string.Join(", ", createResult.Errors.Select(e => e.Description));
            return Result.Failure<RoleDto>(Error.Validation("Roles.CreateFailed", message));
        }

        return Result.Success(new RoleDto(role.Id, role.Name ?? trimmedName));
    }

    public async Task<Result<RoleDto>> UpdateRoleAsync(Guid id, string roleName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roleName))
            return Result.Failure<RoleDto>(Error.Validation("Roles.InvalidName", "Role name is required."));

        var role = await roleManager.FindByIdAsync(id.ToString());
        if (role is null)
            return Result.Failure<RoleDto>(Error.NotFound("Roles.NotFound", $"Role '{id}' was not found."));

        var trimmedName = roleName.Trim();
        var existingByName = await roleManager.FindByNameAsync(trimmedName);
        if (existingByName is not null && existingByName.Id != id)
            return Result.Failure<RoleDto>(Error.Conflict("Roles.DuplicateName", $"Role '{trimmedName}' already exists."));

        var previousName = role.Name;
        role.Name = trimmedName;
        var updateResult = await roleManager.UpdateAsync(role);
        if (!updateResult.Succeeded)
        {
            var message = string.Join(", ", updateResult.Errors.Select(e => e.Description));
            return Result.Failure<RoleDto>(Error.Validation("Roles.UpdateFailed", message));
        }

        if (!string.IsNullOrWhiteSpace(previousName) && !string.Equals(previousName, trimmedName, StringComparison.Ordinal))
        {
            var rolePermissions = await dbContext.RolePermissions
                .Where(rp => rp.RoleName == previousName)
                .ToListAsync(cancellationToken);

            if (rolePermissions.Count > 0)
            {
                foreach (var permission in rolePermissions)
                    permission.UpdateRoleName(trimmedName);

                await dbContext.SaveChangesAsync(cancellationToken);
            }

            cacheService.Remove($"role-permissions:{previousName}");
            cacheService.Remove($"role-permissions:{trimmedName}");
            cacheService.Remove($"role-module-permissions:{previousName}");
            cacheService.Remove($"role-module-permissions:{trimmedName}");
        }

        return Result.Success(new RoleDto(role.Id, role.Name ?? trimmedName));
    }

    public async Task<Result> DeleteRoleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await roleManager.FindByIdAsync(id.ToString());
        if (role is null)
            return Result.Failure(Error.NotFound("Roles.NotFound", $"Role '{id}' was not found."));

        var roleName = role.Name;
        var deleteResult = await roleManager.DeleteAsync(role);
        if (!deleteResult.Succeeded)
        {
            var message = string.Join(", ", deleteResult.Errors.Select(e => e.Description));
            return Result.Failure(Error.Validation("Roles.DeleteFailed", message));
        }

        if (!string.IsNullOrWhiteSpace(roleName))
        {
            var rolePermissions = await dbContext.RolePermissions
                .Where(rp => rp.RoleName == roleName)
                .ToListAsync(cancellationToken);

            if (rolePermissions.Count > 0)
            {
                dbContext.RolePermissions.RemoveRange(rolePermissions);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            cacheService.Remove($"role-permissions:{roleName}");
            cacheService.Remove($"role-module-permissions:{roleName}");
        }

        return Result.Success();
    }

    public async Task<IReadOnlyList<UserWithRolesDto>> GetUsersWithRolesAsync(CancellationToken cancellationToken = default)
    {
        var users = await dbContext.Users
            .AsNoTracking()
            .OrderBy(u => u.Email ?? u.UserName)
            .Select(u => new { u.Id, Email = u.Email ?? string.Empty, UserName = u.UserName ?? string.Empty })
            .ToListAsync(cancellationToken);

        var userRoles = await (
            from ur in dbContext.UserRoles.AsNoTracking()
            join r in dbContext.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where r.Name != null
            select new { ur.UserId, RoleName = r.Name! })
            .ToListAsync(cancellationToken);

        var rolesByUser = userRoles
            .GroupBy(x => x.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(x => x.RoleName)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        return users
            .Select(u => new UserWithRolesDto(
                u.Id,
                u.Email,
                u.UserName,
                rolesByUser.TryGetValue(u.Id, out var assigned) ? assigned : []))
            .ToList();
    }

    public async Task<Result> UpdateUserRolesAsync(
        Guid userId,
        IReadOnlyCollection<string> roleNames,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure(Error.Validation("Users.InvalidId", "Please select a valid user."));

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return Result.Failure(Error.NotFound("Users.NotFound", $"User '{userId}' was not found."));

        var allRoles = await roleManager.Roles
            .AsNoTracking()
            .Where(r => r.Name != null)
            .Select(r => r.Name!)
            .ToListAsync(cancellationToken);

        var canonicalByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in allRoles)
            canonicalByName[r] = r;

        var desiredRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in roleNames ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var trimmed = raw.Trim();
            if (!canonicalByName.TryGetValue(trimmed, out var canonical))
            {
                return Result.Failure(Error.Validation("Roles.NotFound", $"Role '{trimmed}' does not exist."));
            }

            desiredRoles.Add(canonical);
        }

        var currentRoles = await userManager.GetRolesAsync(user);
        var currentSet = new HashSet<string>(currentRoles, StringComparer.OrdinalIgnoreCase);

        var toRemove = currentRoles.Where(r => !desiredRoles.Contains(r)).ToList();
        var toAdd = desiredRoles.Where(r => !currentSet.Contains(r)).ToList();

        if (toRemove.Count > 0)
        {
            var removeRes = await userManager.RemoveFromRolesAsync(user, toRemove);
            if (!removeRes.Succeeded)
            {
                return Result.Failure(Error.Validation(
                    "Users.RemoveRolesFailed",
                    string.Join(", ", removeRes.Errors.Select(e => e.Description))));
            }
        }

        if (toAdd.Count > 0)
        {
            var addRes = await userManager.AddToRolesAsync(user, toAdd);
            if (!addRes.Succeeded)
            {
                return Result.Failure(Error.Validation(
                    "Users.AddRolesFailed",
                    string.Join(", ", addRes.Errors.Select(e => e.Description))));
            }
        }

        return Result.Success();
    }
}
