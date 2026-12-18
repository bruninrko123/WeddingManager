using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Api.Exceptions.Handlers;

internal static class ExceptionHandlingHelper
{
    public const string AngularCorsPolicyName = "AngularPolicy";

    public static string GetTraceId(HttpContext httpContext)
        => Activity.Current?.Id ?? httpContext.TraceIdentifier;

    public static Guid? TryGetUserId(HttpContext httpContext)
    {
        var raw = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var userId) ? userId : null;
    }

    public static IReadOnlyList<DiagnosticEventDto> GetDiagnosticsSnapshot(HttpContext httpContext)
    {
        var collector = httpContext.RequestServices.GetService<IRequestDiagnostics>();
        return collector?.GetEvents() ?? [];
    }

    public static void ApplyStandardExtensions(
        ProblemDetails problemDetails,
        HttpContext httpContext,
        string errorCode,
        Guid errorId,
        string traceId)
    {
        problemDetails.Instance ??= httpContext.Request.Path;
        problemDetails.Extensions["errorCode"] = errorCode;
        problemDetails.Extensions["errorId"] = errorId.ToString("D");
        problemDetails.Extensions["traceId"] = traceId;
    }

    public static async Task WriteProblemDetailsAsync(
        HttpContext httpContext,
        ProblemDetails problemDetails,
        Exception? exception,
        CancellationToken cancellationToken)
    {
        var statusCode = problemDetails.Status ?? StatusCodes.Status500InternalServerError;
        httpContext.Response.StatusCode = statusCode;

        await EnsureCorsHeadersAsync(httpContext);

        var problemDetailsService = httpContext.RequestServices.GetService<IProblemDetailsService>();
        if (problemDetailsService is not null)
        {
            var wrote = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problemDetails,
                Exception = exception
            });

            if (wrote)
            {
                return;
            }
        }

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            problemDetails.GetType(),
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
    }

    private static async Task EnsureCorsHeadersAsync(HttpContext httpContext)
    {
        if (!httpContext.Request.Headers.ContainsKey("Origin")
            || httpContext.Response.Headers.ContainsKey("Access-Control-Allow-Origin"))
        {
            return;
        }

        var corsService = httpContext.RequestServices.GetService<ICorsService>();
        var policyProvider = httpContext.RequestServices.GetService<ICorsPolicyProvider>();
        if (corsService is null || policyProvider is null)
        {
            return;
        }

        var policy = await policyProvider.GetPolicyAsync(httpContext, AngularCorsPolicyName);
        if (policy is null)
        {
            return;
        }

        var corsResult = corsService.EvaluatePolicy(httpContext, policy);
        corsService.ApplyResult(corsResult, httpContext.Response);
    }
}
