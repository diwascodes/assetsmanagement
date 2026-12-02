using Iats.Modules.Notifications.Application;
using Microsoft.Extensions.Logging;

namespace Iats.Modules.Notifications.Infrastructure;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : INotificationService
{
    public Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Notifications module is a stub — would send email to {To} with subject '{Subject}'.",
            message.To, message.Subject);

        return Task.CompletedTask;
    }
}
