using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Penloop.Domain.Entities;

namespace Penloop.Infrastructure.Persistence;

/// <summary>
/// Maps the entities to the tables of Database/schema.sql. That file owns the tables: there are no EF
/// migrations, so a new column goes there first and then here.
/// </summary>
public class PenloopDbContext(DbContextOptions<PenloopDbContext> options) : DbContext(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<OrganizationInvitation> OrganizationInvitations => Set<OrganizationInvitation>();
    public DbSet<Website> Websites => Set<Website>();
    public DbSet<WebsiteScope> WebsiteScopes => Set<WebsiteScope>();
    public DbSet<SecurityScan> SecurityScans => Set<SecurityScan>();
    public DbSet<Finding> Findings => Set<Finding>();
    public DbSet<ExpertReview> ExpertReviews => Set<ExpertReview>();
    public DbSet<ExpertReviewMessage> ExpertReviewMessages => Set<ExpertReviewMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcConverter>().HaveColumnType("datetime");
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasOne(u => u.Organization).WithMany().HasForeignKey(u => u.OrganizationId);
        model.Entity<UserSession>().HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId);
        model.Entity<OrganizationInvitation>().HasOne(i => i.Organization).WithMany().HasForeignKey(i => i.OrganizationId);
        model.Entity<Website>().HasOne(w => w.Organization).WithMany().HasForeignKey(w => w.OrganizationId);

        model.Entity<WebsiteScope>(b =>
        {
            b.HasOne(s => s.Website).WithOne(w => w.Scope).HasForeignKey<WebsiteScope>(s => s.WebsiteId);
            b.Ignore(s => s.Included);
            b.Ignore(s => s.Excluded);
        });

        model.Entity<SecurityScan>().HasOne(s => s.Website).WithMany(w => w.Scans).HasForeignKey(s => s.WebsiteId);

        model.Entity<Finding>(b =>
        {
            b.HasOne(f => f.Scan).WithMany(s => s.Findings).HasForeignKey(f => f.ScanId);
            b.HasOne(f => f.Website).WithMany().HasForeignKey(f => f.WebsiteId);
            b.Ignore(f => f.IsOpen);
            b.Ignore(f => f.Key);
        });

        model.Entity<ExpertReview>(b =>
        {
            b.HasOne(r => r.Scan).WithMany().HasForeignKey(r => r.ScanId);
            b.HasOne(r => r.RequestedByUser).WithMany().HasForeignKey(r => r.RequestedBy).OnDelete(DeleteBehavior.SetNull);
            b.HasOne(r => r.AssignedToUser).WithMany().HasForeignKey(r => r.AssignedTo).OnDelete(DeleteBehavior.SetNull);
            b.HasMany(r => r.Messages).WithOne().HasForeignKey(m => m.ReviewId);
        });
        model.Entity<ExpertReviewMessage>(b =>
        {
            b.Property(m => m.CreatedAt).HasColumnType("datetime(6)"); // two messages in one second keep their order
            b.HasOne(m => m.Author).WithMany().HasForeignKey(m => m.AuthorId).OnDelete(DeleteBehavior.SetNull);
        });

        // snake_case tables and columns, and enums stored as the snake_case values of the MySQL ENUMs
        foreach (var entity in model.Model.GetEntityTypes())
        {
            entity.SetTableName(Snake(entity.GetTableName()!));
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(Snake(property.Name));
                if (property.ClrType.IsEnum)
                {
                    property.SetValueConverter((ValueConverter)Activator.CreateInstance(
                        typeof(SnakeCaseEnumConverter<>).MakeGenericType(property.ClrType))!);
                    property.SetMaxLength(30);
                }
            }
        }
    }

    internal static string Snake(string name) => JsonNamingPolicy.SnakeCaseLower.ConvertName(name);

    private sealed class SnakeCaseEnumConverter<T>() : ValueConverter<T, string>(
        value => Snake(value.ToString()),
        text => Enum.Parse<T>(text.Replace("_", ""), true))
        where T : struct, Enum;

    /// <summary>MySQL DATETIME has no time zone. Everything is saved in UTC and read back marked as UTC.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
