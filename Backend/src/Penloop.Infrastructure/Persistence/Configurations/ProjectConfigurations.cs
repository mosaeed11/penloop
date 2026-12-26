using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> b)
    {
        b.ToTable("projects");
        b.HasKey(p => p.Id);
        b.Property(p => p.Id).ValueGeneratedNever();
        b.Property(p => p.Name).HasMaxLength(Project.NameMaxLength).IsRequired();
        b.Property(p => p.Notes).HasMaxLength(Project.NotesMaxLength);

        b.HasOne<Organization>().WithMany().HasForeignKey(p => p.OrgId).OnDelete(DeleteBehavior.Cascade);
        // keep the project if the user who created it is deleted later
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.CreatedBy).OnDelete(DeleteBehavior.NoAction);

        // the projects page lists an organization's projects, newest first
        b.HasIndex(p => new { p.OrgId, p.CreatedAt });
    }
}

internal sealed class ProjectDomainConfiguration : IEntityTypeConfiguration<ProjectDomain>
{
    public void Configure(EntityTypeBuilder<ProjectDomain> b)
    {
        b.ToTable("domains");
        b.HasKey(d => d.Id);
        b.Property(d => d.Id).ValueGeneratedNever();
        b.Property(d => d.Hostname).HasMaxLength(Hostname.MaxLength).IsUnicode(false).IsRequired();
        b.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(d => d.VerificationToken).HasMaxLength(100).IsUnicode(false);
        b.Property(d => d.LastCheckOutcome).HasConversion<string>().HasMaxLength(30);
        // A DNS check takes time. If the hostname or token changes meanwhile, the check must not save "verified".
        b.Property<byte[]>("RowVersion").IsRowVersion();

        // one domain per project
        b.HasIndex(d => d.ProjectId).IsUnique();
        // an organization can't add the same site twice
        b.HasIndex(d => new { d.OrgId, d.Hostname }).IsUnique();

        b.HasOne<Project>().WithOne().HasForeignKey<ProjectDomain>(d => d.ProjectId).OnDelete(DeleteBehavior.Cascade);
        // org_id is copied from the project for the tenant filter; the project FK already ties it to the org
        b.HasOne<Organization>().WithMany().HasForeignKey(d => d.OrgId).OnDelete(DeleteBehavior.NoAction);
    }
}
