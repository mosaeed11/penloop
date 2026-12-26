using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Schedules;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class ScheduleConfiguration : IEntityTypeConfiguration<Schedule>
{
    public void Configure(EntityTypeBuilder<Schedule> b)
    {
        b.ToTable("schedules");
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.Frequency).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.LastRunOutcome).HasConversion<string>().HasMaxLength(20);
        b.Property(s => s.LastRunMessage).HasMaxLength(500);

        b.HasIndex(s => s.ProjectId).IsUnique();             // one schedule per project
        b.HasIndex(s => new { s.IsActive, s.NextRunAt });   // what the scheduler looks for every minute

        b.HasOne<Project>().WithMany().HasForeignKey(s => s.ProjectId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Organization>().WithMany().HasForeignKey(s => s.OrgId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.CreatedBy).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Scan>().WithMany().HasForeignKey(s => s.LastScanId).OnDelete(DeleteBehavior.NoAction);
    }
}
