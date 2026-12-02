namespace Iats.Infrastructure.Common.ErrorHandling;

public sealed class NotFoundException(string message) : Exception(message);
