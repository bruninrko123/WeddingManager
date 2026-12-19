using Microsoft.Extensions.Logging;
using WeddingManager.Api.Exceptions.Handlers;
using WeddingManager.Application.Exceptions;

namespace WeddingManager.Tests.Exceptions;

public class ApplicationExceptionHandlerTests
{
    [Theory]
    [MemberData(nameof(AppExceptionCases))]
    public async Task TryHandleAsync_MapsAppExceptionsToExpectedStatusAndProblemDetails(
        AppException exception,
        int expectedStatus,
        string expectedErrorCode,
        string expectedTitle)
    {
        var logger = new ListLogger<ApplicationExceptionHandler>();
        var handler = new ApplicationExceptionHandler(logger);
        var userId = Guid.NewGuid();
        var context = TestSupport.CreateHttpContext("POST", "/api/weddings/123", userId: userId, traceId: "trace-app-1");

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(expectedStatus, context.Response.StatusCode);

        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.Equal(expectedTitle, body.GetProperty("title").GetString());
        Assert.Equal(exception.Message, body.GetProperty("detail").GetString());
        Assert.Equal(expectedErrorCode, body.GetProperty("errorCode").GetString());
        Assert.Equal("trace-app-1", body.GetProperty("traceId").GetString());
        Assert.True(Guid.TryParse(body.GetProperty("errorId").GetString(), out _));

        var log = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, log.Level);
        Assert.Contains(expectedErrorCode, log.Message);
    }

    [Fact]
    public async Task TryHandleAsync_IncludesValidationErrorsMap_WhenValidationExceptionHasErrors()
    {
        var logger = new ListLogger<ApplicationExceptionHandler>();
        var handler = new ApplicationExceptionHandler(logger);
        var context = TestSupport.CreateHttpContext("PUT", "/api/account/profile");
        var exception = new ValidationException(
            "One or more validation errors occurred.",
            new Dictionary<string, string[]>
            {
                ["Name"] = ["Name is required."]
            });

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(400, context.Response.StatusCode);

        var body = await TestSupport.ReadResponseJsonAsync(context);
        Assert.Equal("validation_error", body.GetProperty("errorCode").GetString());
        Assert.Equal("Name is required.", body.GetProperty("errors").GetProperty("Name")[0].GetString());
    }

    [Fact]
    public async Task TryHandleAsync_ReturnsFalse_ForNonAppException()
    {
        var logger = new ListLogger<ApplicationExceptionHandler>();
        var handler = new ApplicationExceptionHandler(logger);
        var context = TestSupport.CreateHttpContext();

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("Other"), CancellationToken.None);

        Assert.False(handled);
        Assert.Empty(logger.Entries);
    }

    public static TheoryData<AppException, int, string, string> AppExceptionCases() => new()
    {
        { new NotFoundException("Wedding not found."), 404, "resource_not_found", "Resource not found" },
        { new ConflictException("An account with this email already exists."), 409, "conflict", "Conflict" },
        { new ForbiddenException("You do not have permission."), 403, "forbidden", "Forbidden" },
        { new UnauthorizedException("Invalid email or password."), 401, "unauthorized", "Unauthorized" },
        { new ValidationException("Invalid input."), 400, "validation_error", "Validation failed" }
    };
}
