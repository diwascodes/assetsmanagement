using Microsoft.AspNetCore.Builder;
using Serilog;

namespace Iats.Infrastructure.Common.Logging;

public static class SerilogBootstrapper
{
    public static WebApplicationBuilder UseAppSerilog(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, configuration) =>
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithEnvironmentName()
                .Enrich.WithThreadId());

        return builder;
    }
}
