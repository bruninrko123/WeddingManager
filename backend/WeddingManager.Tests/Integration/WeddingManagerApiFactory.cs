using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Tests.Integration;

internal sealed class WeddingManagerApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"WeddingManagerIntegrationTests-{Guid.NewGuid():N}";

    public FakeApplicationErrorStore ErrorStore { get; } = new();
    public StubControllableFileStorage FileStorage { get; } = new();
    public FakeEmailSender EmailSender { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");

        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "integration-test-jwt-signing-key-at-least-32-chars",
            ["Jwt:Issuer"] = "WeddingManager",
            ["Jwt:Audience"] = "WeddingManager.Web",
            ["App:FrontendUrl"] = "http://localhost:4200",
            ["Email:Provider"] = "Console",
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

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(EmailSender);
        });
    }

    public HttpClient CreateAuthenticatedClient(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<AuthResponseDto> RegisterUserAsync(
        HttpClient client,
        string email,
        string name = "Integration User",
        string password = "Password123!")
    {
        using var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = name,
            Email = email,
            Password = password
        });
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(auth);
        return auth!;
    }

    public static async Task<Guid> CreateWeddingAsync(
        HttpClient client,
        string name = "Summer Wedding",
        DateOnly? date = null,
        string location = "Lisbon")
    {
        using var response = await client.PostAsJsonAsync("/api/Wedding/CreateWedding", new CreateWeddingDto
        {
            Name = name,
            WeddingDate = date ?? new DateOnly(2027, 6, 15),
            Location = location
        });
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("id").GetGuid();
    }

    public static string ExtractQueryParam(string url, string key)
    {
        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        Assert.True(query.TryGetValue(key, out var value), $"Query parameter '{key}' not found in URL '{url}'.");
        return value.ToString();
    }
}

internal sealed class StubControllableFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, (byte[] Bytes, string ContentType)> _files = new();

    public Exception? UploadException { get; set; }

    public async Task<string> UploadAsync(Stream file, string key, string contentType)
    {
        if (UploadException is not null)
        {
            throw UploadException;
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        _files[key] = (ms.ToArray(), contentType);
        return key;
    }

    public async Task<string> UpdateAsync(Stream file, string key, string contentType)
    {
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        _files[key] = (ms.ToArray(), contentType);
        return key;
    }

    public Task DeleteAsync(string key)
    {
        _files.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<StoredFile> DownloadAsync(string key)
    {
        if (!_files.TryGetValue(key, out var entry))
        {
            throw new FileNotFoundException($"Stub file '{key}' was not found.");
        }

        return Task.FromResult(new StoredFile
        {
            Content = new MemoryStream(entry.Bytes),
            ContentType = entry.ContentType
        });
    }
}

internal sealed class FakeEmailSender : IEmailSender
{
    public List<SentEmail> SentEmails { get; } = [];
    public Exception? SendException { get; set; }

    public Task SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string plainTextBody,
        CancellationToken cancellationToken = default)
    {
        if (SendException is not null)
        {
            throw SendException;
        }

        lock (SentEmails)
        {
            SentEmails.Add(new SentEmail(toEmail, subject, htmlBody, plainTextBody));
        }

        return Task.CompletedTask;
    }

    public sealed record SentEmail(string ToEmail, string Subject, string HtmlBody, string PlainTextBody);
}
