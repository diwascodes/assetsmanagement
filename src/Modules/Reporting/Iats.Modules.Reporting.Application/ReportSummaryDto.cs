namespace Iats.Modules.Reporting.Application;

public sealed record ReportSummaryDto(int TotalAssets, int ActiveAssets, DateTimeOffset GeneratedAt);
