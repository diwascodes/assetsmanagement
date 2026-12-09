namespace Iats.Modules.Wab.Application;

public sealed record WabConnectionOptionDto(
    Guid Id,
    string ConnectionName,
    string EnvironmentCode,
    string Host,
    int Port,
    string DatabaseName,
    bool IsActive);

public sealed record WabSchemaItemDto(
    Guid Id,
    Guid ConnectionId,
    string ConnectionName,
    string EnvironmentCode,
    string SchemaName,
    string DisplayName,
    string ApplicationModule,
    string? Description,
    string Status,
    bool IsSystem,
    bool IsActive,
    int TableCount,
    DateTimeOffset CreatedAt);

public sealed record CreateWabSchemaRequest(
    Guid? ConnectionId,
    string SchemaName,
    string DisplayName,
    string ApplicationModule,
    string? Description,
    bool CreatePhysicalSchema = true);

public sealed record CreateWabSchemaResultDto(
    WabSchemaItemDto Schema,
    bool PhysicalSchemaCreated,
    string Message);
