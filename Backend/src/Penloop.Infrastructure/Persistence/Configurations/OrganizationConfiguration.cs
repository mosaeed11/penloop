using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("organizations");
        b.HasKey(o => o.Id);
        b.Property(o => o.Id).ValueGeneratedNever();
        b.Property(o => o.Name).HasMaxLength(200).IsRequired();

        b.HasMany(o => o.Members)
            .WithOne()
            .HasForeignKey(m => m.OrgId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Navigation(o => o.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OrgMemberConfiguration : IEntityTypeConfiguration<OrgMember>
{
    public void Configure(EntityTypeBuilder<OrgMember> b)
    {
        b.ToTable("org_members");
        b.HasKey(m => new { m.OrgId, m.UserId });

        b.Property(m => m.Role)
            .HasConversion<string>()
            .HasMaxLength(20);

        b.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One organization per account for now (TBD). The code checks it too, but only this index holds
        // when someone accepts two invitations at the same moment. Also the "which organization" lookup.
        b.HasIndex(m => m.UserId).IsUnique();
    }
}
