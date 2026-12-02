namespace Iats.Modules.Reporting.Application;

public interface IReportingService
{
    Task<ReportSummaryDto> GenerateAssetsSummaryAsync(CancellationToken cancellationToken = default);
}
