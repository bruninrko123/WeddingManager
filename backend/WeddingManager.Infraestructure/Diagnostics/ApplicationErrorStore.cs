using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Infraestructure.Diagnostics;

/// <summary>
/// Best-effort error persistence store that writes <see cref="ApplicationError"/> rows using an independent
/// <see cref="AppDbContext"/> instance so failed/rolled-back request contexts never interfere with error logging.
/// </summary>
public sealed partial class ApplicationErrorStore : IApplicationErrorStore
{
    private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly DbContextOptions<AppDbContext> _dbContextOptions;
    private readonly ILogger<ApplicationErrorStore> _logger;

    public ApplicationErrorStore(
        DbContextOptions<AppDbContext> dbContextOptions,
        ILogger<ApplicationErrorStore> logger)
    {
        _dbContextOptions = dbContextOptions;
        _logger = logger;
    }

    public async Task SaveAsync(ApplicationErrorRecordDto record, CancellationToken cancellationToken = default)
    {
        if (record is null)
        {
            return;
        }

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(SaveTimeout);

            var entity = new ApplicationError
            {
                Id = Guid.NewGuid(),
                ErrorId = record.ErrorId,
                TraceId = Truncate(record.TraceId, 128),
                OccurredAt = record.OccurredAt == default ? DateTime.UtcNow : DateTime.SpecifyKind(record.OccurredAt, DateTimeKind.Utc),
                ExceptionType = Truncate(record.ExceptionType, 256),
                ErrorCode = Truncate(record.ErrorCode, 100),
                Title = Truncate(record.Title, 200),
                HttpStatusCode = record.HttpStatusCode,
                HttpMethod = Truncate(record.HttpMethod, 16),
                RequestPath = Truncate(record.RequestPath, 500),
                UserId = record.UserId,
                Message = Truncate(SanitizeMessage(record.Message), 2000),
                StackTrace = record.StackTrace is null ? null : Truncate(SanitizeMessage(record.StackTrace), 8000),
                DiagnosticsJson = SerializeDiagnostics(record.Diagnostics)
            };

            await using var dbContext = new AppDbContext(_dbContextOptions);
            dbContext.ApplicationErrors.Add(entity);
            await dbContext.SaveChangesAsync(timeoutCts.Token);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to persist ApplicationError {ErrorId} (TraceId: {TraceId}) to PostgreSQL.",
                record.ErrorId,
                record.TraceId);
        }
    }

    private static string SerializeDiagnostics(IReadOnlyList<DiagnosticEventDto>? diagnostics)
    {
        if (diagnostics is null || diagnostics.Count == 0)
        {
            return "[]";
        }

        try
        {
            return JsonSerializer.Serialize(diagnostics, SerializerOptions);
        }
        catch
        {
            return "[]";
        }
    }

    private static string SanitizeMessage(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = BearerTokenRegex().Replace(value, "Bearer [REDACTED]");
        sanitized = ConnectionSecretRegex().Replace(sanitized, "$1=[REDACTED]");
        return sanitized;
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"(Password|Pwd|Secret|Token|ApiKey|AccessKey|SecretKey)\s*=\s*[^;\r\n]+", RegexOptions.IgnoreCase)]
    private static partial Regex ConnectionSecretRegex();
}
