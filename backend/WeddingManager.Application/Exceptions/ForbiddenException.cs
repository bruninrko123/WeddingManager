namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Represents an authorization or policy denial for an authenticated actor (HTTP 403).
/// </summary>
public class ForbiddenException : AppException
{
    public ForbiddenException(
        string message,
        string errorCode = "forbidden",
        string title = "Forbidden",
        Exception? innerException = null)
        : base(message, statusCode: 403, errorCode, title, innerException)
    {
    }
}
