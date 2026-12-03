using Iats.Modules.Configuration.Application;

namespace Iats.Modules.Configuration.Infrastructure;

public sealed class ConfigurationUnitOfWork(ConfigurationDbContext dbContext) : IConfigurationUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
