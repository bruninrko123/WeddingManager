using System.Diagnostics;
using System.Text;
using System.Threading.RateLimiting;
using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using WeddingManager.Api.Authorization;
using WeddingManager.Api.Exceptions.Handlers;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Diagnostics;
using WeddingManager.Infraestructure.Email;
using WeddingManager.Infraestructure.Persistence;
using WeddingManager.Infraestructure.Repositories;
using WeddingManager.Infraestructure.Security;
using WeddingManager.Infraestructure.Spreadsheets;
using WeddingManager.Infraestructure.Storage;

var builder = WebApplication.CreateBuilder(args);

if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port
    && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://+:{port}");
}

// Allow local Angular dev server requests during development.
builder.Services.AddCors(options =>
{
    options.AddPolicy("AngularPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();

// Database (PostgreSQL) and AWS S3 storage configuration.
// Keep AppDbContext scoped for repositories while allowing singleton ApplicationErrorStore to resolve DbContextOptions<AppDbContext>.
builder.Services.AddDbContext<AppDbContext>(
    options => options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")),
    contextLifetime: ServiceLifetime.Scoped,
    optionsLifetime: ServiceLifetime.Singleton);

builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAWSService<IAmazonS3>();

// Symmetric HS256 JWT bearer authentication.
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key configuration is missing.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "WeddingManager";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "WeddingManager.Web";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

// Register one authorization policy per WeddingPermission enum value, backed by WeddingPermissionHandler.
var authorizationBuilder = builder.Services.AddAuthorizationBuilder();
foreach (var permission in Enum.GetValues<WeddingPermission>())
{
    authorizationBuilder.AddPolicy(
        permission.ToString(),
        policy => policy.AddRequirements(new WeddingPermissionRequirement(permission)));
}

builder.Services.AddScoped<IAuthorizationHandler, WeddingPermissionHandler>();

// Infrastructure, repositories, and application services.
var appSettings = builder.Configuration.GetSection("App").Get<AppSettings>() ?? new AppSettings();
var emailSettings = builder.Configuration.GetSection("Email").Get<EmailSettings>() ?? new EmailSettings();
builder.Services.AddSingleton(appSettings);
builder.Services.AddSingleton(emailSettings);
builder.Services.AddSingleton<IEmailTemplateLoader, EmbeddedEmailTemplateLoader>();
builder.Services.AddSingleton<IEmailTemplateRenderer, EmailTemplateRenderer>();

if (string.Equals(emailSettings.Provider, "Smtp", StringComparison.OrdinalIgnoreCase) &&
    !string.IsNullOrWhiteSpace(emailSettings.SmtpUsername) &&
    !string.IsNullOrWhiteSpace(emailSettings.SmtpPassword))
{
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddScoped<IEmailSender, ConsoleEmailSender>();
}

builder.Services.AddScoped<IFileStorage, S3FileStorage>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<IPasswordHasherService, PasswordHasherService>();

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
builder.Services.AddScoped<IWeddingInvitationRepository, WeddingInvitationRepository>();
builder.Services.AddScoped<IWeddingJoinRequestRepository, WeddingJoinRequestRepository>();
builder.Services.AddScoped<IWeddingUserRepository, WeddingUserRepository>();
builder.Services.AddScoped<IWeddingRepository, WeddingRepository>();
builder.Services.AddScoped<IWeddingTaskRepository, WeddingTaskRepository>();
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierDocumentRepository, SupplierDocumentRepository>();
builder.Services.AddScoped<IWeddingImageRepository, WeddingImageRepository>();
builder.Services.AddScoped<IExpenseRepository, ExpenseRepository>();
builder.Services.AddScoped<IGuestGroupRepository, GuestGroupRepository>();
builder.Services.AddScoped<IGuestCustomFieldRepository, GuestCustomFieldRepository>();

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<WeddingMemberService>();
builder.Services.AddScoped<WeddingInvitationService>();
builder.Services.AddScoped<WeddingJoinLinkService>();
builder.Services.AddScoped<WeddingService>();
builder.Services.AddScoped<WeddingTaskService>();
builder.Services.AddScoped<SupplierService>();
builder.Services.AddScoped<SupplierDocumentService>();
builder.Services.AddScoped<WeddingImageService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddSingleton<IGuestSpreadsheetService, ClosedXmlGuestSpreadsheetService>();
builder.Services.AddScoped<GuestAttendanceService>();
builder.Services.AddScoped<GuestImportExportService>();
builder.Services.AddScoped<SocialPreviewService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("PublicConfirm", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        httpContext.Response.ContentType = "application/problem+json";

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too Many Requests",
            Detail = "Too many requests. Please wait a moment and try again.",
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        problemDetails.Extensions["errorCode"] = "rate_limit_exceeded";

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);
    };
});

builder.Services.AddScoped<IRequestDiagnostics, RequestDiagnosticCollector>();
builder.Services.AddSingleton<IApplicationErrorStore, ApplicationErrorStore>();

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
        if (!context.ProblemDetails.Extensions.ContainsKey("traceId"))
        {
            context.ProblemDetails.Extensions["traceId"] =
                Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
        }
    };
});

builder.Services.AddExceptionHandler<ApplicationExceptionHandler>();
builder.Services.AddExceptionHandler<InfrastructureExceptionHandler>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddControllers();

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("RUN_MIGRATIONS"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

// Global exception handling and ProblemDetails status-code responses.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Let our singleton IExceptionHandler chain own structured logging without duplicate middleware error logs.
    SuppressDiagnosticsCallback = context =>
        context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlerService
});

app.UseStatusCodePages(async statusCodeContext =>
{
    var httpContext = statusCodeContext.HttpContext;
    if (httpContext.Response.HasStarted)
    {
        return;
    }

    var problemDetailsService = httpContext.RequestServices.GetService<IProblemDetailsService>();
    if (problemDetailsService is null)
    {
        return;
    }

    var statusCode = httpContext.Response.StatusCode;
    var problemDetails = new ProblemDetails
    {
        Status = statusCode,
        Title = ReasonPhrases.GetReasonPhrase(statusCode),
        Instance = httpContext.Request.Path
    };
    problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
    problemDetails.Extensions["errorCode"] = statusCode switch
    {
        StatusCodes.Status401Unauthorized => "unauthorized",
        StatusCodes.Status403Forbidden => "forbidden",
        StatusCodes.Status404NotFound => "not_found",
        StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
        _ => $"http_{statusCode}"
    };

    await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
    {
        HttpContext = httpContext,
        ProblemDetails = problemDetails
    });
});

// Honor X-Forwarded-For / X-Forwarded-Proto from reverse proxies (e.g., Nginx) before rate limiting.
app.UseForwardedHeaders();

// CORS must run before authentication/authorization so preflight OPTIONS requests succeed.
app.UseCors("AngularPolicy");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!builder.Configuration.GetValue<bool>("DISABLE_HTTPS_REDIRECTION"))
{
    app.UseHttpsRedirection();
}

app.Run();

public partial class Program;
