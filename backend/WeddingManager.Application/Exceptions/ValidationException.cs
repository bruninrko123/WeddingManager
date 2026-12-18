using System.Collections.ObjectModel;

namespace WeddingManager.Application.Exceptions;

/// <summary>
/// Represents input or business rule validation failure (HTTP 400).
/// </summary>
public class ValidationException : AppException
{
    public ValidationException(
        string message,
        IReadOnlyDictionary<string, string[]>? errors = null,
        string errorCode = "validation_error",
        string title = "Validation failed",
        Exception? innerException = null)
        : base(message, statusCode: 400, errorCode, title, innerException)
    {
        if (errors is { Count: > 0 })
        {
            var copy = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, messages) in errors)
            {
                copy[key] = messages?.ToArray() ?? [];
            }

            Errors = new ReadOnlyDictionary<string, string[]>(copy);
        }
    }

    public IReadOnlyDictionary<string, string[]>? Errors { get; }
}
