namespace Iats.Modules.Notifications.Application;

public sealed record EmailMessage(string To, string Subject, string Body);
