using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Penloop.Domain.Organizations;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence.Configurations;

internal sealed class OrgInvitationConfiguration : IEntityTypeConfiguration<OrgInvitation>
{
    public void Configure(EntityTypeBuilder<OrgInvitation> b)
    {
        b.ToTable("org_invitations");
        b.HasKey(i => i.Id);
        b.Property(i => i.Id).ValueGeneratedNever();
        b.Property(i => i.Email).HasMaxLength(256).IsRequired();
        b.Property(i => i.Role).HasConversion<string>().HasMaxLength(20);
        b.Property(i => i.TokenHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();

        b.HasIndex(i => i.TokenHash).IsUnique();
        // one open invitation per email per organization; inviting again replaces it
        b.HasIndex(i => new { i.OrgId, i.Email })
            .IsUnique()
            .HasFilter("[AcceptedAt] IS NULL AND [RevokedAt] IS NULL")
            .HasDatabaseName("UX_org_invitations_one_open_per_email");

        b.HasOne<Organization>().WithMany().HasForeignKey(i => i.OrgId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(i => i.InvitedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
