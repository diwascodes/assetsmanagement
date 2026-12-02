using Iats.Infrastructure.Common.Authorization;
using Iats.Modules.Reporting.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Reporting.Infrastructure;

public static class ReportingModule
{
    public static IServiceCollection AddReportingModule(this IServiceCollection services)
    {
        services.AddScoped<IReportingService, NoOpReportingService>();
        services.AddPermissionPolicy(ReportingPermissions.View);
        return services;
    }
}
