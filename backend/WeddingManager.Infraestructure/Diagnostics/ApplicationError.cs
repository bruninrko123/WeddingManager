namespace WeddingManager.Infraestructure.Diagnostics;

/// <summary>
/// Persisted diagnostic record for infrastructure and unexpected server errors stored in PostgreSQL.
/// </summary>
public class ApplicationError
{
    public Guid Id { get; set; }
    public Guid ErrorId { get; set; }
    public string TraceId { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public string ExceptionType { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int HttpStatusCode { get; set; }
    public string HttpMethod { get; set; } = string.Empty;
    public string RequestPath { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string DiagnosticsJson { get; set; } = "[]";
}
