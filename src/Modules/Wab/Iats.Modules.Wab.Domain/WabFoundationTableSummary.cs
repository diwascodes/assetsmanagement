namespace Iats.Modules.Wab.Domain;

/// <summary>
/// Summary metadata and row count for a foundational WAB metadata table.
/// </summary>
public sealed record WabFoundationTableSummary(
    string SchemaName,
    string TableName,
    string Purpose,
    int RowCount);
