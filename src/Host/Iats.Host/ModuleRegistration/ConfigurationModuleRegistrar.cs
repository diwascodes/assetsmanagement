using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Configuration.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class ConfigurationModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Configuration";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddConfigurationModule(configuration);
}
