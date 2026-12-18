using System.Net;
using System.Net.Sockets;
using Amazon.Runtime;
using Amazon.S3;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using WeddingManager.Api.Exceptions.Handlers;
using WeddingManager.Application.Diagnostics;

namespace WeddingManager.Tests.Exceptions;

public class InfrastructureExceptionHandlerTests
{
    [Theory]
    [InlineData("AccessDenied", HttpStatusCode.Forbidden, 500, "storage_configuration_error", true)]
    [InlineData("NoSuchBucket", HttpStatusCode.NotFound, 500, "storage_configuration_error", true)]
    [InlineData("NoSuchKey", HttpStatusCode.NotFound, 404, "storage_object_not_found", false)]
    [InlineData("ServiceUnavailable", HttpStatusCode.ServiceUnavailable, 503, "storage_unavailable", true)]
    [InlineData("SlowDown", HttpStatusCode.TooManyRequests, 503, "storage_unavailable", true)]
    public async Task TryHandleAsync_ClassifiesAmazonS3Exceptions_AndDoesNotLeakInternalDetails(
        string s3ErrorCode,
        HttpStatusCode s3HttpStatus,
        int expectedHttpStatus,
        string expectedErrorCode,
        bool expectPersisted)
    {
        var store = new FakeApplicationErrorStore();
        var logger = new ListLogger<InfrastructureExceptionHandler>();
        var handler = new InfrastructureExceptionHandler(store, logger);
        var diagnostics = new RequestDiagnosticCollector();
        diagnostics.Record("AwsUploadStarted", "Uploading file", new { bucket = "private-prod-bucket" });

        var context = TestSupport.CreateHttpContext("POST", "/api/account/avatar", Guid.NewGuid(), diagnostics, "trace-s3");
        var exception = new AmazonS3Exception(
            $"Bucket private-prod-bucket failed with {s3ErrorCode}",
            ErrorType.Sender,
            s3ErrorCode,
            "req-1",
            s3HttpStatus);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(expectedHttpStatus, context.Response.StatusCode);

        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal(expectedErrorCode, body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-s3", body.GetProperty("traceId").GetString());
        var detail = body.GetProperty("detail").GetString() ?? string.Empty;
        Assert.DoesNotContain("private-prod-bucket", detail);
        Assert.DoesNotContain(s3ErrorCode, detail);

        if (expectPersisted)
        {
            var persisted = Assert.Single(store.SavedRecords);
            Assert.Equal(expectedErrorCode, persisted.ErrorCode);
            Assert.Single(persisted.Diagnostics);
            Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);
        }
        else
        {
            Assert.Empty(store.SavedRecords);
        }
    }

    [Fact]
    public async Task TryHandleAsync_ClassifiesAmazonClientNetworkFailureAs503()
    {
        var store = new FakeApplicationErrorStore();
        var handler = new InfrastructureExceptionHandler(store, new ListLogger<InfrastructureExceptionHandler>());
        var context = TestSupport.CreateHttpContext();
        var ex = new AmazonClientException("Network failure", new HttpRequestException("Timed out"));

        var handled = await handler.TryHandleAsync(context, ex, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(503, context.Response.StatusCode);
        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal("storage_unavailable", body.GetProperty("errorCode").GetString());
        Assert.Single(store.SavedRecords);
    }

    [Fact]
    public async Task TryHandleAsync_ClassifiesDatabaseExceptions_WithoutLeakingSql()
    {
        var store = new FakeApplicationErrorStore();
        var handler = new InfrastructureExceptionHandler(store, new ListLogger<InfrastructureExceptionHandler>());

        // 1. Concurrency conflict -> 409
        var ctxConcurrency = TestSupport.CreateHttpContext();
        Assert.True(await handler.TryHandleAsync(ctxConcurrency, new DbUpdateConcurrencyException("Concurrency error"), CancellationToken.None));
        Assert.Equal(409, ctxConcurrency.Response.StatusCode);
        Assert.Equal("concurrency_conflict", (await TestSupport.ReadResponseJsonAsync(ctxConcurrency)).GetProperty("errorCode").GetString());

        // 2. Unique violation (23505) -> 409
        var ctxUnique = TestSupport.CreateHttpContext();
        var uniqueEx = new DbUpdateException("INSERT INTO Users ...", new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation));
        Assert.True(await handler.TryHandleAsync(ctxUnique, uniqueEx, CancellationToken.None));
        Assert.Equal(409, ctxUnique.Response.StatusCode);
        var uniqueDetail = (await TestSupport.ReadResponseJsonAsync(ctxUnique)).GetProperty("detail").GetString()!;
        Assert.DoesNotContain("INSERT INTO", uniqueDetail);

        // 3. FK violation (23503) -> 400
        var ctxFk = TestSupport.CreateHttpContext();
        var fkEx = new DbUpdateException("FK fail", new PostgresException("fk error", "ERROR", "ERROR", PostgresErrorCodes.ForeignKeyViolation));
        Assert.True(await handler.TryHandleAsync(ctxFk, fkEx, CancellationToken.None));
        Assert.Equal(400, ctxFk.Response.StatusCode);
        Assert.Equal("invalid_reference", (await TestSupport.ReadResponseJsonAsync(ctxFk)).GetProperty("errorCode").GetString());

        // 4. Transient NpgsqlException -> 503 + persisted
        var ctxTransient = TestSupport.CreateHttpContext();
        var npgsqlEx = new NpgsqlException("Host=prod-db;Password=secret", new SocketException((int)SocketError.ConnectionRefused));
        Assert.True(await handler.TryHandleAsync(ctxTransient, npgsqlEx, CancellationToken.None));
        Assert.Equal(503, ctxTransient.Response.StatusCode);
        var transientBody = await TestSupport.ReadResponseJsonAsync(ctxTransient);
        Assert.Equal("database_unavailable", transientBody.GetProperty("errorCode").GetString());
        Assert.DoesNotContain("prod-db", transientBody.GetProperty("detail").GetString()!);
        Assert.Single(store.SavedRecords);
    }

    [Fact]
    public async Task TryHandleAsync_ClassifiesMailKitSmtpExceptions()
    {
        var store = new FakeApplicationErrorStore();
        var handler = new InfrastructureExceptionHandler(store, new ListLogger<InfrastructureExceptionHandler>());

        var ctxAuth = TestSupport.CreateHttpContext();
        Assert.True(await handler.TryHandleAsync(ctxAuth, new AuthenticationException("Bad SMTP credentials"), CancellationToken.None));
        Assert.Equal(500, ctxAuth.Response.StatusCode);
        Assert.Equal("email_configuration_error", (await TestSupport.ReadResponseJsonAsync(ctxAuth)).GetProperty("errorCode").GetString());

        var ctxProto = TestSupport.CreateHttpContext();
        Assert.True(await handler.TryHandleAsync(ctxProto, new SmtpProtocolException("SMTP stream reset"), CancellationToken.None));
        Assert.Equal(503, ctxProto.Response.StatusCode);
        Assert.Equal("email_delivery_unavailable", (await TestSupport.ReadResponseJsonAsync(ctxProto)).GetProperty("errorCode").GetString());

        var ctxCmd = TestSupport.CreateHttpContext();
        var smtpCmd = new SmtpCommandException(SmtpErrorCode.UnexpectedStatusCode, SmtpStatusCode.ServiceNotAvailable, "Try again later");
        Assert.True(await handler.TryHandleAsync(ctxCmd, smtpCmd, CancellationToken.None));
        Assert.Equal(503, ctxCmd.Response.StatusCode);
        Assert.Equal(3, store.SavedRecords.Count);
    }

    [Fact]
    public async Task TryHandleAsync_ReturnsFalse_ForUnrecognizedException()
    {
        var store = new FakeApplicationErrorStore();
        var handler = new InfrastructureExceptionHandler(store, new ListLogger<InfrastructureExceptionHandler>());
        var context = TestSupport.CreateHttpContext();

        var handled = await handler.TryHandleAsync(context, new NullReferenceException("Unexpected bug"), CancellationToken.None);

        Assert.False(handled);
        Assert.Empty(store.SavedRecords);
    }
}
