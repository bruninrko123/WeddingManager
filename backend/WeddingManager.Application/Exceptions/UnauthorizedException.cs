namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Represents an unauthenticated or invalid-credentials failure (HTTP 401).
/// </summary>
public class UnauthorizedException : AppException
{
    public UnauthorizedException(
        string message,
        string errorCode = "unauthorized",
        string title = "Unauthorized",
        Exception? innerException = null)
        : base(message, statusCode: 401, errorCode, title, innerException)
    {
    }
}
