namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Represents a missing resource (HTTP 404).
/// </summary>
public class NotFoundException : AppException
{
    public NotFoundException(
        string message,
        string errorCode = "resource_not_found",
        string title = "Resource not found",
        Exception? innerException = null)
        : base(message, statusCode: 404, errorCode, title, innerException)
    {
    }
}
