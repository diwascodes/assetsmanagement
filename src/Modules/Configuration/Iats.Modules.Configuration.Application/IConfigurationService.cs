namespace Iats.Modules.Configuration.Application;

public interface IConfigurationService
{
    Task<IReadOnlyList<ConfigurationSettingDto>> GetAllAsync(CancellationToken cancellationToken = default);
}
