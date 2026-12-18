using System.Text;
using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using WeddingManager.Api.Authorization;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Email;
using WeddingManager.Infraestructure.Persistence;
using WeddingManager.Infraestructure.Repositories;
using WeddingManager.Infraestructure.Security;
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
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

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
builder.Services.AddScoped<IWeddingUserRepository, WeddingUserRepository>();
builder.Services.AddScoped<IWeddingRepository, WeddingRepository>();
builder.Services.AddScoped<IWeddingTaskRepository, WeddingTaskRepository>();
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierDocumentRepository, SupplierDocumentRepository>();
builder.Services.AddScoped<IWeddingImageRepository, WeddingImageRepository>();
builder.Services.AddScoped<IExpenseRepository, ExpenseRepository>();

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<WeddingMemberService>();
builder.Services.AddScoped<WeddingInvitationService>();
builder.Services.AddScoped<WeddingService>();
builder.Services.AddScoped<WeddingTaskService>();
builder.Services.AddScoped<SupplierService>();
builder.Services.AddScoped<SupplierDocumentService>();
builder.Services.AddScoped<WeddingImageService>();
builder.Services.AddScoped<BudgetService>();

builder.Services.AddControllers();

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("RUN_MIGRATIONS"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

// CORS must run before authentication/authorization so preflight OPTIONS requests succeed.
app.UseCors("AngularPolicy");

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
