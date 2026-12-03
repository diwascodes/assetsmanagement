using Iats.Modules.Configuration.Application;

namespace Iats.Modules.Configuration.Api.Models;

public sealed record LookupValuesIndexViewModel(
    IReadOnlyList<LookupValueDto> Items,
    IReadOnlyList<string> LookupTypes,
    string? SelectedLookupType,
    bool ActiveOnly);
