using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.Exceptions;

namespace WeddingManager.Api.Exceptions.Handlers;

/// <summary>
/// Singleton handler that translates expected <see cref="AppException"/> instances into RFC 9457 ProblemDetails responses.
/// </summary>
public sealed class ApplicationExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApplicationExceptionHandler> _logger;

    public ApplicationExceptionHandler(ILogger<ApplicationExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not AppException appException)
        {
            return false;
        }

        var errorId = Guid.NewGuid();
        var traceId = ExceptionHandlingHelper.GetTraceId(httpContext);
        var userId = ExceptionHandlingHelper.TryGetUserId(httpContext);

        _logger.LogWarning(
            "Application exception handled. ErrorId={ErrorId}, TraceId={TraceId}, ErrorCode={ErrorCode}, StatusCode={StatusCode}, HttpMethod={HttpMethod}, RequestPath={RequestPath}, UserId={UserId}, Message={Message}",
            errorId,
            traceId,
            appException.ErrorCode,
            appException.StatusCode,
            httpContext.Request.Method,
            httpContext.Request.Path.Value ?? string.Empty,
            userId,
            appException.Message);

        ProblemDetails problemDetails;
        if (appException is ValidationException validationException && validationException.Errors is { Count: > 0 })
        {
            var validationErrors = validationException.Errors
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase);

            problemDetails = new ValidationProblemDetails(validationErrors)
            {
                Status = appException.StatusCode,
                Title = appException.Title,
                Detail = appException.Message
            };
        }
        else
        {
            problemDetails = new ProblemDetails
            {
                Status = appException.StatusCode,
                Title = appException.Title,
                Detail = appException.Message
            };
        }

        ExceptionHandlingHelper.ApplyStandardExtensions(
            problemDetails,
            httpContext,
            appException.ErrorCode,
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
