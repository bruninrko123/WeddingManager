using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WeddingManager.Infraestructure.Persistence;

namespace WeddingManager.Tests.Persistence;

public class EfCoreModelValidationTests
{
    [Fact]
    public void ModelValidation_HasNoSentinelWarningsAndNoPendingModelChanges()
    {
        var loggerProvider = new RecordingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Warning);
            builder.AddProvider(loggerProvider);
        });

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model_validation_only")
            .UseLoggerFactory(loggerFactory)
            .Options;

        using var context = new AppDbContext(options);

        // Trigger EF Core model build and validation without connecting to PostgreSQL.
        _ = context.Model;

        var sentinelWarnings = loggerProvider.Entries
            .Where(e => e.Level >= LogLevel.Warning && e.EventId.Id == 20601)
            .ToList();

        Assert.Empty(sentinelWarnings);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(Entries);

        public void Dispose()
        {
        }
    }

    private sealed class RecordingLogger(List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (entries)
            {
                entries.Add(new LogEntry(logLevel, eventId, formatter(state, exception)));
            }
        }
    }

    private sealed record LogEntry(LogLevel Level, EventId EventId, string Message);
}
