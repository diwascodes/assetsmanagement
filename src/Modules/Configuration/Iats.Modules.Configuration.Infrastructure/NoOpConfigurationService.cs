using Iats.Modules.Configuration.Application;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Configuration.Infrastructure;

public sealed class NoOpConfigurationService(ILogger<NoOpConfigurationService> logger) : IConfigurationService
{
    public Task<IReadOnlyList<ConfigurationSettingDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Configuration module is a stub — returning an empty settings list.");
        return Task.FromResult<IReadOnlyList<ConfigurationSettingDto>>([]);
    }
}
