using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Infrastructure.Common.Modules;

public interface IModuleRegistrar
{
    string ModuleName { get; }
    void AddModule(IServiceCollection services, IConfiguration configuration);
}
