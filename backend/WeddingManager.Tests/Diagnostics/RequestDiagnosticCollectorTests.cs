using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Diagnostics;

public class RequestDiagnosticCollectorTests
{
    [Fact]
    public void Record_PreservesSequenceOrder_AndIsDiscardedUnlessPersisted()
    {
        var collector = new RequestDiagnosticCollector();
        collector.Record("StepOne", "First step", new { entity = "User" });
        collector.Record("StepTwo", "Second step", new { entity = "Wedding" });

        var events = collector.GetEvents();
        Assert.Equal(2, events.Count);
        Assert.Equal(1, events[0].Sequence);
        Assert.Equal("StepOne", events[0].Operation);
        Assert.Equal(2, events[1].Sequence);
        Assert.Equal("StepTwo", events[1].Operation);
    }

    [Fact]
    public void Record_EnforcesMaxEventCap_AndMarksTruncationInFinalSlot()
    {
        var collector = new RequestDiagnosticCollector();

        for (var i = 1; i <= 55; i++)
        {
            collector.Record($"Op{i}", $"Event {i}");
        }

        var events = collector.GetEvents();
        Assert.Equal(RequestDiagnosticCollector.MaxEvents, events.Count);
        Assert.Equal("Op1", events[0].Operation);
        Assert.Equal("Op49", events[48].Operation);
        Assert.Equal("DiagnosticsTruncated", events[49].Operation);
        Assert.Equal(RequestDiagnosticCollector.MaxEvents, events[49].Sequence);
        Assert.NotNull(events[49].Metadata);
        Assert.Equal(50, events[49].Metadata!["maxEvents"]);
        Assert.Equal(6, events[49].Metadata!["droppedEvents"]);
    }

    [Fact]
    public async Task Record_IsThreadSafeAcrossConcurrentAsyncOperations()
    {
        var collector = new RequestDiagnosticCollector();

        await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Task.Run(() =>
        {
            collector.Record($"AsyncOp{i}", $"Description {i}", new { index = i });
        })));

        var events = collector.GetEvents();
        Assert.Equal(40, events.Count);
        Assert.Equal(Enumerable.Range(1, 40), events.Select(e => e.Sequence));
    }

    [Fact]
    public void ScopedRegistration_IsolatesDiagnosticsAcrossRequests()
    {
        var services = new ServiceCollection();
        services.AddScoped<IRequestDiagnostics, RequestDiagnosticCollector>();
        using var root = services.BuildServiceProvider();

        using var scopeA = root.CreateScope();
        using var scopeB = root.CreateScope();

        var diagA = scopeA.ServiceProvider.GetRequiredService<IRequestDiagnostics>();
        var diagB = scopeB.ServiceProvider.GetRequiredService<IRequestDiagnostics>();

        diagA.Record("RequestAOnly", "Inside scope A");
        Assert.Single(diagA.GetEvents());
        Assert.Empty(diagB.GetEvents());
    }

    [Fact]
    public void Record_SnapshotsMetadataImmutably_RedactsSecrets_TruncatesStrings_AndOmitsBinaries()
    {
        var collector = new RequestDiagnosticCollector();
        var tags = new List<string> { "initial" };
        var metadata = new Dictionary<string, object?>
        {
            ["password"] = "SuperSecretPassword!",
            ["accessToken"] = "jwt-abc-123",
            ["authorizationHeader"] = "Bearer xyz",
            ["apiKey"] = "key-999",
            ["connectionString"] = "Host=localhost;Password=123",
            ["cookie"] = "session=abc",
            ["longText"] = new string('a', 600),
            ["rawBytes"] = new byte[] { 1, 2, 3 },
            ["stream"] = new MemoryStream([1, 2, 3]),
            ["tags"] = tags
        };

        collector.Record("SanitizeTest", "Verify snapshot and redaction", metadata);

        // Mutate caller structures after recording; snapshot must remain unaffected.
        metadata["password"] = "mutated";
        metadata["extra"] = "added-later";
        tags.Add("mutated-tag");

        var recorded = Assert.Single(collector.GetEvents());
        var snap = recorded.Metadata!;

        Assert.Equal("[REDACTED]", snap["password"]);
        Assert.Equal("[REDACTED]", snap["accessToken"]);
        Assert.Equal("[REDACTED]", snap["authorizationHeader"]);
        Assert.Equal("[REDACTED]", snap["apiKey"]);
        Assert.Equal("[REDACTED]", snap["connectionString"]);
        Assert.Equal("[REDACTED]", snap["cookie"]);
        Assert.Equal("[BINARY_OMITTED]", snap["rawBytes"]);
        Assert.Equal("[BINARY_OMITTED]", snap["stream"]);
        Assert.False(snap.ContainsKey("extra"));

        var truncated = Assert.IsType<string>(snap["longText"]);
        Assert.EndsWith("...[truncated]", truncated);
        Assert.True(truncated.Length < 600);

        var recordedTags = Assert.IsAssignableFrom<IReadOnlyList<object?>>(snap["tags"]);
        Assert.Equal(["initial"], recordedTags);
    }

    [Fact]
    public async Task SupplierDocumentUpload_RecordsS3UploadDbRollbackAndCompensatingS3Cleanup_OnDbFailure()
    {
        var diagnostics = new RequestDiagnosticCollector();
        var supplierId = Guid.NewGuid();
        var weddingId = Guid.NewGuid();
        var fileStorage = new FakeFileStorage();
        var docRepo = new FailingAddSupplierDocumentRepository();
        var supplierRepo = new FakeSupplierRepository(new Supplier
        {
            Id = supplierId,
            WeddingId = weddingId,
            Name = "Florals Studio"
        });

        var service = new SupplierDocumentService(
            docRepo,
            fileStorage,
            supplierRepo,
            diagnostics,
            NullLogger<SupplierDocumentService>.Instance);

        await using var stream = new MemoryStream([1, 2, 3, 4]);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UploadSupplierDocumentAsync(supplierId, weddingId, stream, "contract.pdf", "application/pdf", DocumentType.Contract));

        var operations = diagnostics.GetEvents().Select(e => e.Operation).ToList();
        Assert.Contains("AwsUploadStarted", operations);
        Assert.Contains("AwsUploadCompleted", operations);
        Assert.Contains("DatabaseSaveStarted", operations);
        Assert.Contains("DatabaseSaveFailed", operations);
        Assert.Contains("CompensatingS3DeleteStarted", operations);
        Assert.Contains("CompensatingS3DeleteCompleted", operations);
        Assert.DoesNotContain("DatabaseSaveCompleted", operations);

        var dbFailed = diagnostics.GetEvents().Single(e => e.Operation == "DatabaseSaveFailed");
        Assert.Equal("RolledBack", dbFailed.Metadata!["transactionStatus"]);
        Assert.Single(fileStorage.DeletedKeys);
    }

    [Fact]
    public async Task AccountServiceUpdateProfile_RecordsCommittedTransaction_AndNeverPersistsDiagnostics()
    {
        var diagnostics = new RequestDiagnosticCollector();
        var userId = Guid.NewGuid();
        var userRepo = new FakeUserRepository(new User
        {
            Id = userId,
            Name = "Old Name",
            Email = "couple@example.com",
            PasswordHash = "hash"
        });

        var service = new AccountService(
            userRepo,
            new FakePasswordHasher(),
            new FakeTokenService(),
            new FakeFileStorage(),
            diagnostics,
            NullLogger<AccountService>.Instance);

        var updated = await service.UpdateProfileAsync(userId, new UpdateProfileDto
        {
            Name = "New Name",
            Bio = "Planning a spring wedding"
        });

        Assert.Equal("New Name", updated.Name);
        var events = diagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], events.Select(e => e.Operation));
        Assert.Equal("Committed", events[1].Metadata!["transactionStatus"]);
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public List<string> DeletedKeys { get; } = [];

        public Task<string> UploadAsync(Stream file, string key, string contentType) => Task.FromResult(key);
        public Task<string> UpdateAsync(Stream file, string key, string contentType) => Task.FromResult(key);
        public Task DeleteAsync(string key)
        {
            DeletedKeys.Add(key);
            return Task.CompletedTask;
        }
        public Task<StoredFile> DownloadAsync(string key) => throw new NotImplementedException();
    }

    private sealed class FailingAddSupplierDocumentRepository : ISupplierDocumentRepository
    {
        public Task<SupplierDocument> AddAsync(SupplierDocument supplierDocument)
            => throw new InvalidOperationException("Simulated DB failure");

        public Task<IEnumerable<SupplierDocumentDto>> GetAllBySupplierIdAsync(Guid supplierId) => throw new NotImplementedException();
        public Task<SupplierDocument?> GetByIdAsync(Guid id) => throw new NotImplementedException();
        public Task<SupplierDocument> UpdateAsync(SupplierDocument supplierDocument) => throw new NotImplementedException();
        public Task SoftDeleteAsync(SupplierDocument supplierDocument) => throw new NotImplementedException();
    }

    private sealed class FakeSupplierRepository(Supplier supplier) : ISupplierRepository
    {
        public Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId, bool includeArchived = false)
            => Task.FromResult<Supplier?>(supplier.Id == id && supplier.WeddingId == weddingId ? supplier : null);

        public Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId) => throw new NotImplementedException();
        public Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId) => throw new NotImplementedException();
        public Task<bool> ExistsAsync(Guid id, Guid weddingId, bool includeArchived = false) => throw new NotImplementedException();
        public Task<Supplier> AddAsync(Supplier s) => throw new NotImplementedException();
        public Task<Supplier> UpdateAsync(Supplier s) => throw new NotImplementedException();
        public Task SoftDeleteAsync(Supplier s) => throw new NotImplementedException();
    }

    private sealed class FakeUserRepository(User user) : IUserRepository
    {
        public Task<User?> GetByIdAsync(Guid id) => Task.FromResult<User?>(user.Id == id ? user : null);
        public Task<User> UpdateAsync(User u) => Task.FromResult(u);
        public Task<User?> GetByEmailAsync(string normalizedEmail) => throw new NotImplementedException();
        public Task<User> AddAsync(User u) => throw new NotImplementedException();
        public Task<bool> EmailExistsAsync(string normalizedEmail) => throw new NotImplementedException();
    }

    private sealed class FakePasswordHasher : IPasswordHasherService
    {
        public string HashPassword(User user, string password) => "hashed";
        public bool VerifyPassword(User user, string passwordHash, string providedPassword) => true;
    }

    private sealed class FakeTokenService : ITokenService
    {
        public string GenerateToken(User user) => "token";
    }
}
