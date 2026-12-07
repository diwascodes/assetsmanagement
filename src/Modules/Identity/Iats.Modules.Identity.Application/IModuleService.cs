using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public interface IModuleService
{
    Task<IReadOnlyList<ModuleDto>> GetTreeAsync(CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> GetModuleByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> CreateModuleAsync(SaveModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result<ModuleDto>> UpdateModuleAsync(int id, SaveModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteModuleAsync(int id, CancellationToken cancellationToken = default);

    Task<Result<SubModuleDto>> GetSubModuleByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Result<SubModuleDto>> CreateSubModuleAsync(SaveSubModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result<SubModuleDto>> UpdateSubModuleAsync(int id, SaveSubModuleRequest request, CancellationToken cancellationToken = default);
    Task<Result> DeleteSubModuleAsync(int id, CancellationToken cancellationToken = default);
}
