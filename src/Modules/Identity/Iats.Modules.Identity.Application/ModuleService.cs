using Iats.Modules.Identity.Domain;
using Iats.SharedKernel;

namespace Iats.Modules.Identity.Application;

public sealed class ModuleService(IModuleRepository repository) : IModuleService
{
    public async Task<IReadOnlyList<ModuleDto>> GetTreeAsync(CancellationToken cancellationToken = default)
    {
        var modules = await repository.GetTreeAsync(cancellationToken);
        return modules.Select(ToDto).ToList();
    }

    public async Task<Result<ModuleDto>> GetModuleByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var module = await repository.GetModuleByIdAsync(id, cancellationToken);
        return module is null
            ? Result.Failure<ModuleDto>(Error.NotFound("Modules.NotFound", $"Module '{id}' was not found."))
            : Result.Success(ToDto(module));
    }

    public async Task<Result<ModuleDto>> CreateModuleAsync(SaveModuleRequest request, CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCodeAndName(request.Code, request.Name, "Module");
        if (validationError is not null)
            return Result.Failure<ModuleDto>(validationError);

        var normalizedCode = AppModule.NormalizeCode(request.Code);
        if (await repository.ExistsModuleCodeAsync(normalizedCode, null, cancellationToken))
            return Result.Failure<ModuleDto>(Error.Conflict("Modules.DuplicateCode", $"Module code '{normalizedCode}' already exists."));

        var module = new AppModule(normalizedCode, request.Name, request.Description, request.SortOrder, request.IsActive);
        await repository.AddModuleAsync(module, cancellationToken);

        return Result.Success(ToDto(module));
    }

    public async Task<Result<ModuleDto>> UpdateModuleAsync(int id, SaveModuleRequest request, CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCodeAndName(request.Code, request.Name, "Module");
        if (validationError is not null)
            return Result.Failure<ModuleDto>(validationError);

        var module = await repository.GetModuleByIdAsync(id, cancellationToken);
        if (module is null)
            return Result.Failure<ModuleDto>(Error.NotFound("Modules.NotFound", $"Module '{id}' was not found."));

        var normalizedCode = AppModule.NormalizeCode(request.Code);
        if (await repository.ExistsModuleCodeAsync(normalizedCode, id, cancellationToken))
            return Result.Failure<ModuleDto>(Error.Conflict("Modules.DuplicateCode", $"Module code '{normalizedCode}' already exists."));

        module.Update(normalizedCode, request.Name, request.Description, request.SortOrder, request.IsActive);
        await repository.UpdateModuleAsync(module, cancellationToken);

        return Result.Success(ToDto(module));
    }

    public async Task<Result> DeleteModuleAsync(int id, CancellationToken cancellationToken = default)
    {
        var module = await repository.GetModuleByIdAsync(id, cancellationToken);
        if (module is null)
            return Result.Failure(Error.NotFound("Modules.NotFound", $"Module '{id}' was not found."));

        if (await repository.HasSubModulesAsync(id, cancellationToken))
            return Result.Failure(Error.Conflict("Modules.HasSubModules", "Delete all submodules under this module before deleting the module."));

        await repository.DeleteModuleAsync(module, cancellationToken);
        return Result.Success();
    }

    public async Task<Result<SubModuleDto>> GetSubModuleByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var subModule = await repository.GetSubModuleByIdAsync(id, cancellationToken);
        return subModule is null
            ? Result.Failure<SubModuleDto>(Error.NotFound("SubModules.NotFound", $"SubModule '{id}' was not found."))
            : Result.Success(ToDto(subModule));
    }

    public async Task<Result<SubModuleDto>> CreateSubModuleAsync(SaveSubModuleRequest request, CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCodeAndName(request.Code, request.Name, "SubModule");
        if (validationError is not null)
            return Result.Failure<SubModuleDto>(validationError);

        var parentModule = await repository.GetModuleByIdAsync(request.ModuleId, cancellationToken);
        if (parentModule is null)
            return Result.Failure<SubModuleDto>(Error.NotFound("Modules.NotFound", $"Parent module '{request.ModuleId}' was not found."));

        var normalizedCode = AppModule.NormalizeCode(request.Code);
        if (await repository.ExistsSubModuleCodeAsync(request.ModuleId, normalizedCode, null, cancellationToken))
            return Result.Failure<SubModuleDto>(Error.Conflict("SubModules.DuplicateCode", $"SubModule code '{normalizedCode}' already exists under '{parentModule.Name}'."));

        var subModule = new AppSubModule(request.ModuleId, normalizedCode, request.Name, request.Description, request.SortOrder, request.IsActive);
        await repository.AddSubModuleAsync(subModule, cancellationToken);

        return Result.Success(ToDto(subModule));
    }

    public async Task<Result<SubModuleDto>> UpdateSubModuleAsync(int id, SaveSubModuleRequest request, CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCodeAndName(request.Code, request.Name, "SubModule");
        if (validationError is not null)
            return Result.Failure<SubModuleDto>(validationError);

        var subModule = await repository.GetSubModuleByIdAsync(id, cancellationToken);
        if (subModule is null)
            return Result.Failure<SubModuleDto>(Error.NotFound("SubModules.NotFound", $"SubModule '{id}' was not found."));

        var normalizedCode = AppModule.NormalizeCode(request.Code);
        if (await repository.ExistsSubModuleCodeAsync(subModule.ModuleId, normalizedCode, id, cancellationToken))
            return Result.Failure<SubModuleDto>(Error.Conflict("SubModules.DuplicateCode", $"SubModule code '{normalizedCode}' already exists in this module."));

        subModule.Update(normalizedCode, request.Name, request.Description, request.SortOrder, request.IsActive);
        await repository.UpdateSubModuleAsync(subModule, cancellationToken);

        return Result.Success(ToDto(subModule));
    }

    public async Task<Result> DeleteSubModuleAsync(int id, CancellationToken cancellationToken = default)
    {
        var subModule = await repository.GetSubModuleByIdAsync(id, cancellationToken);
        if (subModule is null)
            return Result.Failure(Error.NotFound("SubModules.NotFound", $"SubModule '{id}' was not found."));

        await repository.DeleteSubModuleAsync(subModule, cancellationToken);
        return Result.Success();
    }

    private static Error? ValidateCodeAndName(string code, string name, string label)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Error.Validation($"{label}s.InvalidCode", $"{label} code is required.");
        if (code.Trim().Length > 50)
            return Error.Validation($"{label}s.InvalidCode", $"{label} code must be 50 characters or fewer.");
        if (string.IsNullOrWhiteSpace(name))
            return Error.Validation($"{label}s.InvalidName", $"{label} name is required.");
        if (name.Trim().Length > 100)
            return Error.Validation($"{label}s.InvalidName", $"{label} name must be 100 characters or fewer.");

        return null;
    }

    private static ModuleDto ToDto(AppModule module) =>
        new(
            module.Id,
            module.Code,
            module.Name,
            module.Description,
            module.SortOrder,
            module.IsActive,
            module.SubModules.OrderBy(s => s.SortOrder).ThenBy(s => s.Name).Select(ToDto).ToList());

    private static SubModuleDto ToDto(AppSubModule subModule) =>
        new(
            subModule.Id,
            subModule.ModuleId,
            subModule.Code,
            subModule.Name,
            subModule.Description,
            subModule.SortOrder,
            subModule.IsActive);
}
