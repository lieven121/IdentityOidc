using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
    {
        public DbSet<UserScopeBlock> UserScopeBlocks => Set<UserScopeBlock>();

        /// <summary>Admin center settings (Services/SettingsService).</summary>
        public DbSet<Setting> Settings => Set<Setting>();

        /// <summary>Persisted security audit events (Services/SecurityAudit, Workers/AuditLogWriter).</summary>
        public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();

        /// <summary>
        /// The ASP.NET Core Data Protection key ring (Hosting/DataProtectionConfig). Kept in the
        /// database so cookies and encrypted settings survive restarts and container rebuilds.
        /// </summary>
        public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);
            optionsBuilder.UseOpenIddict();
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<UserScopeBlock>(entity =>
            {
                entity.HasKey(b => new { b.UserId, b.Scope });
                entity.HasIndex(b => b.ClientId);
                entity.HasOne(b => b.User)
                    .WithMany()
                    .HasForeignKey(b => b.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Setting>(entity =>
            {
                entity.HasKey(s => s.Key);
            });

            builder.Entity<AuditLogEntry>(entity =>
            {
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.UserId);
                entity.HasIndex(e => new { e.Category, e.Timestamp });
                entity.Property(e => e.Category).HasConversion<string>().HasMaxLength(20);
            });
        }
    }
}
