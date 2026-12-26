using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Accounts;
using Penloop.Domain.Audit;
using Penloop.Domain.Authorizations;
using Penloop.Domain.Common;
using Penloop.Domain.Findings;
using Penloop.Domain.Methodology;
using Penloop.Domain.Organizations;
using Penloop.Domain.Projects;
using Penloop.Domain.Scans;
using Penloop.Domain.Workers;
using Penloop.Infrastructure.Common;
using Penloop.Infrastructure.Identity;

namespace Penloop.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, TenantContext? tenant = null)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IDataProtectionKeyContext
{
    // Read by the tenant filter each time a query runs (EF turns it into a SQL parameter).
    // Null outside a client request, which makes the filter match nothing.
    private Guid? CurrentOrgId => tenant?.OrgId;

    // Keys that sign reset links and MFA tickets. Kept in the database so they survive
    // a container restart and are shared if the API runs on more than one instance.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrgMember> OrgMembers => Set<OrgMember>();
    public DbSet<OrgInvitation> OrgInvitations => Set<OrgInvitation>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<UsedRefreshToken> UsedRefreshTokens => Set<UsedRefreshToken>();
    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    public DbSet<LegalVersion> LegalVersions => Set<LegalVersion>();
    public DbSet<UserLegalAcceptance> UserLegalAcceptances => Set<UserLegalAcceptance>();

    // Phase 2
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectDomain> Domains => Set<ProjectDomain>();

    // Phase 3
    public DbSet<ScanAuthorization> ScanAuthorizations => Set<ScanAuthorization>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Phases 4–6
    public DbSet<MethodologyVersion> MethodologyVersions => Set<MethodologyVersion>();
    public DbSet<MethodologyTest> MethodologyTests => Set<MethodologyTest>();
    public DbSet<Worker> Workers => Set<Worker>();
    public DbSet<WorkerCommand> WorkerCommands => Set<WorkerCommand>();
    public DbSet<Scan> Scans => Set<Scan>();
    public DbSet<Finding> Findings => Set<Finding>();
    public DbSet<ScanFinding> ScanFindings => Set<ScanFinding>();

    // Phase 7
    public DbSet<Penloop.Domain.Reports.Report> Reports => Set<Penloop.Domain.Reports.Report>();

    // Phase 8
    public DbSet<Penloop.Domain.Schedules.Schedule> Schedules => Set<Penloop.Domain.Schedules.Schedule>();
    public DbSet<Penloop.Domain.ExpertReviews.ExpertRequest> ExpertRequests => Set<Penloop.Domain.ExpertReviews.ExpertRequest>();
    public DbSet<Penloop.Domain.ExpertReviews.ExpertRequestMessage> ExpertRequestMessages => Set<Penloop.Domain.ExpertReviews.ExpertRequestMessage>();
    public DbSet<Penloop.Domain.Notifications.Notification> Notifications => Set<Penloop.Domain.Notifications.Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Same table names the team uses in the spec, instead of AspNetUsers etc.
        builder.Entity<ApplicationUser>().ToTable("users");
        builder.Entity<ApplicationRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
        builder.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Every organization-owned table only shows the current organization's rows.
        // Code that really needs all organizations (admin pages, workers, background jobs)
        // has to say so with IgnoreQueryFilters(), which makes it easy to find in a review.
        foreach (var entity in builder.Model.GetEntityTypes().Where(e => typeof(IOrgOwned).IsAssignableFrom(e.ClrType)))
        {
            var row = Expression.Parameter(entity.ClrType, "row");
            var orgId = Expression.Convert(Expression.Property(row, nameof(IOrgOwned.OrgId)), typeof(Guid?));
            var current = Expression.Property(Expression.Constant(this), nameof(CurrentOrgId));
            entity.SetQueryFilter(Expression.Lambda(Expression.Equal(orgId, current), row));
        }
    }
}
