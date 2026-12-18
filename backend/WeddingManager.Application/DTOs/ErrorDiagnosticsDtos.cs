namespace WeddingManager.Application.DTOs;

/// <summary>
/// Immutable snapshot of a single diagnostic event recorded during a request.
/// </summary>
public sealed record DiagnosticEventDto
{
    public int Sequence { get; init; }
    public DateTime TimestampUtc { get; init; }
    public string Operation { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public IReadOnlyDictionary<string, object?>? Metadata { get; init; }
}

/// <summary>
/// Transport record passed to <see cref="Interfaces.IApplicationErrorStore"/> when persisting unhandled or 5xx errors.
/// </summary>
public sealed record ApplicationErrorRecordDto
{
    public Guid ErrorId { get; init; }
    public string TraceId { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; }
    public string ExceptionType { get; init; } = string.Empty;
    public string ErrorCode { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public int HttpStatusCode { get; init; }
    public string HttpMethod { get; init; } = string.Empty;
    public string RequestPath { get; init; } = string.Empty;
    public Guid? UserId { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? StackTrace { get; init; }
    public IReadOnlyList<DiagnosticEventDto> Diagnostics { get; init; } = [];
}
