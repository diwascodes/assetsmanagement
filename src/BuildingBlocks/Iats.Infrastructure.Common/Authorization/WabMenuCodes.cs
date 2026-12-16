using System.Security.Cryptography;
using System.Text;

namespace Iats.Infrastructure.Common.Authorization;

/// <summary>
/// Canonical module and submodule permission codes for WAB-generated menus.
/// </summary>
public static class WabMenuCodes
{
    public const string ItAssets = "IT_ASSETS";
    public const string NonItAssets = "NON_IT_ASSETS";
    public const string Lookup = "LOOKUP";
    public const string WabStudio = "WAB_STUDIO";

    public const string TableDesigner = "WAB_TABLE_DESIGNER";
    public const string TableFormDesigner = "WAB_FORM_DESIGNER";

    public static readonly IReadOnlySet<string> ManagedModuleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ItAssets,
        NonItAssets,
        Lookup,
        WabStudio
    };

    public static string ForTable(string tableName)
    {
        var normalized = PermissionClaims.NormalizeCode(tableName);
        if (normalized.Length <= 50)
            return normalized;

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        var suffix = Convert.ToHexString(hashBytes)[..8];
        return $"{normalized[..41]}_{suffix}";
    }

    public static string ResolveModuleCode(bool isLookup, string? assetCategory)
    {
        if (isLookup)
            return Lookup;

        if (!string.IsNullOrWhiteSpace(assetCategory))
        {
            var trimmed = assetCategory.Trim();
            if (string.Equals(trimmed, "IT Assets", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "IT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "IT Asset", StringComparison.OrdinalIgnoreCase))
            {
                return ItAssets;
            }

            if (string.Equals(trimmed, "Non-IT Assets", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Non-IT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Non IT", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Non IT Assets", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Non-IT Asset", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Non IT Asset", StringComparison.OrdinalIgnoreCase))
            {
                return NonItAssets;
            }
        }

        return WabStudio;
    }
}
