using Microsoft.Extensions.DependencyInjection;
namespace Iats.Infrastructure.Common.Caching;

public static class CachingExtensions
{
    public static IServiceCollection AddAppCaching(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        return services;
    }
}
