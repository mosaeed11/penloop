using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Accounts;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.ToTable("user_sessions");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();

        // Concurrency token: the UPDATE on rotation only matches if the hash is still the one we read.
        // Two refreshes with the same token at the same moment can't both win.
        b.Property(s => s.RefreshTokenHash).HasMaxLength(64).IsUnicode(false).IsRequired().IsConcurrencyToken();
        b.Property(s => s.UserAgent).HasMaxLength(512);
        b.Property(s => s.IpAddress).HasMaxLength(45).IsUnicode(false);

        b.HasIndex(s => s.RefreshTokenHash).IsUnique();
        b.HasIndex(s => s.UserId);

        b.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class UsedRefreshTokenConfiguration : IEntityTypeConfiguration<UsedRefreshToken>
{
    public void Configure(EntityTypeBuilder<UsedRefreshToken> b)
    {
        b.ToTable("used_refresh_tokens");

        // The hash is the lookup key on every refresh, and the primary key keeps it unique:
        // a token can only be marked as used once.
        b.HasKey(t => t.TokenHash);
        b.Property(t => t.TokenHash).HasMaxLength(64).IsUnicode(false);

        b.HasIndex(t => t.SessionId);

        // deleting a session deletes its history
        b.HasOne<UserSession>()
            .WithMany()
            .HasForeignKey(t => t.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class LoginAttemptConfiguration : IEntityTypeConfiguration<LoginAttempt>
{
    public void Configure(EntityTypeBuilder<LoginAttempt> b)
    {
        b.ToTable("login_attempts");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).UseIdentityColumn();

        b.Property(a => a.Email).HasMaxLength(256).IsRequired();
        b.Property(a => a.IpAddress).HasMaxLength(45).IsUnicode(false);

        // No FK to users on purpose: failed attempts for unknown emails get logged too.
        // Both indexes serve the "failures in the last N minutes" check for lockout/rate limit.
        b.HasIndex(a => new { a.Email, a.CreatedAt });
        b.HasIndex(a => new { a.IpAddress, a.CreatedAt });
    }
}

internal sealed class LegalVersionConfiguration : IEntityTypeConfiguration<LegalVersion>
{
    public void Configure(EntityTypeBuilder<LegalVersion> b)
    {
        b.ToTable("legal_versions");
        b.HasKey(v => v.Id);
        b.Property(v => v.Id).ValueGeneratedNever();
        b.Property(v => v.Version).HasMaxLength(20).IsRequired();
        b.HasIndex(v => v.Version).IsUnique();
    }
}

internal sealed class UserLegalAcceptanceConfiguration : IEntityTypeConfiguration<UserLegalAcceptance>
{
    public void Configure(EntityTypeBuilder<UserLegalAcceptance> b)
    {
        b.ToTable("user_legal_acceptances");
        b.HasKey(a => new { a.UserId, a.LegalVersionId });
        b.Property(a => a.IpAddress).HasMaxLength(45).IsUnicode(false);

        b.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // A legal version someone accepted must never be deleted.
        b.HasOne<LegalVersion>()
            .WithMany()
            .HasForeignKey(a => a.LegalVersionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
