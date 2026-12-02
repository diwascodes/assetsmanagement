using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Reporting.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class ReportingModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Reporting";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddReportingModule();
}
