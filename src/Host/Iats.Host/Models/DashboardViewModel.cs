using Iats.Modules.Wab.Application;

namespace Iats.Host.Models;

public sealed record DashboardViewModel(
    WabDashboardAssetSummaryDto Summary,
    string? LoadWarning = null);
