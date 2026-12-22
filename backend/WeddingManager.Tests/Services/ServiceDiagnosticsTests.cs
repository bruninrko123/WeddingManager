using System.Text.Json;
using WeddingManager.Application.Diagnostics;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Email;
using WeddingManager.Application.Interfaces;
using WeddingManager.Application.Options;
using WeddingManager.Application.Services;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;

namespace WeddingManager.Tests.Services;

public class ServiceDiagnosticsTests
{
    [Fact]
    public async Task AuthService_Register_RecordsDatabaseCommittedAndRolledBack_WithoutSecrets()
    {
        var diagnostics = new RequestDiagnosticCollector();
        var userRepo = new FakeUserRepository();
        var service = CreateAuthService(userRepo, new FakeResetTokenRepo(), new FakeEmailSender(), diagnostics);

        await service.RegisterAsync(new RegisterRequestDto
        {
            Name = "Clara",
            Email = "clara@example.com",
            Password = "SuperSecretPassword123!"
        });

        var events = diagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], events.Select(e => e.Operation));
        Assert.Equal("Committed", events[1].Metadata?["transactionStatus"]?.ToString());

        var serialized = JsonSerializer.Serialize(events);
        Assert.DoesNotContain("SuperSecretPassword123!", serialized, StringComparison.Ordinal);

        var failingDiagnostics = new RequestDiagnosticCollector();
        var failingRepo = new FakeUserRepository { ThrowOnAdd = new InvalidOperationException("DB down") };
        var failingService = CreateAuthService(failingRepo, new FakeResetTokenRepo(), new FakeEmailSender(), failingDiagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() => failingService.RegisterAsync(new RegisterRequestDto
        {
            Name = "Clara",
            Email = "clara2@example.com",
            Password = "AnotherSecretPassword!"
        }));

        var failedEvents = failingDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveFailed"], failedEvents.Select(e => e.Operation));
        Assert.Equal("RolledBack", failedEvents[1].Metadata?["transactionStatus"]?.ToString());
        Assert.Equal("InvalidOperationException", failedEvents[1].Metadata?["exceptionType"]?.ToString());
    }

    [Fact]
    public async Task AuthService_ForgotPasswordAndResetPassword_RecordDiagnosticsWithoutExposingTokensOrPasswords()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = "Lucas",
            Email = "lucas@example.com",
            PasswordHash = "old-hash"
        };
        var userRepo = new FakeUserRepository(user);
        var resetRepo = new FakeResetTokenRepo();
        var emailSender = new FakeEmailSender { ThrowOnSend = new InvalidOperationException("SMTP failed") };
        var diagnostics = new RequestDiagnosticCollector();
        var service = CreateAuthService(userRepo, resetRepo, emailSender, diagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ForgotPasswordAsync(new ForgotPasswordRequestDto { Email = "lucas@example.com" }));

        var forgotEvents = diagnostics.GetEvents();
        Assert.Equal(
            [
                "PasswordResetTokenInvalidationStarted",
                "PasswordResetTokenInvalidationCompleted",
                "DatabaseSaveStarted",
                "DatabaseSaveCompleted",
                "EmailRenderStarted",
                "EmailRenderCompleted",
                "EmailDeliveryStarted",
                "EmailDeliveryFailed"
            ],
            forgotEvents.Select(e => e.Operation));

        var serializedForgot = JsonSerializer.Serialize(forgotEvents);
        Assert.DoesNotContain("reset-password?token=", serializedForgot, StringComparison.OrdinalIgnoreCase);

        var resetDiagnostics = new RequestDiagnosticCollector();
        var validResetRepo = new FakeResetTokenRepo
        {
            StoredToken = new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                User = user,
                TokenHash = "ignored",
                CreatedAt = DateTime.UtcNow.AddMinutes(-5),
                ExpiresAt = DateTime.UtcNow.AddMinutes(25)
            }
        };
        var resetService = CreateAuthService(userRepo, validResetRepo, new FakeEmailSender(), resetDiagnostics);

        await resetService.ResetPasswordAsync(new ResetPasswordRequestDto
        {
            Token = "raw-reset-token-secret",
            NewPassword = "BrandNewPassword123!"
        });

        var resetEvents = resetDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], resetEvents.Select(e => e.Operation));
        var serializedReset = JsonSerializer.Serialize(resetEvents);
        Assert.DoesNotContain("raw-reset-token-secret", serializedReset, StringComparison.Ordinal);
        Assert.DoesNotContain("BrandNewPassword123!", serializedReset, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WeddingService_RecordsSuccessAndFailureEvents()
    {
        var diagnostics = new RequestDiagnosticCollector();
        var weddingRepo = new FakeWeddingRepository();
        var service = new WeddingService(weddingRepo, new FakeWeddingUserRepository(), new FakeUserRepository(), diagnostics);

        var weddingId = await service.CreateWeddingAsync(new CreateWeddingDto
        {
            Name = "Ana & Pedro",
            WeddingDate = new DateOnly(2027, 6, 12),
            Location = "Lisbon"
        }, Guid.NewGuid());

        Assert.NotEqual(Guid.Empty, weddingId);
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], diagnostics.GetEvents().Select(e => e.Operation));

        var failDiagnostics = new RequestDiagnosticCollector();
        var failRepo = new FakeWeddingRepository { ThrowOnAdd = new InvalidOperationException("DB write failed") };
        var failService = new WeddingService(failRepo, new FakeWeddingUserRepository(), new FakeUserRepository(), failDiagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() => failService.CreateWeddingAsync(new CreateWeddingDto
        {
            Name = "Fail Wedding",
            WeddingDate = new DateOnly(2027, 6, 12),
            Location = "Porto"
        }, Guid.NewGuid()));

        var events = failDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveFailed"], events.Select(e => e.Operation));
        Assert.Equal("RolledBack", events[1].Metadata?["transactionStatus"]?.ToString());
    }

    [Fact]
    public async Task WeddingTaskService_RecordsSuccessAndFailureEvents()
    {
        var weddingId = Guid.NewGuid();
        var diagnostics = new RequestDiagnosticCollector();
        var taskRepo = new FakeWeddingTaskRepository();
        var weddingRepo = new FakeWeddingRepository(new Wedding { Id = weddingId, Name = "Test" });
        var service = new WeddingTaskService(taskRepo, weddingRepo, new FakeWeddingUserRepository(), diagnostics);

        var created = await service.CreateWeddingTaskAsync(weddingId, Guid.NewGuid(), new CreateWeddingTaskDto
        {
            Title = "Book photographer",
            Description = "Confirm package"
        });

        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], diagnostics.GetEvents().Select(e => e.Operation));

        var failDiagnostics = new RequestDiagnosticCollector();
        var failTaskRepo = new FakeWeddingTaskRepository { ThrowOnDelete = new InvalidOperationException("Delete failed") };
        var failService = new WeddingTaskService(failTaskRepo, weddingRepo, new FakeWeddingUserRepository(), failDiagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() => failService.DeleteWeddingTaskAsync(created.Id, weddingId));
        var failEvents = failDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveFailed"], failEvents.Select(e => e.Operation));
        Assert.Equal("RolledBack", failEvents[1].Metadata?["transactionStatus"]?.ToString());
    }

    [Fact]
    public async Task SupplierService_RecordsSuccessAndFailureEvents()
    {
        var weddingId = Guid.NewGuid();
        var diagnostics = new RequestDiagnosticCollector();
        var supplierRepo = new FakeSupplierRepository();
        var service = new SupplierService(supplierRepo, diagnostics);

        var supplier = await service.CreateSupplierAsync(new CreateSupplierDto
        {
            Name = "Bloom Studio",
            Email = "bloom@example.com",
            Category = SupplierCategory.FloralsAndDecor,
            Status = SupplierStatus.Quoted
        }, weddingId);

        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveCompleted"], diagnostics.GetEvents().Select(e => e.Operation));

        var failDiagnostics = new RequestDiagnosticCollector();
        var failRepo = new FakeSupplierRepository(supplier) { ThrowOnSoftDelete = new InvalidOperationException("Archive failed") };
        var failService = new SupplierService(failRepo, failDiagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() => failService.SoftDeleteSupplierAsync(supplier.Id, weddingId));
        var failEvents = failDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveFailed"], failEvents.Select(e => e.Operation));
        Assert.Equal("ArchiveSupplier", failEvents[1].Metadata?["operation"]?.ToString());
    }

    [Fact]
    public async Task WeddingMemberService_RecordsAddUpdateRemoveAndFailureEvents()
    {
        var weddingId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var ownerUser = new User { Id = ownerId, Name = "Owner", Email = "owner@example.com" };
        var targetUser = new User { Id = targetId, Name = "Planner", Email = "planner@example.com" };

        var memberRepo = new FakeWeddingUserRepository();
        memberRepo.Memberships[(ownerId, weddingId)] = new WeddingUser
        {
            UserId = ownerId,
            WeddingId = weddingId,
            Role = WeddingRole.Owner,
            JoinedAt = DateTime.UtcNow,
            User = ownerUser
        };

        var userRepo = new FakeUserRepository(ownerUser, targetUser);
        var diagnostics = new RequestDiagnosticCollector();
        var service = new WeddingMemberService(memberRepo, userRepo, new FakeWeddingTaskRepository(), diagnostics);

        await service.AddMemberAsync(weddingId, ownerId, new AddWeddingMemberDto
        {
            Email = targetUser.Email,
            Role = WeddingRole.Planner
        });

        await service.UpdateMemberRoleAsync(weddingId, targetId, ownerId, new UpdateWeddingMemberRoleDto
        {
            Role = WeddingRole.Member
        });

        await service.RemoveMemberAsync(weddingId, targetId, ownerId);

        var events = diagnostics.GetEvents();
        Assert.Equal(6, events.Count);
        Assert.Equal("AddMember", events[1].Metadata?["operation"]?.ToString());
        Assert.Equal("Planner", events[3].Metadata?["previousRole"]?.ToString());
        Assert.Equal("Member", events[3].Metadata?["newRole"]?.ToString());
        Assert.Equal("RemoveMember", events[5].Metadata?["operation"]?.ToString());

        memberRepo.Memberships[(targetId, weddingId)] = new WeddingUser
        {
            UserId = targetId,
            WeddingId = weddingId,
            Role = WeddingRole.Planner,
            JoinedAt = DateTime.UtcNow,
            User = targetUser
        };
        memberRepo.ThrowOnRemove = new InvalidOperationException("Remove failed");
        var failDiagnostics = new RequestDiagnosticCollector();
        var failService = new WeddingMemberService(memberRepo, userRepo, new FakeWeddingTaskRepository(), failDiagnostics);

        await Assert.ThrowsAsync<InvalidOperationException>(() => failService.RemoveMemberAsync(weddingId, targetId, ownerId));
        var failEvents = failDiagnostics.GetEvents();
        Assert.Equal(["DatabaseSaveStarted", "DatabaseSaveFailed"], failEvents.Select(e => e.Operation));
        Assert.Equal("RolledBack", failEvents[1].Metadata?["transactionStatus"]?.ToString());
    }

    private static AuthService CreateAuthService(
        FakeUserRepository userRepo,
        FakeResetTokenRepo resetRepo,
        FakeEmailSender emailSender,
        IRequestDiagnostics diagnostics)
    {
        return new AuthService(
            userRepo,
            new StubPasswordHasher(),
            new StubTokenService(),
            resetRepo,
            new StubEmailRenderer(),
            emailSender,
            new AppSettings { FrontendUrl = "http://localhost:4200" },
            diagnostics);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        private readonly Dictionary<Guid, User> _byId = [];
        private readonly Dictionary<string, User> _byEmail = new(StringComparer.OrdinalIgnoreCase);

        public FakeUserRepository(params User[] users)
        {
            foreach (var user in users)
            {
                _byId[user.Id] = user;
                _byEmail[user.Email] = user;
            }
        }

        public Exception? ThrowOnAdd { get; init; }

        public Task<User?> GetByIdAsync(Guid id) => Task.FromResult(_byId.GetValueOrDefault(id));
        public Task<User?> GetByEmailAsync(string normalizedEmail) => Task.FromResult(_byEmail.GetValueOrDefault(normalizedEmail));
        public Task<bool> EmailExistsAsync(string normalizedEmail) => Task.FromResult(_byEmail.ContainsKey(normalizedEmail));

        public Task<User> AddAsync(User user)
        {
            if (ThrowOnAdd is not null)
            {
                throw ThrowOnAdd;
            }

            _byId[user.Id] = user;
            _byEmail[user.Email] = user;
            return Task.FromResult(user);
        }

        public Task<User> UpdateAsync(User user) => Task.FromResult(user);
    }

    private sealed class FakeResetTokenRepo : IPasswordResetTokenRepository
    {
        public PasswordResetToken? StoredToken { get; init; }
        public Task InvalidateActiveTokensForUserAsync(Guid userId) => Task.CompletedTask;
        public Task<PasswordResetToken> AddAsync(PasswordResetToken token) => Task.FromResult(token);
        public Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash) => Task.FromResult(StoredToken);
        public Task SaveChangesAsync() => Task.CompletedTask;
    }

    private sealed class StubEmailRenderer : IEmailTemplateRenderer
    {
        public Task<RenderedEmailDto> RenderAsync(IEmailTemplate template, CancellationToken cancellationToken = default)
            => Task.FromResult(new RenderedEmailDto("Reset", "<p>Reset</p>", "Reset"));
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public Exception? ThrowOnSend { get; init; }

        public Task SendAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string plainTextBody,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnSend is not null)
            {
                throw ThrowOnSend;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class StubPasswordHasher : IPasswordHasherService
    {
        public string HashPassword(User user, string password) => "hashed";
        public bool VerifyPassword(User user, string passwordHash, string providedPassword) => true;
    }

    private sealed class StubTokenService : ITokenService
    {
        public string GenerateToken(User user) => "jwt-token";
    }

    private sealed class FakeWeddingRepository : IWeddingRepository
    {
        private readonly Dictionary<Guid, Wedding> _weddings = [];

        public FakeWeddingRepository(params Wedding[] weddings)
        {
            foreach (var wedding in weddings)
            {
                _weddings[wedding.Id] = wedding;
            }
        }

        public Exception? ThrowOnAdd { get; init; }

        public Task<Wedding> AddAsync(Wedding wedding) => Task.FromResult(wedding);

        public Task<Wedding> AddWithOwnerAsync(Wedding wedding, Guid ownerUserId)
        {
            if (ThrowOnAdd is not null)
            {
                throw ThrowOnAdd;
            }

            _weddings[wedding.Id] = wedding;
            return Task.FromResult(wedding);
        }

        public Task<Wedding?> GetByIdAsync(Guid id) => Task.FromResult(_weddings.GetValueOrDefault(id));
        public Task<Wedding?> GetByShareLinkCodeAsync(string code)
            => Task.FromResult(_weddings.Values.FirstOrDefault(w => w.ShareLinkCode == code));
        public Task<IEnumerable<Wedding>> GetAllAsync() => Task.FromResult<IEnumerable<Wedding>>(_weddings.Values);
        public Task<IEnumerable<(Wedding Wedding, WeddingRole Role)>> GetAllByUserIdAsync(Guid userId) => throw new NotImplementedException();
        public Task<Wedding> UpdateAsync(Wedding wedding) => Task.FromResult(wedding);
        public Task DeleteAsync(Wedding wedding) => Task.CompletedTask;
    }

    private sealed class FakeWeddingTaskRepository : IWeddingTaskRepository
    {
        public Exception? ThrowOnDelete { get; init; }

        public Task<WeddingTask> AddAsync(WeddingTask weddingTask) => Task.FromResult(weddingTask);
        public Task<IEnumerable<WeddingTask>> GetTasksByWeddingIdAsync(Guid weddingId) => Task.FromResult<IEnumerable<WeddingTask>>([]);
        public Task<WeddingTask?> GetByIdAsync(Guid id, Guid weddingId) => Task.FromResult<WeddingTask?>(null);
        public Task<WeddingTask> UpdateAsync(WeddingTask weddingTask) => Task.FromResult(weddingTask);
        public Task<WeddingTask> UpdateWithAssigneesAsync(WeddingTask updatedTask, IReadOnlyCollection<Guid>? assigneeUserIds) => Task.FromResult(updatedTask);
        public Task RemoveUserFromWeddingTasksAsync(Guid weddingId, Guid userId) => Task.CompletedTask;

        public Task<Guid> DeleteAsync(Guid id, Guid weddingId)
        {
            if (ThrowOnDelete is not null)
            {
                throw ThrowOnDelete;
            }

            return Task.FromResult(id);
        }
    }

    private sealed class FakeSupplierRepository : ISupplierRepository
    {
        private readonly Dictionary<Guid, Supplier> _suppliers = [];

        public FakeSupplierRepository(params Supplier[] suppliers)
        {
            foreach (var supplier in suppliers)
            {
                _suppliers[supplier.Id] = supplier;
            }
        }

        public Exception? ThrowOnSoftDelete { get; init; }

        public Task<Supplier> AddAsync(Supplier supplier)
        {
            _suppliers[supplier.Id] = supplier;
            return Task.FromResult(supplier);
        }

        public Task<Supplier?> GetByIdAsync(Guid id, Guid weddingId, bool includeArchived = false)
            => Task.FromResult(_suppliers.Values.FirstOrDefault(s => s.Id == id && s.WeddingId == weddingId));

        public Task<IEnumerable<Supplier>> GetAllAsync(Guid weddingId) => Task.FromResult<IEnumerable<Supplier>>(_suppliers.Values);
        public Task<IEnumerable<Supplier>> GetArchivedAsync(Guid weddingId) => Task.FromResult<IEnumerable<Supplier>>([]);
        public Task<Supplier> UpdateAsync(Supplier supplier) => Task.FromResult(supplier);

        public Task SoftDeleteAsync(Supplier supplier)
        {
            if (ThrowOnSoftDelete is not null)
            {
                throw ThrowOnSoftDelete;
            }

            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(Guid id, Guid weddingId, bool includeArchived = false) => Task.FromResult(false);
    }

    private sealed class FakeWeddingUserRepository : IWeddingUserRepository
    {
        public Dictionary<(Guid UserId, Guid WeddingId), WeddingUser> Memberships { get; } = [];
        public Exception? ThrowOnRemove { get; set; }

        public Task<WeddingUser?> GetMembershipAsync(Guid userId, Guid weddingId)
            => Task.FromResult(Memberships.GetValueOrDefault((userId, weddingId)));

        public Task<IEnumerable<WeddingUser>> GetMembersByWeddingIdAsync(Guid weddingId)
            => Task.FromResult<IEnumerable<WeddingUser>>(Memberships.Values.Where(m => m.WeddingId == weddingId));

        public Task<WeddingUser> AddAsync(WeddingUser weddingUser)
        {
            Memberships[(weddingUser.UserId, weddingUser.WeddingId)] = weddingUser;
            return Task.FromResult(weddingUser);
        }

        public Task<WeddingUser> UpdateAsync(WeddingUser weddingUser) => Task.FromResult(weddingUser);

        public Task RemoveAsync(WeddingUser weddingUser)
        {
            if (ThrowOnRemove is not null)
            {
                throw ThrowOnRemove;
            }

            Memberships.Remove((weddingUser.UserId, weddingUser.WeddingId));
            return Task.CompletedTask;
        }

        public Task<int> CountOwnersAsync(Guid weddingId)
            => Task.FromResult(Memberships.Values.Count(m => m.WeddingId == weddingId && m.Role == WeddingRole.Owner));
    }
}
