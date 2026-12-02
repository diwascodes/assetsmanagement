using Iats.Modules.Reporting.Application;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Reporting.Infrastructure;

public sealed class NoOpReportingService(ILogger<NoOpReportingService> logger) : IReportingService
{
    public Task<ReportSummaryDto> GenerateAssetsSummaryAsync(CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Reporting module is a stub — returning a placeholder summary.");
        return Task.FromResult(new ReportSummaryDto(TotalAssets: 0, ActiveAssets: 0, DateTimeOffset.UtcNow));
    }
}
