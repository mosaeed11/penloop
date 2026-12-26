using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenAfterReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                table: "scans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Written as guarded SQL: an early draft of this change was applied to the test database only,
            // and those two columns may already be there. Nothing is dropped to get around it.
            migrationBuilder.Sql("""
                IF COL_LENGTH('scan_findings', 'NotRetested') IS NULL
                    ALTER TABLE [scan_findings] ADD [NotRetested] bit NOT NULL CONSTRAINT [DF_scan_findings_NotRetested] DEFAULT CAST(0 AS bit);
                """);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "expert_requests",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.Sql("""
                IF COL_LENGTH('domains', 'RowVersion') IS NULL
                    ALTER TABLE [domains] ADD [RowVersion] rowversion NULL;
                """);

            // Every scan that already started was claimed at least once.
            migrationBuilder.Sql("UPDATE [scans] SET [Attempts] = 1 WHERE [StartedAt] IS NOT NULL;");

            // Parallel signing could leave more than one authorization in force. The newest one stays;
            // the older ones are revoked as replaced (never deleted: they are part of the audit trail).
            migrationBuilder.Sql("""
                UPDATE a
                SET [RevokedAt] = SYSDATETIMEOFFSET(), [RevokedReason] = 'ReplacedByNewAuthorization'
                FROM [authorizations] AS a
                WHERE a.[RevokedAt] IS NULL
                  AND EXISTS (
                      SELECT 1 FROM [authorizations] AS b
                      WHERE b.[ProjectId] = a.[ProjectId] AND b.[RevokedAt] IS NULL
                        AND (b.[AcceptedAt] > a.[AcceptedAt] OR (b.[AcceptedAt] = a.[AcceptedAt] AND b.[Id] > a.[Id])));
                """);

            migrationBuilder.CreateIndex(
                name: "UX_authorizations_one_active_per_project",
                table: "authorizations",
                column: "ProjectId",
                unique: true,
                filter: "[RevokedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_authorizations_one_active_per_project",
                table: "authorizations");

            migrationBuilder.DropColumn(
                name: "Attempts",
                table: "scans");

            migrationBuilder.DropColumn(
                name: "NotRetested",
                table: "scan_findings");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "expert_requests");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "domains");
        }
    }
}
