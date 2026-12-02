using Iats.Infrastructure.Common.Modules;
using Iats.Modules.Notifications.Infrastructure;

namespace Iats.Host.ModuleRegistration;

public sealed class NotificationsModuleRegistrar : IModuleRegistrar
{
    public string ModuleName => "Notifications";

    public void AddModule(IServiceCollection services, IConfiguration configuration) =>
        services.AddNotificationsModule();
}
