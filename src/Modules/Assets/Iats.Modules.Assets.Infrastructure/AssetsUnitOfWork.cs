using Iats.SharedKernel;

namespace Iats.Modules.Assets.Infrastructure;

public sealed class AssetsUnitOfWork(AssetsDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
