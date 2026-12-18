using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Api.Exceptions.Handlers;

/// <summary>
/// Catch-all singleton fallback handler for unexpected unhandled exceptions.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private const string ErrorCode = "internal_server_error";
    private const string SafeTitle = "An unexpected error occurred";
    private const string SafeDetail = "An unexpected error occurred while processing your request. Please try again later.";

    private readonly IApplicationErrorStore _errorStore;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IApplicationErrorStore errorStore,
        ILogger<GlobalExceptionHandler> logger)
    {
        _errorStore = errorStore;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var errorId = Guid.NewGuid();
        var traceId = ExceptionHandlingHelper.GetTraceId(httpContext);
        var userId = ExceptionHandlingHelper.TryGetUserId(httpContext);
        var method = httpContext.Request.Method;
        var path = httpContext.Request.Path.Value ?? string.Empty;

        _logger.LogError(
            exception,
            "Unhandled exception captured by GlobalExceptionHandler. ErrorId={ErrorId}, TraceId={TraceId}, ErrorCode={ErrorCode}, HttpMethod={HttpMethod}, RequestPath={RequestPath}, UserId={UserId}",
            errorId,
            traceId,
            ErrorCode,
            method,
            path,
            userId);

        var record = new ApplicationErrorRecordDto
        {
            ErrorId = errorId,
            TraceId = traceId,
            OccurredAt = DateTime.UtcNow,
            ExceptionType = exception.GetType().FullName ?? exception.GetType().Name,
            ErrorCode = ErrorCode,
            Title = SafeTitle,
            HttpStatusCode = StatusCodes.Status500InternalServerError,
            HttpMethod = method,
            RequestPath = path,
            UserId = userId,
            Message = exception.Message,
            StackTrace = exception.ToString(),
            Diagnostics = ExceptionHandlingHelper.GetDiagnosticsSnapshot(httpContext)
        };

        await _errorStore.SaveAsync(record, CancellationToken.None);

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = SafeTitle,
            Detail = SafeDetail
        };

        ExceptionHandlingHelper.ApplyStandardExtensions(
            problemDetails,
            httpContext,
            ErrorCode,
            errorId,
            traceId);

        await ExceptionHandlingHelper.WriteProblemDetailsAsync(
            httpContext,
            problemDetails,
            exception,
            cancellationToken);

        return true;
    }
}
