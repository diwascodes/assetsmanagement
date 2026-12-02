using Iats.Modules.Notifications.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Iats.Modules.Notifications.Infrastructure;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services)
    {
        services.AddScoped<INotificationService, LoggingEmailSender>();
        return services;
    }
}
