namespace Iats.Modules.Identity.Application;

public sealed record WabMenuItemDefinition(
    string Code,
    string Name,
    string? Description,
    int SortOrder);

public sealed record WabMenuGroupDefinition(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<WabMenuItemDefinition> Items);

public interface IWabMenuDefinitionProvider
{
    Task<IReadOnlyList<WabMenuGroupDefinition>> GetMenuGroupsAsync(CancellationToken cancellationToken = default);
}
