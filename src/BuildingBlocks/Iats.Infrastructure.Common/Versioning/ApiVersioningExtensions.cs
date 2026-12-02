using Asp.Versioning;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Infrastructure.Common.Versioning;

public static class ApiVersioningExtensions
{
    public static IServiceCollection AddAppApiVersioning(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1.0);
                options.AssumeDefaultVersionWhenUnspecified = true; 
                options.ReportApiVersions = true;
            })
            .AddMvc();

        return services;
    }
}
