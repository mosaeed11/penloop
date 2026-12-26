using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class MethodologyVersionConfiguration : IEntityTypeConfiguration<MethodologyVersion>
{
    public void Configure(EntityTypeBuilder<MethodologyVersion> b)
    {
        b.ToTable("methodology_versions");
        b.HasKey(v => v.Id);
        b.Property(v => v.Id).ValueGeneratedNever();
        b.Property(v => v.Version).HasMaxLength(20).IsUnicode(false).IsRequired();
        b.Property(v => v.Changelog).HasMaxLength(4000);
        b.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(v => v.Version).IsUnique();
        // one draft at a time, enforced by the database too (two admins at the same moment)
        b.HasIndex(v => v.Status)
            .IsUnique()
            .HasFilter("[Status] = 'Draft'")
            .HasDatabaseName("UX_methodology_versions_one_draft");
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(v => v.CreatedBy).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class MethodologyTestConfiguration : IEntityTypeConfiguration<MethodologyTest>
{
    public void Configure(EntityTypeBuilder<MethodologyTest> b)
    {
        b.ToTable("methodology_tests");
        b.HasKey(t => t.Id);
        b.Property(t => t.Id).ValueGeneratedNever();
        b.Property(t => t.TestId).HasMaxLength(50).IsUnicode(false).IsRequired();
        b.Property(t => t.Name).HasMaxLength(200).IsRequired();
        b.Property(t => t.Category).HasMaxLength(100).IsRequired();
        b.Property(t => t.OwaspMapping).HasMaxLength(100);
        b.Property(t => t.Conditions).HasMaxLength(MethodologyTest.TextMaxLength);
        b.Property(t => t.EvidenceRequirements).HasMaxLength(MethodologyTest.TextMaxLength);
        b.HasIndex(t => new { t.VersionId, t.TestId }).IsUnique();
        b.HasOne<MethodologyVersion>().WithMany().HasForeignKey(t => t.VersionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class WorkerConfiguration : IEntityTypeConfiguration<Worker>
{
    public void Configure(EntityTypeBuilder<Worker> b)
    {
        b.ToTable("workers");
        b.HasKey(w => w.Id);
        b.Property(w => w.Id).ValueGeneratedNever();
        b.Property(w => w.Name).HasMaxLength(Worker.NameMaxLength).IsRequired();
        // SHA-256 in hex; the key itself is shown once and never stored
        b.Property(w => w.ApiKeyHash).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
        b.Property(w => w.ApiKeyPrefix).HasMaxLength(12).IsUnicode(false).IsRequired();
        b.Property(w => w.Version).HasMaxLength(50);
        b.HasIndex(w => w.ApiKeyHash).IsUnique();
        b.HasIndex(w => w.Name).IsUnique();
    }
}

internal sealed class WorkerCommandConfiguration : IEntityTypeConfiguration<WorkerCommand>
{
    public void Configure(EntityTypeBuilder<WorkerCommand> b)
    {
        b.ToTable("worker_commands");
        b.HasKey(c => c.Id);
        b.Property(c => c.Id).ValueGeneratedNever();
        b.Property(c => c.Type).HasConversion<string>().HasMaxLength(30);
        b.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(c => new { c.WorkerId, c.Status });
        b.HasOne<Worker>().WithMany().HasForeignKey(c => c.WorkerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.RequestedBy).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class ScanConfiguration : IEntityTypeConfiguration<Scan>
{
    public void Configure(EntityTypeBuilder<Scan> b)
    {
        b.ToTable("scans");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Stage).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Profile).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.Trigger).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.FailureReason).HasMaxLength(Scan.FailureReasonMaxLength);

        // The counts live on the scan row as plain columns (Summary_Critical, ...).
        b.ComplexProperty(s => s.Summary);

        // Two requests saving the same scan (a cancel and a worker update at the same moment):
        // the second one fails instead of silently overwriting the first.
        b.Property<byte[]>("RowVersion").IsRowVersion();

        // At most one active scan per project, guaranteed by the database even under a double click.
        b.HasIndex(s => s.ProjectId)
            .IsUnique()
            .HasFilter("[Status] IN ('Queued', 'Running', 'Cancelling')")
            .HasDatabaseName("UX_scans_one_active_per_project");

        b.HasIndex(s => new { s.ProjectId, s.QueuedAt });
        b.HasIndex(s => new { s.Status, s.QueuedAt }); // the worker queue
        b.HasIndex(s => new { s.OrgId, s.QueuedAt });  // monthly limit and admin lists

        b.HasOne<Project>().WithMany().HasForeignKey(s => s.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(s => s.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ScanAuthorization>().WithMany().HasForeignKey(s => s.AuthorizationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<MethodologyVersion>().WithMany().HasForeignKey(s => s.MethodologyVersionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Worker>().WithMany().HasForeignKey(s => s.WorkerId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.RequestedBy).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class FindingConfiguration : IEntityTypeConfiguration<Finding>
{
    public void Configure(EntityTypeBuilder<Finding> b)
    {
        b.ToTable("findings");
        b.HasKey(f => f.Id);
        b.Property(f => f.Id).ValueGeneratedNever();
        b.Property(f => f.Fingerprint).HasMaxLength(64).IsUnicode(false).IsFixedLength().IsRequired();
        b.Property(f => f.TestId).HasMaxLength(50).IsUnicode(false).IsRequired();
        b.Property(f => f.Category).HasMaxLength(100).IsRequired();
        b.Property(f => f.Asset).HasMaxLength(Hostname.MaxLength).IsUnicode(false).IsRequired();
        b.Property(f => f.Endpoint).HasMaxLength(2000).IsRequired();
        b.Property(f => f.Parameter).HasMaxLength(200);
        b.Property(f => f.FalsePositiveReason).HasMaxLength(Finding.FalsePositiveReasonMaxLength);

        // the same vulnerability is one row per project, however many scans see it
        b.HasIndex(f => new { f.ProjectId, f.Fingerprint }).IsUnique();

        b.HasOne<Project>().WithMany().HasForeignKey(f => f.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(f => f.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.FalsePositiveMarkedBy).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class ScanFindingConfiguration : IEntityTypeConfiguration<ScanFinding>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<ScanFinding> b)
    {
        b.ToTable("scan_findings");
        b.HasKey(f => f.Id);
        b.Property(f => f.Id).ValueGeneratedNever();
        b.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(f => f.Severity).HasConversion<string>().HasMaxLength(20);
        b.Property(f => f.Source).HasConversion<string>().HasMaxLength(20);
        b.Property(f => f.ValidationStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(f => f.Title).HasMaxLength(ScanFinding.TitleMaxLength).IsRequired();
        b.Property(f => f.Description).HasMaxLength(ScanFinding.TextMaxLength);
        b.Property(f => f.Impact).HasMaxLength(ScanFinding.TextMaxLength);
        b.Property(f => f.Remediation).HasMaxLength(ScanFinding.TextMaxLength);
        b.Property(f => f.HttpMethod).HasMaxLength(10).IsUnicode(false);
        b.Property(f => f.ValidationNote).HasMaxLength(Finding.FalsePositiveReasonMaxLength);

        // Evidence is already masked when it gets here; stored as one JSON column.
        b.Property(f => f.Evidence)
            .HasColumnName("EvidenceJson")
            .HasConversion(
                e => e == null ? null : JsonSerializer.Serialize(e, Json),
                s => s == null ? null : JsonSerializer.Deserialize<Evidence>(s, Json),
                new ValueComparer<Evidence?>((a, c) => Equals(a, c), e => e == null ? 0 : e.GetHashCode(), e => e));

        // a finding appears at most once in a scan
        b.HasIndex(f => new { f.ScanId, f.FindingId }).IsUnique();
        b.HasIndex(f => new { f.FindingId, f.DetectedAt }); // history of one finding

        b.HasOne<Scan>().WithMany().HasForeignKey(f => f.ScanId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Finding>().WithMany().HasForeignKey(f => f.FindingId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Organization>().WithMany().HasForeignKey(f => f.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.AddedByExpertId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.ValidatedBy).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class ReportConfiguration : IEntityTypeConfiguration<Penloop.Domain.Reports.Report>
{
    public void Configure(EntityTypeBuilder<Penloop.Domain.Reports.Report> b)
    {
        b.ToTable("reports");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.FilePath).HasMaxLength(300);
        b.Property(r => r.FailureReason).HasMaxLength(1000);

        // One automated report per scan; one expert report per expert request. No filter: EF would
        // otherwise add "WHERE ExpertRequestId IS NOT NULL", which leaves automated reports unchecked.
        // Unfiltered, SQL Server treats the NULLs as equal, which is exactly the rule we want.
        b.HasIndex(r => new { r.ScanId, r.Kind, r.ExpertRequestId }).IsUnique().HasFilter(null);

        b.HasOne<Scan>().WithMany().HasForeignKey(r => r.ScanId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.GeneratedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
