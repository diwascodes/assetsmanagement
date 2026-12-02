using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Assets.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class AssetsModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Assets";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddAssetsModule(configuration);
}
