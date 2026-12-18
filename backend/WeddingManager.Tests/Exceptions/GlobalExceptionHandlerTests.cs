using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WeddingManager.Api.Exceptions.Handlers;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.DTOs;
using WeddingManager.Infraestructure.Diagnostics;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Tests.Exceptions;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_LogsPersistsDiagnosticsInIndependentDbContext_AndReturnsSafe500ProblemDetails()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"ErrorStoreTest_{Guid.NewGuid()}")
            .Options;

        var storeLogger = new ListLogger<ApplicationErrorStore>();
        var store = new ApplicationErrorStore(options, storeLogger);
        var handlerLogger = new ListLogger<GlobalExceptionHandler>();
        var handler = new GlobalExceptionHandler(store, handlerLogger);

        var diagnostics = new RequestDiagnosticCollector();
        diagnostics.Record("AwsUploadStarted", "Uploading image", new { token = "secret-jwt", entity = "WeddingImage" });

        var userId = Guid.NewGuid();
        var context = TestSupport.CreateHttpContext(
            method: "POST",
            path: "/api/weddings/111/images/upload",
            userId: userId,
            diagnostics: diagnostics,
            traceId: "trace-global-500");

        var exception = new InvalidOperationException("Unhandled bug with Password=super-secret");

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);

        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal(500, body.GetProperty("status").GetInt32());
        Assert.Equal("internal_server_error", body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-global-500", body.GetProperty("traceId").GetString());
        Assert.True(Guid.TryParse(body.GetProperty("errorId").GetString(), out var returnedErrorId));

        var detail = body.GetProperty("detail").GetString()!;
        Assert.DoesNotContain("super-secret", detail);
        Assert.DoesNotContain("InvalidOperationException", detail);

        var handlerLog = Assert.Single(handlerLogger.Entries);
        Assert.Equal(LogLevel.Error, handlerLog.Level);
        Assert.Same(exception, handlerLog.Exception);

        // Verify persisted row in a fresh independent AppDbContext.
        await using var verifyContext = new AppDbContext(options);
        var saved = await verifyContext.ApplicationErrors.SingleAsync();
        Assert.Equal(returnedErrorId, saved.ErrorId);
        Assert.Equal("trace-global-500", saved.TraceId);
        Assert.Equal("internal_server_error", saved.ErrorCode);
        Assert.Equal(500, saved.HttpStatusCode);
        Assert.Equal("POST", saved.HttpMethod);
        Assert.Equal("/api/weddings/111/images/upload", saved.RequestPath);
        Assert.Equal(userId, saved.UserId);
        Assert.Contains("Password=[REDACTED]", saved.Message);
        Assert.DoesNotContain("super-secret", saved.Message);

        var savedDiagnostics = JsonSerializer.Deserialize<List<DiagnosticEventDto>>(
            saved.DiagnosticsJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var diagEvent = Assert.Single(savedDiagnostics);
        Assert.Equal("AwsUploadStarted", diagEvent.Operation);
        Assert.Equal("[REDACTED]", diagEvent.Metadata!["token"]!.ToString());
        Assert.Empty(storeLogger.Entries);
    }

    [Fact]
    public async Task ApplicationErrorStore_BestEffortPersistenceFailure_DoesNotMaskOriginalExceptionOrLoop()
    {
        // Configure an invalid/unreachable PostgreSQL connection so SaveChangesAsync throws inside ApplicationErrorStore.
        var failingOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=missing;Username=none;Password=none;Timeout=1")
            .Options;

        var storeLogger = new ListLogger<ApplicationErrorStore>();
        var store = new ApplicationErrorStore(failingOptions, storeLogger);
        var handlerLogger = new ListLogger<GlobalExceptionHandler>();
        var handler = new GlobalExceptionHandler(store, handlerLogger);

        var context = TestSupport.CreateHttpContext("GET", "/api/boom", traceId: "trace-db-down");
        var originalException = new Exception("Original request failure");

        var handled = await handler.TryHandleAsync(context, originalException, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);

        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal("internal_server_error", body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-db-down", body.GetProperty("traceId").GetString());
        Assert.True(Guid.TryParse(body.GetProperty("errorId").GetString(), out _));

        // Store logged its own persistence failure once without rethrowing or looping.
        var storeLog = Assert.Single(storeLogger.Entries);
        Assert.Equal(LogLevel.Error, storeLog.Level);
        Assert.Contains("Failed to persist ApplicationError", storeLog.Message);
    }
}
