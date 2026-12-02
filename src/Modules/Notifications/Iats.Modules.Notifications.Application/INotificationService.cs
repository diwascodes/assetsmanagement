namespace Iats.Modules.Notifications.Application;

public interface INotificationService
{
    Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
