namespace Iats.Modules.Wab.Application;

public sealed record WabConnectionOptionDto(
    Guid Id,
    string ConnectionName,
    string Host,
    int Port,
    string DatabaseName,
    bool IsActive);
