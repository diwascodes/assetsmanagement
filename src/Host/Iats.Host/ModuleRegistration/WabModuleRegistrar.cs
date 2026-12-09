using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Wab.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class WabModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Wab";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddWabModule(configuration);
}
