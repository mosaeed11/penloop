using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.ExpertReviews;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Reports;
using Penloop.Domain.Scans;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class ExpertRequestConfiguration : IEntityTypeConfiguration<ExpertRequest>
{
    public void Configure(EntityTypeBuilder<ExpertRequest> b)
    {
        b.ToTable("expert_requests");
        b.HasKey(r => r.Id);
        // client cancel, admin assign and expert open/complete can race; the loser gets 409 concurrent_update
        b.Property<byte[]>("RowVersion").IsRowVersion();
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Notes).HasMaxLength(ExpertRequest.NotesMaxLength);
        b.Property(r => r.FinalSummary).HasMaxLength(8000);
        b.Property(r => r.AssessmentPackageJson).IsRequired();

        // one open request per scan
        b.HasIndex(r => r.ScanId)
            .IsUnique()
            .HasFilter("[Status] IN ('Open', 'Assigned', 'InReview')")
            .HasDatabaseName("UX_expert_requests_one_open_per_scan");
        b.HasIndex(r => new { r.AssignedExpertId, r.Status });
        b.HasIndex(r => new { r.Status, r.CreatedAt });

        b.HasOne<Project>().WithMany().HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Scan>().WithMany().HasForeignKey(r => r.ScanId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.RequestedBy).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.AssignedExpertId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Report>().WithMany().HasForeignKey(r => r.FinalReportId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class ExpertRequestMessageConfiguration : IEntityTypeConfiguration<ExpertRequestMessage>
{
    public void Configure(EntityTypeBuilder<ExpertRequestMessage> b)
    {
        b.ToTable("expert_request_messages");
        b.HasKey(m => m.Id);
        b.Property(m => m.Id).ValueGeneratedNever();
        b.Property(m => m.SenderRole).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.Body).HasMaxLength(ExpertRequestMessage.BodyMaxLength).IsRequired();
        b.HasIndex(m => new { m.RequestId, m.CreatedAt });
        b.HasOne<ExpertRequest>().WithMany().HasForeignKey(m => m.RequestId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.SenderId).OnDelete(DeleteBehavior.NoAction);
    }
}
