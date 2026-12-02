using Asp.Versioning;
using Iats.Modules.Notifications.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Iats.Modules.Notifications.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/notifications")]
[Authorize]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    [HttpPost("test-email")]
    public async Task<IActionResult> SendTestEmail(EmailMessage message, CancellationToken cancellationToken)
    {
        await notificationService.SendEmailAsync(message, cancellationToken);
        return Accepted();
    }
}
