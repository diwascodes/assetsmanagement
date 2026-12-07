namespace Iats.Modules.Identity.Domain;

public interface IModuleRepository
{
    Task<IReadOnlyList<AppModule>> GetTreeAsync(CancellationToken cancellationToken = default);
    Task<AppModule?> GetModuleByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistsModuleCodeAsync(string code, int? excludeId = null, CancellationToken cancellationToken = default);
    Task<bool> HasSubModulesAsync(int moduleId, CancellationToken cancellationToken = default);
    Task AddModuleAsync(AppModule module, CancellationToken cancellationToken = default);
    Task UpdateModuleAsync(AppModule module, CancellationToken cancellationToken = default);
    Task DeleteModuleAsync(AppModule module, CancellationToken cancellationToken = default);

    Task<AppSubModule?> GetSubModuleByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistsSubModuleCodeAsync(int moduleId, string code, int? excludeId = null, CancellationToken cancellationToken = default);
    Task AddSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default);
    Task UpdateSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default);
    Task DeleteSubModuleAsync(AppSubModule subModule, CancellationToken cancellationToken = default);
}
