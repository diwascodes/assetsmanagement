using Iats.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace Iats.Modules.Identity.Infrastructure;

public sealed class ModuleRepository(IdentityDbContext dbContext) : IModuleRepository
{
    public async Task<IReadOnlyList<AppModule>> GetTreeAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Modules
            .AsNoTracking()
            .Include(m => m.SubModules.OrderBy(s => s.SortOrder).ThenBy(s => s.Name))
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Name)
            .ToListAsync(cancellationToken);

    public async Task<AppModule?> GetModuleByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await dbContext.Modules
            .Include(m => m.SubModules)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public async Task<bool> ExistsModuleCodeAsync(string code, int? excludeId = null, CancellationToken cancellationToken = default) =>
        await dbContext.Modules.AsNoTracking()
            .AnyAsync(m => m.Code == code && (!excludeId.HasValue || m.Id != excludeId.Value), cancellationToken);

    public async Task<bool> HasSubModulesAsync(int moduleId, CancellationToken cancellationToken = default) =>
        await dbContext.SubModules.AsNoTracking()
            .AnyAsync(s => s.ModuleId == moduleId, cancellationToken);

    public async Task AddModuleAsync(AppModule module, CancellationToken cancellationToken = default)
    {
        dbContext.Modules.Add(module);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateModuleAsync(AppModule module, CancellationToken cancellationToken = default)
    {
        dbContext.Modules.Update(module);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteModuleAsync(AppModule module, CancellationToken cancellationToken = default)
    {
        dbContext.Modules.Remove(module);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AppSubModule?> GetSubModuleByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await dbContext.SubModules.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<bool> ExistsSubModuleCodeAsync(int moduleId, string code, int? excludeId = null, CancellationToken cancellationToken = default) =>
        await dbContext.SubModules.AsNoTracking()
            .AnyAsync(s => s.ModuleId == moduleId && s.Code == code && (!excludeId.HasValue || s.Id != excludeId.Value), cancellationToken);

    public async Task AddSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default)
    {
        dbContext.SubModules.Add(subModule);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default)
    {
        dbContext.SubModules.Update(subModule);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default)
    {
        dbContext.SubModules.Remove(subModule);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
