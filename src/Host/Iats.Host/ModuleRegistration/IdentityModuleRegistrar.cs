using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Identity.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class IdentityModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Identity";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddIdentityModule(configuration);
}
