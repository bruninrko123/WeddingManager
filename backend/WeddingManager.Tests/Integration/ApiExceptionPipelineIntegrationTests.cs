using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Amazon.S3;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Tests.Integration;

public class ApiExceptionPipelineIntegrationTests
{
    private static readonly byte[] TinyPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public async Task StatusCodePages_UnauthorizedAndNotFound_ReturnProblemDetailsWithCorsAndNoErrorStoreEntry()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var client = factory.CreateClient();

        using var unauthReq = new HttpRequestMessage(HttpMethod.Get, "/api/Wedding/GetAllWeddings");
        unauthReq.Headers.Add("Origin", "http://localhost:4200");
        using var unauthResp = await client.SendAsync(unauthReq);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthResp.StatusCode);
        Assert.Equal("application/problem+json", unauthResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(unauthResp, "Access-Control-Allow-Origin"));

        var unauthJson = await unauthResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(401, unauthJson.GetProperty("status").GetInt32());
        Assert.Equal("unauthorized", unauthJson.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(unauthJson.GetProperty("traceId").GetString()));

        using var notFoundReq = new HttpRequestMessage(HttpMethod.Get, "/api/does-not-exist");
        notFoundReq.Headers.Add("Origin", "http://localhost:4200");
        using var notFoundResp = await client.SendAsync(notFoundReq);

        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
        Assert.Equal("application/problem+json", notFoundResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(notFoundResp, "Access-Control-Allow-Origin"));

        var notFoundJson = await notFoundResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(404, notFoundJson.GetProperty("status").GetInt32());
        Assert.Equal("not_found", notFoundJson.GetProperty("errorCode").GetString());
        Assert.Empty(factory.ErrorStore.SavedRecords);
    }

    [Fact]
    public async Task ApplicationExceptionHandler_ReturnsProblemDetailsWithCorsAndDoesNotPersistClientErrors()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var client = factory.CreateClient();

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/invitations/preview?token=missing-token");
        req.Headers.Add("Origin", "http://localhost:4200");
        using var resp = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Equal("application/problem+json", resp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(resp, "Access-Control-Allow-Origin"));

        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("resource_not_found", json.GetProperty("errorCode").GetString());
        Assert.Equal("Invitation not found.", json.GetProperty("detail").GetString());
        Assert.True(Guid.TryParse(json.GetProperty("errorId").GetString(), out _));
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("traceId").GetString()));

        using var loginReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequestDto
            {
                Email = "missing@example.com",
                Password = "WrongPassword123!"
            })
        };
        loginReq.Headers.Add("Origin", "http://localhost:4200");
        using var loginResp = await client.SendAsync(loginReq);

        Assert.Equal(HttpStatusCode.Unauthorized, loginResp.StatusCode);
        Assert.Equal("application/problem+json", loginResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(loginResp, "Access-Control-Allow-Origin"));

        var loginJson = await loginResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("unauthorized", loginJson.GetProperty("errorCode").GetString());
        Assert.Empty(factory.ErrorStore.SavedRecords);
    }

    [Fact]
    public async Task InfrastructureExceptionHandler_S3AccessDeniedAndUnavailable_PersistDiagnosticsAndPreserveCors()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var client = factory.CreateClient();
        var (token, userId) = await RegisterUserAsync(client, "s3-test@example.com");

        factory.FileStorage.UploadException = new AmazonS3Exception("Access Denied on secret-bucket-name")
        {
            ErrorCode = "AccessDenied",
            StatusCode = HttpStatusCode.Forbidden
        };

        using var resp500 = await PostAvatarAsync(client, token, "http://localhost:4200");
        Assert.Equal(HttpStatusCode.InternalServerError, resp500.StatusCode);
        Assert.Equal("application/problem+json", resp500.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(resp500, "Access-Control-Allow-Origin"));

        var json500 = await resp500.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("storage_configuration_error", json500.GetProperty("errorCode").GetString());
        var detail500 = json500.GetProperty("detail").GetString() ?? string.Empty;
        Assert.DoesNotContain("secret-bucket-name", detail500, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Access Denied", detail500, StringComparison.OrdinalIgnoreCase);
        var errorId500 = Guid.Parse(json500.GetProperty("errorId").GetString()!);

        var saved = Assert.Single(factory.ErrorStore.SavedRecords);
        Assert.Equal(errorId500, saved.ErrorId);
        Assert.Equal(userId, saved.UserId);
        Assert.Equal("/api/account/avatar", saved.RequestPath);
        Assert.Equal(
            ["AvatarUploadStarted", "AwsUploadStarted", "AwsUploadFailed"],
            saved.Diagnostics.Select(d => d.Operation));

        factory.FileStorage.UploadException = new AmazonS3Exception("Service temporarily overloaded")
        {
            ErrorCode = "ServiceUnavailable",
            StatusCode = HttpStatusCode.ServiceUnavailable
        };

        using var resp503 = await PostAvatarAsync(client, token, "http://localhost:4200");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp503.StatusCode);
        Assert.Equal("application/problem+json", resp503.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(resp503, "Access-Control-Allow-Origin"));

        var json503 = await resp503.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("storage_unavailable", json503.GetProperty("errorCode").GetString());
        Assert.Equal(2, factory.ErrorStore.SavedRecords.Count);
    }

    [Fact]
    public async Task GlobalExceptionHandler_UnexpectedError_ReturnsSafe500WithCorsOnlyForAllowedOrigin()
    {
        await using var factory = new WeddingManagerApiFactory();
        using var client = factory.CreateClient();
        var (token, userId) = await RegisterUserAsync(client, "global-test@example.com");

        factory.FileStorage.UploadException = new InvalidOperationException("Boom with secret=top-secret-value");

        using var allowedResp = await PostAvatarAsync(client, token, "http://localhost:4200");
        Assert.Equal(HttpStatusCode.InternalServerError, allowedResp.StatusCode);
        Assert.Equal("application/problem+json", allowedResp.Content.Headers.ContentType?.MediaType);
        Assert.Equal("http://localhost:4200", GetHeaderOrNull(allowedResp, "Access-Control-Allow-Origin"));

        var allowedJson = await allowedResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("internal_server_error", allowedJson.GetProperty("errorCode").GetString());
        var detail = allowedJson.GetProperty("detail").GetString() ?? string.Empty;
        Assert.DoesNotContain("Boom", detail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("top-secret-value", detail, StringComparison.OrdinalIgnoreCase);

        var saved = Assert.Single(factory.ErrorStore.SavedRecords);
        Assert.Equal(userId, saved.UserId);
        Assert.Equal("internal_server_error", saved.ErrorCode);
        Assert.Equal(
            ["AvatarUploadStarted", "AwsUploadStarted", "AwsUploadFailed"],
            saved.Diagnostics.Select(d => d.Operation));

        using var disallowedResp = await PostAvatarAsync(client, token, "http://evil.example.com");
        Assert.Equal(HttpStatusCode.InternalServerError, disallowedResp.StatusCode);
        Assert.Equal("application/problem+json", disallowedResp.Content.Headers.ContentType?.MediaType);
        Assert.Null(GetHeaderOrNull(disallowedResp, "Access-Control-Allow-Origin"));
    }

    private static async Task<(string Token, Guid UserId)> RegisterUserAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = "Integration User",
            Email = email,
            Password = "Password123!"
        });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        return (auth!.Token, auth.User.Id);
    }

    private static Task<HttpResponseMessage> PostAvatarAsync(HttpClient client, string token, string origin)
    {
        var multipart = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(TinyPngBytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        multipart.Add(fileContent, "file", "avatar.png");

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/avatar")
        {
            Content = multipart
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Origin", origin);

        return client.SendAsync(request);
    }

    private static string? GetHeaderOrNull(HttpResponseMessage response, string headerName)
        => response.Headers.TryGetValues(headerName, out var values) ? values.FirstOrDefault() : null;

    private sealed class WeddingManagerApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = $"WeddingManagerIntegrationTests-{Guid.NewGuid():N}";

        public FakeApplicationErrorStore ErrorStore { get; } = new();
        public StubControllableFileStorage FileStorage { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            var settings = new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "integration-test-jwt-signing-key-at-least-32-chars",
                ["Jwt:Issuer"] = "WeddingManager",
                ["Jwt:Audience"] = "WeddingManager.Web",
                ["AWS:BucketName"] = "test-bucket",
                ["AWS:Region"] = "us-east-1",
                ["DISABLE_HTTPS_REDIRECTION"] = "true",
                ["RUN_MIGRATIONS"] = "false",
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused"
            };

            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(settings);
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll<AppDbContext>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();

                services.AddDbContext<AppDbContext>(
                    options => options.UseInMemoryDatabase(_databaseName),
                    contextLifetime: ServiceLifetime.Scoped,
                    optionsLifetime: ServiceLifetime.Singleton);

                services.RemoveAll<IApplicationErrorStore>();
                services.AddSingleton<IApplicationErrorStore>(ErrorStore);

                services.RemoveAll<IFileStorage>();
                services.AddSingleton<IFileStorage>(FileStorage);
            });
        }
    }

    private sealed class StubControllableFileStorage : IFileStorage
    {
        public Exception? UploadException { get; set; }

        public Task<string> UploadAsync(Stream file, string key, string contentType)
        {
            if (UploadException is not null)
            {
                throw UploadException;
            }

            return Task.FromResult(key);
        }

        public Task<string> UpdateAsync(Stream file, string key, string contentType) => Task.FromResult(key);
        public Task DeleteAsync(string key) => Task.CompletedTask;
        public Task<StoredFile> DownloadAsync(string key) => throw new NotImplementedException();
    }
}
