namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Represents a state or uniqueness conflict (HTTP 409).
/// </summary>
public class ConflictException : AppException
{
    public ConflictException(
        string message,
        string errorCode = "conflict",
        string title = "Conflict",
        Exception? innerException = null)
        : base(message, statusCode: 409, errorCode, title, innerException)
    {
    }
}
