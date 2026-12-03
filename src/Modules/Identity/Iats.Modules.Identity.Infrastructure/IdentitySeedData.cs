using Iats.Modules.Identity.Application;
using Iats.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Identity.Infrastructure;

public static class IdentitySeedData
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var dbContext = provider.GetRequiredService<IdentityDbContext>();
        await dbContext.Database.MigrateAsync();

        var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = provider.GetRequiredService<IConfiguration>();
        var logger = provider.GetRequiredService<ILogger<object>>();

        foreach (var roleName in new[] { "Admin", "User" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new ApplicationRole(roleName));
        }

        if (!await dbContext.RolePermissions.AnyAsync())
        {
            dbContext.RolePermissions.AddRange(
                new RolePermission("Admin", "assets.read"),
                new RolePermission("Admin", "assets.write"),
                new RolePermission("Admin", "assets.delete"),
                new RolePermission("Admin", IdentityPermissions.ManageUsers),
                new RolePermission("Admin", "reporting.view"),
                new RolePermission("Admin", "configuration.read"),
                new RolePermission("Admin", "configuration.write"),
                new RolePermission("User", "assets.read"),
                new RolePermission("User", "assets.write"));

            await dbContext.SaveChangesAsync();
        }

        var adminEmail = configuration["Identity:SeedAdmin:Email"];
        var adminPassword = configuration["Identity:SeedAdmin:Password"];

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
            if (existingAdmin is null)
            {
                var admin = new ApplicationUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
                var createResult = await userManager.CreateAsync(admin, adminPassword);

                if (createResult.Succeeded)
                    await userManager.AddToRoleAsync(admin, "Admin");
                else
                    logger.LogWarning("Failed to seed admin user: {Errors}", string.Join(", ", createResult.Errors.Select(e => e.Description)));
            }
        }
    }
}
