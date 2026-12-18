using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;

namespace WeddingManager.Tests;

internal static class TestSupport
{
    public static DefaultHttpContext CreateHttpContext(
        string method = "POST",
        string path = "/api/test",
        Guid? userId = null,
        IRequestDiagnostics? diagnostics = null,
        string? traceId = null,
        string? origin = null)
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddProblemDetails();
        if (diagnostics is not null)
        {
            services.AddScoped(_ => diagnostics);
        }
        else
        {
            services.AddScoped<IRequestDiagnostics, RequestDiagnosticCollector>();
        }

        var provider = services.BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = provider
        };

        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            context.TraceIdentifier = traceId;
        }

        if (!string.IsNullOrWhiteSpace(origin))
        {
            context.Request.Headers["Origin"] = origin;
        }

        if (userId.HasValue)
        {
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())],
                authenticationType: "TestAuth");
            context.User = new ClaimsPrincipal(identity);
        }

        return context;
    }

    public static async Task<JsonElement> ReadResponseJsonAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        return doc.RootElement.Clone();
    }
}

internal sealed class ListLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
    }

    public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
}

internal sealed class FakeApplicationErrorStore : IApplicationErrorStore
{
    public List<ApplicationErrorRecordDto> SavedRecords { get; } = [];
    public Exception? ExceptionToThrow { get; init; }

    public Task SaveAsync(ApplicationErrorRecordDto record, CancellationToken cancellationToken = default)
    {
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        SavedRecords.Add(record);
        return Task.CompletedTask;
    }
}
