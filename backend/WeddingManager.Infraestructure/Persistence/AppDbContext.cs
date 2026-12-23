using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WeddingManager.Domain.Constants;
using WeddingManager.Domain.Entities;
using WeddingManager.Domain.Enums;
using WeddingManager.Infraestructure.Diagnostics;

namespace WeddingManager.Infraestructure.Persistence;



    /// <summary>
    /// Entity Framework Core database context for WeddingManager (PostgreSQL).
    /// </summary>
    public class AppDbContext : DbContext
    {
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

        public DbSet<User> Users { get; set; }
        public DbSet<Wedding> Weddings { get; set; }

        public DbSet<WeddingTask> WeddingTasks { get; set; }

        public DbSet<WeddingTaskAssignee> WeddingTaskAssignees { get; set; }

        public DbSet<WeddingUser> WeddingUsers { get; set; }

        public DbSet<Supplier> Suppliers { get; set; }

        public DbSet<SupplierDocument> SupplierDocuments { get ; set; }

        public DbSet<WeddingImage> WeddingImages { get; set; }

        public DbSet<Expense> Expenses { get; set; }

        public DbSet<ExpenseInstallment> ExpenseInstallments { get; set; }

        public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

        public DbSet<WeddingInvitation> WeddingInvitations { get; set; }

        public DbSet<WeddingJoinRequest> WeddingJoinRequests { get; set; }

        public DbSet<GuestGroup> GuestGroups { get; set; }

        public DbSet<Guest> Guests { get; set; }

        public DbSet<GuestCustomField> GuestCustomFields { get; set; }

        public DbSet<ApplicationError> ApplicationErrors { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        // Enforce unique account emails at the database level.
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .Property(u => u.Bio)
            .HasMaxLength(300);

        modelBuilder.Entity<User>()
            .Property(u => u.ProfileImageKey)
            .HasMaxLength(500);

        modelBuilder.Entity<User>()
            .Property(u => u.PreferredLanguage)
            .HasMaxLength(10)
            .IsRequired();

        // Deleting a wedding cascades to its checklist tasks.
        modelBuilder.Entity<WeddingTask>()
            .HasOne(t => t.Wedding)
            .WithMany(w => w.WeddingTasks)
            .HasForeignKey(t => t.WeddingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WeddingTaskAssignee>(entity =>
        {
            entity.HasKey(a => new { a.WeddingTaskId, a.UserId });
            entity.HasIndex(a => a.UserId);

            entity.HasOne(a => a.WeddingTask)
                .WithMany(t => t.Assignees)
                .HasForeignKey(a => a.WeddingTaskId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Composite key ensures at most one membership record per (User, Wedding) pair.
        modelBuilder.Entity<WeddingUser>()
            .HasKey(wu => new { wu.UserId, wu.WeddingId });

        modelBuilder.Entity<WeddingUser>()
            .Property(wu => wu.Role)
            .HasDefaultValue(WeddingRole.Member)
            .HasSentinel((WeddingRole)0);


        modelBuilder.Entity<WeddingUser>()
            .HasOne(wu => wu.User)
            .WithMany(u => u.WeddingUsers)
            .HasForeignKey(wu => wu.UserId);

        modelBuilder.Entity<WeddingUser>()
            .HasOne(wu => wu.Wedding)
            .WithMany(w => w.WeddingUsers)
            .HasForeignKey(wu => wu.WeddingId);

        // New suppliers start in the Researching pipeline stage and default to Other category unless specified.
        modelBuilder.Entity<Supplier>()
            .Property(s => s.Status)
            .HasDefaultValue(SupplierStatus.Researching)
            .HasSentinel((SupplierStatus)0);

        modelBuilder.Entity<Supplier>()
            .Property(s => s.Category)
            .HasDefaultValue(SupplierCategory.Other)
            .HasSentinel((SupplierCategory)0);

        // Deleting a supplier cascades to its document metadata rows.
        modelBuilder.Entity<Supplier>()
            .HasMany(s => s.SupplierDocuments)
            .WithOne(d => d.Supplier)
            .HasForeignKey(d => d.SupplierId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<WeddingImage>(entity =>
        {
            entity.Property(i => i.FileName).HasMaxLength(255);
            entity.Property(i => i.StorageKey).HasMaxLength(500);
            entity.Property(i => i.ContentType).HasMaxLength(100);
            entity.Property(i => i.Caption).HasMaxLength(300);
            entity.Property(i => i.Category)
                .HasDefaultValue(WeddingImageCategory.Other)
                .HasSentinel((WeddingImageCategory)0);
            entity.HasIndex(i => new { i.WeddingId, i.UploadedAt });

            entity.HasOne(i => i.Wedding)
                .WithMany(w => w.WeddingImages)
                .HasForeignKey(i => i.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.UploadedByUser)
                .WithMany()
                .HasForeignKey(i => i.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Wedding>(entity =>
        {
            entity.Property(w => w.PlannedBudget)
                .HasColumnType("numeric(18,2)");

            entity.Property(w => w.DefaultLanguage)
                .HasMaxLength(10)
                .IsRequired()
                .HasDefaultValue(SupportedLanguages.Default);

            entity.Property(w => w.ShareLinkCode)
                .HasMaxLength(64);

            entity.HasIndex(w => w.ShareLinkCode)
                .IsUnique();

            entity.Property(w => w.ConfirmMessage)
                .HasMaxLength(500);

            entity.Property(w => w.DefaultPhoneCountryCode)
                .HasMaxLength(8);

            entity.Property(w => w.InviteMessageTemplate)
                .HasMaxLength(2000);

            entity.Property(w => w.ReminderMessageTemplate)
                .HasMaxLength(2000);
        });

        modelBuilder.Entity<Expense>(entity =>
        {
            entity.Property(e => e.Title).HasMaxLength(150);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.Property(e => e.TotalAmount).HasColumnType("numeric(18,2)");
            entity.Property(e => e.Status)
                .HasDefaultValue(ExpenseStatus.Pending)
                .HasSentinel((ExpenseStatus)0);

            entity.HasOne(e => e.Wedding)
                .WithMany(w => w.Expenses)
                .HasForeignKey(e => e.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Supplier)
                .WithMany()
                .HasForeignKey(e => e.SupplierId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ExpenseInstallment>(entity =>
        {
            entity.Property(i => i.Amount).HasColumnType("numeric(18,2)");
            entity.Property(i => i.Notes).HasMaxLength(200);

            entity.HasOne(i => i.Expense)
                .WithMany(e => e.Installments)
                .HasForeignKey(i => i.ExpenseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.Property(t => t.TokenHash).HasMaxLength(64);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.UserId);

            entity.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WeddingInvitation>(entity =>
        {
            entity.Property(i => i.Email).HasMaxLength(256);
            entity.Property(i => i.TokenHash).HasMaxLength(64);
            entity.HasIndex(i => i.TokenHash).IsUnique();
            entity.HasIndex(i => new { i.WeddingId, i.Email });

            entity.HasOne(i => i.Wedding)
                .WithMany()
                .HasForeignKey(i => i.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.InvitedByUser)
                .WithMany()
                .HasForeignKey(i => i.InvitedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WeddingJoinRequest>(entity =>
        {
            entity.Property(r => r.Status)
                .HasDefaultValue(JoinRequestStatus.Pending)
                .HasSentinel((JoinRequestStatus)0);

            entity.HasIndex(r => new { r.WeddingId, r.Status, r.RequestedAt });
            entity.HasIndex(r => new { r.WeddingId, r.UserId })
                .IsUnique()
                .HasFilter("\"Status\" = 1");

            entity.HasOne(r => r.Wedding)
                .WithMany(w => w.JoinRequests)
                .HasForeignKey(r => r.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.ReviewedByUser)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        var customValuesConverter = new ValueConverter<Dictionary<string, string>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => string.IsNullOrWhiteSpace(v)
                ? new Dictionary<string, string>()
                : JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>());

        var customValuesComparer = new ValueComparer<Dictionary<string, string>>(
            (left, right) => DictionariesEqual(left, right),
            dict => ComputeDictionaryHashCode(dict),
            dict => dict == null ? new Dictionary<string, string>() : new Dictionary<string, string>(dict));

        modelBuilder.Entity<GuestGroup>(entity =>
        {
            entity.Property(g => g.Name).HasMaxLength(150).IsRequired();
            entity.Property(g => g.ContactName).HasMaxLength(120);
            entity.Property(g => g.Phone).HasMaxLength(40);
            entity.Property(g => g.Email).HasMaxLength(256);
            entity.Property(g => g.Side).HasMaxLength(60);
            entity.Property(g => g.ConfirmCode).HasMaxLength(64).IsRequired();
            entity.Property(g => g.GuestNote).HasMaxLength(1000);
            entity.Property(g => g.CustomValues)
                .HasConversion(customValuesConverter, customValuesComparer)
                .HasColumnType("jsonb")
                .IsRequired();

            entity.HasIndex(g => g.ConfirmCode).IsUnique();
            entity.HasIndex(g => g.WeddingId);

            entity.HasOne(g => g.Wedding)
                .WithMany(w => w.GuestGroups)
                .HasForeignKey(g => g.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Guest>(entity =>
        {
            entity.Property(g => g.FullName).HasMaxLength(150).IsRequired();
            entity.Property(g => g.DietaryNotes).HasMaxLength(300);
            entity.Property(g => g.AgeGroup)
                .HasDefaultValue(AgeGroup.Adult)
                .HasSentinel((AgeGroup)0);
            entity.Property(g => g.AttendanceStatus)
                .HasDefaultValue(AttendanceStatus.Pending)
                .HasSentinel((AttendanceStatus)0);

            entity.HasIndex(g => g.GuestGroupId);

            entity.HasOne(g => g.GuestGroup)
                .WithMany(gg => gg.Guests)
                .HasForeignKey(g => g.GuestGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(g => g.UpdatedByUser)
                .WithMany()
                .HasForeignKey(g => g.UpdatedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<GuestCustomField>(entity =>
        {
            entity.Property(f => f.Key).HasMaxLength(50).IsRequired();
            entity.Property(f => f.Label).HasMaxLength(60).IsRequired();
            entity.Property(f => f.DefaultValue).HasMaxLength(200);

            entity.HasIndex(f => new { f.WeddingId, f.Key }).IsUnique();

            entity.HasOne(f => f.Wedding)
                .WithMany(w => w.GuestCustomFields)
                .HasForeignKey(f => f.WeddingId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationError>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ErrorId).IsUnique();
            entity.HasIndex(e => e.TraceId);
            entity.HasIndex(e => e.OccurredAt);
            entity.HasIndex(e => e.ErrorCode);
            entity.HasIndex(e => e.UserId);

            entity.Property(e => e.TraceId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.ExceptionType).HasMaxLength(256).IsRequired();
            entity.Property(e => e.ErrorCode).HasMaxLength(100).IsRequired();
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.HttpMethod).HasMaxLength(16).IsRequired();
            entity.Property(e => e.RequestPath).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Message).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.StackTrace).HasMaxLength(8000);
            entity.Property(e => e.DiagnosticsJson).HasColumnType("jsonb").IsRequired();
        });

        }

        private static bool DictionariesEqual(Dictionary<string, string>? left, Dictionary<string, string>? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null || left.Count != right.Count)
            {
                return false;
            }

            foreach (var (key, value) in left)
            {
                if (!right.TryGetValue(key, out var otherValue) || !string.Equals(value, otherValue, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static int ComputeDictionaryHashCode(Dictionary<string, string>? dict)
        {
            if (dict is null || dict.Count == 0)
            {
                return 0;
            }

            var hash = 0;
            foreach (var (key, value) in dict)
            {
                hash ^= HashCode.Combine(
                    StringComparer.Ordinal.GetHashCode(key),
                    StringComparer.Ordinal.GetHashCode(value));
            }

            return hash;
        }
    }

    