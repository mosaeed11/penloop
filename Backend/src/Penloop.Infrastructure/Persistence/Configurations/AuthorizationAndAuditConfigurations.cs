using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Audit;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class ScanAuthorizationConfiguration : IEntityTypeConfiguration<ScanAuthorization>
{
    public void Configure(EntityTypeBuilder<ScanAuthorization> b)
    {
        b.ToTable("authorizations");
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.Property(a => a.Hostname).HasMaxLength(Hostname.MaxLength).IsUnicode(false).IsRequired();

        // stored as JSON arrays: ["*.example.com","shop.example.com"]
        b.PrimitiveCollection(a => a.InScope).HasColumnName("InScopeJson").IsRequired();
        b.PrimitiveCollection(a => a.OutOfScope).HasColumnName("OutOfScopeJson").IsRequired();

        b.Property(a => a.Profile).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.RulesOfEngagement).HasMaxLength(ScanAuthorization.RulesMaxLength).IsRequired();
        b.Property(a => a.PolicyVersion).HasMaxLength(20).IsRequired();
        b.Property(a => a.AcceptedFromIp).HasMaxLength(45).IsUnicode(false);
        b.Property(a => a.RevokedReason).HasConversion<string>().HasMaxLength(40);

        // "the active authorization of this project" is the hot query
        b.HasIndex(a => new { a.ProjectId, a.RevokedAt, a.ExpiresAt });
        // One authorization in force per project. Two signatures at the same moment: the second gets 409.
        b.HasIndex(a => a.ProjectId)
            .IsUnique()
            .HasFilter("[RevokedAt] IS NULL")
            .HasDatabaseName("UX_authorizations_one_active_per_project");

        // Legal evidence: deleting a project must not silently delete what the client signed.
        b.HasOne<Project>().WithMany().HasForeignKey(a => a.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(a => a.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.AcceptedBy).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        // Created by hand-written SQL in the AddDomainVerificationAndAuthorization migration, because EF
        // can't create a ledger table. EF still maps it so we can INSERT and SELECT through the DbContext.
        b.ToTable("audit_logs", t => t.ExcludeFromMigrations());
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.Property(a => a.ActorType).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.Action).HasMaxLength(100).IsUnicode(false).IsRequired();
        b.Property(a => a.TargetType).HasMaxLength(50).IsUnicode(false).IsRequired();
        b.Property(a => a.IpAddress).HasMaxLength(45).IsUnicode(false);
    }
}
