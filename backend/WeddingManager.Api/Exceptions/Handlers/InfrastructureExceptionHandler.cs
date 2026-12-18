using System.Net;
using System.Net.Sockets;
using Amazon.Runtime;
using Amazon.S3;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Api.Exceptions.Handlers;

/// <summary>
/// Singleton handler for AWS S3, PostgreSQL/EF Core, and MailKit SMTP infrastructure exceptions.
/// </summary>
public sealed class InfrastructureExceptionHandler : Microsoft.AspNetCore.Diagnostics.IExceptionHandler
{
    private static readonly HashSet<string> S3ConfigErrorCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "AccessDenied",
        "InvalidAccessKeyId",
        "SignatureDoesNotMatch",
        "NoSuchBucket",
        "PermanentRedirect",
        "ExpiredToken",
        "InvalidToken",
        "AccountProblem",
        "AllAccessDisabled"
    };

    private static readonly HashSet<string> S3TransientErrorCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "RequestTimeout",
        "SlowDown",
        "ServiceUnavailable",
        "InternalError"
    };

    private readonly IApplicationErrorStore _errorStore;
    private readonly ILogger<InfrastructureExceptionHandler> _logger;

    public InfrastructureExceptionHandler(
        IApplicationErrorStore errorStore,
        ILogger<InfrastructureExceptionHandler> logger)
    {
        _errorStore = errorStore;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var classification = Classify(exception);
        if (classification is null)
        {
            return false;
        }

        var errorId = Guid.NewGuid();
        var traceId = ExceptionHandlingHelper.GetTraceId(httpContext);
        var userId = ExceptionHandlingHelper.TryGetUserId(httpContext);
        var method = httpContext.Request.Method;
        var path = httpContext.Request.Path.Value ?? string.Empty;

        if (classification.Value.StatusCode >= 500)
        {
            _logger.LogError(
                exception,
                "Infrastructure failure handled. ErrorId={ErrorId}, TraceId={TraceId}, ErrorCode={ErrorCode}, InfrastructureErrorCode={InfrastructureErrorCode}, StatusCode={StatusCode}, HttpMethod={HttpMethod}, RequestPath={RequestPath}, UserId={UserId}",
                errorId,
                traceId,
                classification.Value.ErrorCode,
                classification.Value.InfrastructureErrorCode ?? "none",
                classification.Value.StatusCode,
                method,
                path,
                userId);

            var record = new ApplicationErrorRecordDto
            {
                ErrorId = errorId,
                TraceId = traceId,
                OccurredAt = DateTime.UtcNow,
                ExceptionType = exception.GetType().FullName ?? exception.GetType().Name,
                ErrorCode = classification.Value.ErrorCode,
                Title = classification.Value.Title,
                HttpStatusCode = classification.Value.StatusCode,
                HttpMethod = method,
                RequestPath = path,
                UserId = userId,
                Message = exception.Message,
                StackTrace = exception.ToString(),
                Diagnostics = ExceptionHandlingHelper.GetDiagnosticsSnapshot(httpContext)
            };

            await _errorStore.SaveAsync(record, CancellationToken.None);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Infrastructure conflict/client error handled. ErrorId={ErrorId}, TraceId={TraceId}, ErrorCode={ErrorCode}, InfrastructureErrorCode={InfrastructureErrorCode}, StatusCode={StatusCode}, HttpMethod={HttpMethod}, RequestPath={RequestPath}, UserId={UserId}",
                errorId,
                traceId,
                classification.Value.ErrorCode,
                classification.Value.InfrastructureErrorCode ?? "none",
                classification.Value.StatusCode,
                method,
                path,
                userId);
        }

        var problemDetails = new ProblemDetails
        {
            Status = classification.Value.StatusCode,
            Title = classification.Value.Title,
            Detail = classification.Value.Detail
        };

        ExceptionHandlingHelper.ApplyStandardExtensions(
            problemDetails,
            httpContext,
            classification.Value.ErrorCode,
            errorId,
            traceId);

        await ExceptionHandlingHelper.WriteProblemDetailsAsync(
            httpContext,
            problemDetails,
            exception,
            cancellationToken);

        return true;
    }

    private static InfrastructureClassification? Classify(Exception exception)
    {
        return exception switch
        {
            AmazonS3Exception s3Ex => ClassifyS3Exception(s3Ex),
            AmazonClientException clientEx => ClassifyAwsClientException(clientEx),
            DbUpdateConcurrencyException => new InfrastructureClassification(
                StatusCodes.Status409Conflict,
                "concurrency_conflict",
                "Concurrency conflict",
                "The record was modified by another request. Please refresh and try again.",
                null),
            DbUpdateException dbUpdateEx => ClassifyDbUpdateException(dbUpdateEx),
            NpgsqlException npgsqlEx => ClassifyNpgsqlException(npgsqlEx),
            TimeoutException => new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "database_unavailable",
                "Database unavailable",
                "The operation timed out. Please try again shortly.",
                nameof(TimeoutException)),
            AuthenticationException => new InfrastructureClassification(
                StatusCodes.Status500InternalServerError,
                "email_configuration_error",
                "Email configuration error",
                "Email delivery is temporarily misconfigured.",
                nameof(AuthenticationException)),
            SmtpCommandException smtpCommandEx => ClassifySmtpCommandException(smtpCommandEx),
            SmtpProtocolException => new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "email_delivery_unavailable",
                "Email delivery unavailable",
                "Email delivery is temporarily unavailable. Please try again shortly.",
                nameof(SmtpProtocolException)),
            _ => null
        };
    }

    private static InfrastructureClassification ClassifyS3Exception(AmazonS3Exception ex)
    {
        var infraCode = string.IsNullOrWhiteSpace(ex.ErrorCode)
            ? ex.StatusCode.ToString()
            : ex.ErrorCode;

        if ((!string.IsNullOrWhiteSpace(ex.ErrorCode) && S3ConfigErrorCodes.Contains(ex.ErrorCode))
            || ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            return new InfrastructureClassification(
                StatusCodes.Status500InternalServerError,
                "storage_configuration_error",
                "Storage configuration error",
                "File storage is temporarily misconfigured. Please contact support if the problem persists.",
                infraCode);
        }

        if (ex.StatusCode == HttpStatusCode.NotFound
            || string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase))
        {
            return new InfrastructureClassification(
                StatusCodes.Status404NotFound,
                "storage_object_not_found",
                "Storage object not found",
                "The requested file could not be found.",
                infraCode);
        }

        if ((!string.IsNullOrWhiteSpace(ex.ErrorCode) && S3TransientErrorCodes.Contains(ex.ErrorCode))
            || ex.StatusCode == HttpStatusCode.TooManyRequests
            || (int)ex.StatusCode >= 500
            || HasInnerException<HttpRequestException>(ex)
            || HasInnerException<TimeoutException>(ex))
        {
            return new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "storage_unavailable",
                "Storage service unavailable",
                "File storage is temporarily unavailable. Please try again shortly.",
                infraCode);
        }

        return new InfrastructureClassification(
            StatusCodes.Status500InternalServerError,
            "storage_error",
            "Storage error",
            "An unexpected error occurred while accessing file storage.",
            infraCode);
    }

    private static InfrastructureClassification ClassifyAwsClientException(AmazonClientException ex)
    {
        if (HasInnerException<HttpRequestException>(ex) || HasInnerException<TimeoutException>(ex))
        {
            return new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "storage_unavailable",
                "Storage service unavailable",
                "File storage is temporarily unavailable. Please try again shortly.",
                ex.GetType().Name);
        }

        var message = ex.Message ?? string.Empty;
        if (message.Contains("credential", StringComparison.OrdinalIgnoreCase)
            || message.Contains("region", StringComparison.OrdinalIgnoreCase)
            || message.Contains("endpoint", StringComparison.OrdinalIgnoreCase)
            || message.Contains("access key", StringComparison.OrdinalIgnoreCase))
        {
            return new InfrastructureClassification(
                StatusCodes.Status500InternalServerError,
                "storage_configuration_error",
                "Storage configuration error",
                "File storage is temporarily misconfigured. Please contact support if the problem persists.",
                ex.GetType().Name);
        }

        return new InfrastructureClassification(
            StatusCodes.Status503ServiceUnavailable,
            "storage_unavailable",
            "Storage service unavailable",
            "File storage is temporarily unavailable. Please try again shortly.",
            ex.GetType().Name);
    }

    private static InfrastructureClassification ClassifyDbUpdateException(DbUpdateException ex)
    {
        var pgEx = FindInnerException<PostgresException>(ex);
        if (pgEx is not null)
        {
            return ClassifyPostgresException(pgEx);
        }

        var npgsqlEx = FindInnerException<NpgsqlException>(ex);
        if (npgsqlEx is not null)
        {
            return ClassifyNpgsqlException(npgsqlEx);
        }

        if (HasInnerException<TimeoutException>(ex))
        {
            return new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "database_unavailable",
                "Database unavailable",
                "The database is temporarily unavailable. Please try again shortly.",
                nameof(TimeoutException));
        }

        return new InfrastructureClassification(
            StatusCodes.Status500InternalServerError,
            "database_error",
            "Database error",
            "A database error occurred while saving your changes.",
            ex.GetType().Name);
    }

    private static InfrastructureClassification ClassifyNpgsqlException(NpgsqlException ex)
    {
        if (ex is PostgresException pgEx)
        {
            return ClassifyPostgresException(pgEx);
        }

        if (ex.IsTransient
            || HasInnerException<SocketException>(ex)
            || HasInnerException<TimeoutException>(ex)
            || HasInnerException<IOException>(ex))
        {
            return new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "database_unavailable",
                "Database unavailable",
                "The database is temporarily unavailable. Please try again shortly.",
                ex.SqlState ?? ex.GetType().Name);
        }

        return new InfrastructureClassification(
            StatusCodes.Status500InternalServerError,
            "database_error",
            "Database error",
            "A database error occurred while processing your request.",
            ex.SqlState ?? ex.GetType().Name);
    }

    private static InfrastructureClassification ClassifyPostgresException(PostgresException pgEx)
    {
        if (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return new InfrastructureClassification(
                StatusCodes.Status409Conflict,
                "duplicate_record",
                "Duplicate record",
                "A conflicting record already exists.",
                pgEx.SqlState);
        }

        if (pgEx.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return new InfrastructureClassification(
                StatusCodes.Status400BadRequest,
                "invalid_reference",
                "Invalid reference",
                "One or more referenced records do not exist.",
                pgEx.SqlState);
        }

        if (pgEx.IsTransient || HasInnerException<TimeoutException>(pgEx))
        {
            return new InfrastructureClassification(
                StatusCodes.Status503ServiceUnavailable,
                "database_unavailable",
                "Database unavailable",
                "The database is temporarily unavailable. Please try again shortly.",
                pgEx.SqlState);
        }

        return new InfrastructureClassification(
            StatusCodes.Status500InternalServerError,
            "database_error",
            "Database error",
            "A database error occurred while saving your changes.",
            pgEx.SqlState);
    }

    private static InfrastructureClassification ClassifySmtpCommandException(SmtpCommandException ex)
    {
        var code = (int)ex.StatusCode;
        var infraCode = $"{ex.ErrorCode}:{(int)ex.StatusCode}";

        if (code is 530 or 534 or 535)
        {
            return new InfrastructureClassification(
                StatusCodes.Status500InternalServerError,
                "email_configuration_error",
                "Email configuration error",
                "Email delivery is temporarily misconfigured.",
                infraCode);
        }

        return new InfrastructureClassification(
            StatusCodes.Status503ServiceUnavailable,
            "email_delivery_unavailable",
            "Email delivery unavailable",
            "Email delivery is temporarily unavailable. Please try again shortly.",
            infraCode);
    }

    private static bool HasInnerException<T>(Exception ex) where T : Exception
        => FindInnerException<T>(ex) is not null;

    private static T? FindInnerException<T>(Exception ex) where T : Exception
    {
        var current = ex;
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }
            current = current.InnerException;
        }
        return null;
    }

    private readonly record struct InfrastructureClassification(
        int StatusCode,
        string ErrorCode,
        string Title,
        string Detail,
        string? InfrastructureErrorCode);
}
