namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Canonical seed definitions for the WAB Metadata Schema (<c>wab_meta</c>):
/// the 4 lifecycle environments (DEV, QA, UAT, PROD) and the 22 supported PostgreSQL data types.
/// </summary>
public static class WabSeedCatalog
{
    public static readonly DateTimeOffset SeedTimestamp = new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<WabEnvironment> GetEnvironments() =>
    [
        WabEnvironment.CreateSeed(
            new Guid("10000000-0000-0000-0000-000000000001"),
            "DEV",
            "Development",
            "Sandbox and active schema design environment.",
            sortOrder: 1,
            isProduction: false,
            requiresApproval: false,
            badgeCssClass: "badge-dev",
            SeedTimestamp),
        WabEnvironment.CreateSeed(
            new Guid("10000000-0000-0000-0000-000000000002"),
            "QA",
            "QA",
            "Quality assurance and integration verification environment.",
            sortOrder: 2,
            isProduction: false,
            requiresApproval: false,
            badgeCssClass: "badge-qa",
            SeedTimestamp),
        WabEnvironment.CreateSeed(
            new Guid("10000000-0000-0000-0000-000000000003"),
            "UAT",
            "UAT",
            "User acceptance testing environment prior to production release.",
            sortOrder: 3,
            isProduction: false,
            requiresApproval: false,
            badgeCssClass: "badge-uat",
            SeedTimestamp),
        WabEnvironment.CreateSeed(
            new Guid("10000000-0000-0000-0000-000000000004"),
            "PROD",
            "Production",
            "Production environment requiring mandatory DBA/Reviewer approval.",
            sortOrder: 4,
            isProduction: true,
            requiresApproval: true,
            badgeCssClass: "badge-prod",
            SeedTimestamp)
    ];

    public static IReadOnlyList<WabDataType> GetDataTypes() =>
    [
        Dt("20000000-0000-0000-0000-000000000001", "SMALLINT",         "SMALLINT",         "Numeric",   false, null, null,     false, null, null, false, null, null, null, true,  "ALWAYS,BY DEFAULT", "number",         1),
        Dt("20000000-0000-0000-0000-000000000002", "INTEGER",          "INTEGER",          "Numeric",   false, null, null,     false, null, null, false, null, null, null, true,  "ALWAYS,BY DEFAULT", "number",         2),
        Dt("20000000-0000-0000-0000-000000000003", "BIGINT",           "BIGINT",           "Numeric",   false, null, null,     false, null, null, false, null, null, null, true,  "ALWAYS,BY DEFAULT", "number",         3),
        Dt("20000000-0000-0000-0000-000000000004", "NUMERIC",          "NUMERIC",          "Numeric",   false, null, null,     true,  12,   1000, true,  2,    0,    1000, false, null,                "number",         4),
        Dt("20000000-0000-0000-0000-000000000005", "DECIMAL",          "DECIMAL",          "Numeric",   false, null, null,     true,  12,   1000, true,  2,    0,    1000, false, null,                "number",         5),
        Dt("20000000-0000-0000-0000-000000000006", "REAL",             "REAL",             "Numeric",   false, null, null,     false, null, null, false, null, null, null, false, null,                "number",         6),
        Dt("20000000-0000-0000-0000-000000000007", "DOUBLE PRECISION", "DOUBLE PRECISION", "Numeric",   false, null, null,     false, null, null, false, null, null, null, false, null,                "number",         7),
        Dt("20000000-0000-0000-0000-000000000008", "CHAR",             "CHAR",             "Character", true,  1,    10485760, false, null, null, false, null, null, null, false, null,                "text",           8),
        Dt("20000000-0000-0000-0000-000000000009", "VARCHAR",          "VARCHAR",          "Character", true,  100,  10485760, false, null, null, false, null, null, null, false, null,                "text",           9),
        Dt("20000000-0000-0000-0000-000000000010", "TEXT",             "TEXT",             "Character", false, null, null,     false, null, null, false, null, null, null, false, null,                "textarea",       10),
        Dt("20000000-0000-0000-0000-000000000011", "DATE",             "DATE",             "Date/Time", false, null, null,     false, null, null, false, null, null, null, false, null,                "date",           11),
        Dt("20000000-0000-0000-0000-000000000012", "TIME",             "TIME",             "Date/Time", false, null, null,     false, null, null, false, null, null, null, false, null,                "time",           12),
        Dt("20000000-0000-0000-0000-000000000013", "TIMESTAMP",        "TIMESTAMP",        "Date/Time", false, null, null,     false, null, null, false, null, null, null, false, null,                "datetime-local", 13),
        Dt("20000000-0000-0000-0000-000000000014", "TIMESTAMPTZ",      "TIMESTAMPTZ",      "Date/Time", false, null, null,     false, null, null, false, null, null, null, false, null,                "datetime-local", 14),
        Dt("20000000-0000-0000-0000-000000000015", "BOOLEAN",          "BOOLEAN",          "Boolean",   false, null, null,     false, null, null, false, null, null, null, false, null,                "checkbox",       15),
        Dt("20000000-0000-0000-0000-000000000016", "BYTEA",            "BYTEA",            "Binary",    false, null, null,     false, null, null, false, null, null, null, false, null,                "file",           16),
        Dt("20000000-0000-0000-0000-000000000017", "UUID",             "UUID",             "UUID",      false, null, null,     false, null, null, false, null, null, null, false, null,                "text",           17),
        Dt("20000000-0000-0000-0000-000000000018", "JSON",             "JSON",             "JSON",      false, null, null,     false, null, null, false, null, null, null, false, null,                "json",           18),
        Dt("20000000-0000-0000-0000-000000000019", "JSONB",            "JSONB",            "JSON",      false, null, null,     false, null, null, false, null, null, null, false, null,                "json",           19),
        Dt("20000000-0000-0000-0000-000000000020", "XML",              "XML",              "XML",       false, null, null,     false, null, null, false, null, null, null, false, null,                "textarea",       20),
        Dt("20000000-0000-0000-0000-000000000021", "TEXT[]",           "TEXT[]",           "Array",     false, null, null,     false, null, null, false, null, null, null, false, null,                "text",           21),
        Dt("20000000-0000-0000-0000-000000000022", "INTEGER[]",        "INTEGER[]",        "Array",     false, null, null,     false, null, null, false, null, null, null, false, null,                "text",           22)
    ];

    private static WabDataType Dt(
        string id,
        string typeName,
        string pgKeyword,
        string category,
        bool supportsLength,
        int? defaultLength,
        int? maxLength,
        bool supportsPrecision,
        int? defaultPrecision,
        int? maxPrecision,
        bool supportsScale,
        int? defaultScale,
        int? minScale,
        int? maxScale,
        bool supportsIdentity,
        string? allowedIdentityModes,
        string uiInputHint,
        int sortOrder) =>
        WabDataType.CreateSeed(
            new Guid(id),
            typeName,
            pgKeyword,
            category,
            supportsLength,
            defaultLength,
            maxLength,
            supportsPrecision,
            defaultPrecision,
            maxPrecision,
            supportsScale,
            defaultScale,
            minScale,
            maxScale,
            supportsIdentity,
            allowedIdentityModes,
            uiInputHint,
            sortOrder,
            SeedTimestamp);
}
