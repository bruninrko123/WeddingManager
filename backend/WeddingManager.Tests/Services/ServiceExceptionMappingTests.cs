using Microsoft.Extensions.Logging.Abstractions;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Exceptions;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Services;

public class ServiceExceptionMappingTests
{
    [Fact]
    public async Task WeddingTaskService_ThrowsNotFoundException_WhenWeddingOrTaskIsMissing()
    {
        var service = new WeddingTaskService(
            new EmptyWeddingTaskRepository(),
            new EmptyWeddingRepository(),
            new EmptyWeddingUserRepository(),
            new RequestDiagnosticCollector());

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateWeddingTaskAsync(Guid.NewGuid(), Guid.NewGuid(), new CreateWeddingTaskDto { Title = "Book venue" }));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.UpdateWeddingTaskAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new UpdateWeddingTaskDto { Title = "Book venue" }));
    }

    [Fact]
    public async Task SupplierDocumentService_ThrowsExplicitAppExceptions_ForValidationNotFoundAndArchivedConflict()
    {
        var supplierId = Guid.NewGuid();
        var weddingId = Guid.NewGuid();
        var docId = Guid.NewGuid();
        var archivedDoc = new SupplierDocument
        {
            Id = docId,
            SupplierId = supplierId,
            FileName = "quote.pdf",
            StorageKey = "suppliers/doc.pdf"
        };
        archivedDoc.Archive();

        var service = new SupplierDocumentService(
            new StubSupplierDocumentRepository(archivedDoc),
            new StubFileStorage(),
            new StubSupplierRepository(supplierId, weddingId),
            new RequestDiagnosticCollector(),
            NullLogger<SupplierDocumentService>.Instance);

        await using var emptyStream = new MemoryStream();
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UploadSupplierDocumentAsync(supplierId, weddingId, emptyStream, "a.pdf", "application/pdf"));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetAllSupplierDocumentsAsync(Guid.NewGuid(), weddingId));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.DownloadSupplierDocumentAsync(docId, supplierId, weddingId));
    }

    [Fact]
    public async Task AccountService_ThrowsValidationAndConflictExceptions()
    {
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Name = "Alice",
            Email = "alice@example.com",
            PasswordHash = "hash"
        };

        var service = new AccountService(
            new StubUserRepository(user, duplicateEmail: "taken@example.com"),
            new StubPasswordHasher(valid: true),
            new StubTokenService(),
            new StubFileStorage(),
            new RequestDiagnosticCollector(),
            NullLogger<AccountService>.Instance);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpdateProfileAsync(userId, new UpdateProfileDto { Name = "   " }));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateEmailAsync(userId, new UpdateEmailDto
            {
                NewEmail = "taken@example.com",
                CurrentPassword = "secret"
            }));
    }

    private sealed class EmptyWeddingTaskRepository : IWeddingTaskRepository
    {
        public Task<WeddingTask> AddAsync(WeddingTask weddingTask) => throw new NotImplementedException();
        public Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId) => throw new NotImplementedException();
        public Task<WeddingTask?> GetByIdAsync(Guid id, Guid weddingId) => Task.FromResult<WeddingTask?>(null);
        public Task<WeddingTask> UpdateAsync(WeddingTask weddingTask) => throw new NotImplementedException();
        public Task<WeddingTask> UpdateWithAssigneesAsync(WeddingTask updatedTask, IReadOnlyCollection<Guid>? assigneeUserIds) => throw new NotImplementedException();
        public Task RemoveUserFromWeddingTasksAsync(Guid weddingId, Guid userId) => Task.CompletedTask;
        public Task<Guid> DeleteAsync(Guid id, Guid weddingId) => throw new NotImplementedException();
    }

    private sealed class EmptyWeddingUserRepository : IWeddingUserRepository
    {
        public Task<WeddingUser?> GetMembershipAsync(Guid userId, Guid weddingId) => Task.FromResult<WeddingUser?>(null);
        public Task<IEnumerable<WeddingUser>> GetMembersByWeddingIdAsync(Guid weddingId) => Task.FromResult<IEnumerable<WeddingUser>>([]);
        public Task<WeddingUser> AddAsync(WeddingUser membership) => throw new NotImplementedException();
        public Task<WeddingUser> UpdateAsync(WeddingUser membership) => throw new NotImplementedException();
        public Task RemoveAsync(WeddingUser membership) => throw new NotImplementedException();
        public Task<int> CountOwnersAsync(Guid weddingId) => Task.FromResult(0);
    }

    private sealed class EmptyWeddingRepository : IWeddingRepository
    {
        public Task<Wedding> AddAsync(Wedding wedding) => throw new NotImplementedException();
        public Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId) => throw new NotImplementedException();
        public Task<Wedding?> GetByIdAsync(Guid id) => Task.FromResult<Wedding?>(null);
        public Task<Wedding?> GetByShareLinkCodeAsync(string code) => Task.FromResult<Wedding?>(null);
        public Task<IEnumerable<Wedding>> GetAllAsync() => throw new NotImplementedException();
        public Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId) => throw new NotImplementedException();
        public Task<Wedding> UpdateAsync(Wedding wedding) => throw new NotImplementedException();
        public Task DeleteAsync(Wedding wedding) => throw new NotImplementedException();
    }

    private sealed class StubSupplierDocumentRepository(SupplierDocument doc) : ISupplierDocumentRepository
    {
        public Task<SupplierDocument> AddAsync(SupplierDocument supplierDocument) => throw new NotImplementedException();
        public Task<SupplierDocument?> GetByIdAsync(Guid id) => Task.FromResult<SupplierDocument?>(id == doc.Id ? doc : null);
        public Task<IEnumerable<SupplierDocumentDto>> GetAllBySupplierIdAsync(Guid supplierId) => throw new NotImplementedException();
        public Task<SupplierDocument> UpdateAsync(SupplierDocument supplierDocument) => throw new NotImplementedException();
        public Task SoftDeleteAsync(SupplierDocument supplierDocument) => Task.CompletedTask;
    }

    private sealed class StubSupplierRepository(Guid supplierId, Guid weddingId) : ISupplierRepository
    {
        public Task<Supplier> AddAsync(Supplier supplier) => throw new NotImplementedException();
        public Task<Supplier?> GetByIdAsync(Guid id, Guid wId, bool includeArchived = false) => throw new NotImplementedException();
        public Task<IEnumerable<Supplier>> GetAllAsync(Guid wId) => throw new NotImplementedException();
        public Task<IEnumerable<Supplier>> GetArchivedAsync(Guid wId) => throw new NotImplementedException();
        public Task<Supplier> UpdateAsync(Supplier supplier) => throw new NotImplementedException();
        public Task SoftDeleteAsync(Supplier supplier) => throw new NotImplementedException();
        public Task<bool> ExistsAsync(Guid id, Guid wId, bool includeArchived = false)
            => Task.FromResult(id == supplierId && wId == weddingId);
    }

    private sealed class StubUserRepository(User user, string duplicateEmail) : IUserRepository
    {
        public Task<User?> GetByIdAsync(Guid id) => Task.FromResult<User?>(id == user.Id ? user : null);
        public Task<User?> GetByEmailAsync(string normalizedEmail) => Task.FromResult<User?>(null);
        public Task<bool> EmailExistsAsync(string normalizedEmail)
            => Task.FromResult(string.Equals(normalizedEmail, duplicateEmail, StringComparison.OrdinalIgnoreCase));
        public Task<User> AddAsync(User u) => throw new NotImplementedException();
        public Task<User> UpdateAsync(User u) => Task.FromResult(u);
    }

    private sealed class StubPasswordHasher(bool valid) : IPasswordHasherService
    {
        public string HashPassword(User user, string password) => "hash";
        public bool VerifyPassword(User user, string passwordHash, string providedPassword) => valid;
    }

    private sealed class StubTokenService : ITokenService
    {
        public string GenerateToken(User user) => "token";
    }

    private sealed class StubFileStorage : IFileStorage
    {
        public Task<string> UploadAsync(Stream file, string key, string contentType) => Task.FromResult(key);
        public Task<string> UpdateAsync(Stream file, string key, string contentType) => Task.FromResult(key);
        public Task DeleteAsync(string key) => Task.CompletedTask;
        public Task<StoredFile> DownloadAsync(string key) => throw new NotImplementedException();
    }
}
