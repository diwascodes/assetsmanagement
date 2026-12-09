namespace Iats.Modules.Wab.Application;

/// <summary>
/// Permission constants for the WAB Studio module aligned with FRS Section 2.1.
/// </summary>
public static class WabPermissions
{
    public const string Read = "wab.read";
    public const string ManageConnections = "wab.connections.manage";
    public const string ManageSchemas = "wab.schemas.manage";
    public const string DesignTables = "wab.tables.design";
    public const string ManualEditSql = "wab.sql.manual_edit";
    public const string ExecuteDdl = "wab.ddl.execute";
    public const string ExecuteProdDdl = "wab.ddl.execute_prod";
    public const string ApproveChanges = "wab.changes.approve";
    public const string ManageSettings = "wab.settings.manage";
}
