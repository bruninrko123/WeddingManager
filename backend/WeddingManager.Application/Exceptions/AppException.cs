namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Base class for expected application-level domain and workflow exceptions mapped to HTTP ProblemDetails.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(
        string message,
        int statusCode,
        string errorCode,
        string title,
        Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Title = title;
    }

    public int StatusCode { get; }
    public string ErrorCode { get; }
    public string Title { get; }
}
