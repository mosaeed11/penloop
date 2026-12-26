using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDomainVerificationAndAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "authorizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Hostname = table.Column<string>(type: "varchar(253)", unicode: false, maxLength: 253, nullable: false),
                    InScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OutOfScopeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Profile = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RulesOfEngagement = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    PolicyVersion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AcceptedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AcceptedFromIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedReason = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_authorizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_authorizations_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_authorizations_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_authorizations_users_AcceptedBy",
                        column: x => x.AcceptedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_AcceptedBy",
                table: "authorizations",
                column: "AcceptedBy");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_OrgId",
                table: "authorizations",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_authorizations_ProjectId_RevokedAt_ExpiresAt",
                table: "authorizations",
                columns: new[] { "ProjectId", "RevokedAt", "ExpiresAt" });

            // audit_logs is an append-only ledger table (SQL Server 2022). The engine itself refuses
            // UPDATE and DELETE on it, and keeps a hash chain that can prove no row was changed.
            // EF can't create ledger tables, so this part is written by hand; the entity is mapped
            // with ExcludeFromMigrations() and the columns below must match AuditLogConfiguration.
            migrationBuilder.Sql("""
                CREATE TABLE [audit_logs] (
                    [Id]           uniqueidentifier   NOT NULL,
                    [OccurredAt]   datetimeoffset     NOT NULL,
                    [ActorType]    nvarchar(20)       NOT NULL,
                    [ActorId]      uniqueidentifier   NULL,
                    [OrgId]        uniqueidentifier   NULL,
                    [Action]       varchar(100)       NOT NULL,
                    [TargetType]   varchar(50)        NOT NULL,
                    [TargetId]     uniqueidentifier   NULL,
                    [MetadataJson] nvarchar(max)      NULL,
                    [IpAddress]    varchar(45)        NULL,
                    CONSTRAINT [PK_audit_logs] PRIMARY KEY NONCLUSTERED ([Id])
                )
                WITH (LEDGER = ON (APPEND_ONLY = ON));
                """);
            // the admin audit page filters by organization, action and target, newest first
            migrationBuilder.Sql("CREATE CLUSTERED INDEX [IX_audit_logs_OccurredAt] ON [audit_logs] ([OccurredAt]);");
            migrationBuilder.Sql("CREATE INDEX [IX_audit_logs_OrgId_OccurredAt] ON [audit_logs] ([OrgId], [OccurredAt]);");
            migrationBuilder.Sql("CREATE INDEX [IX_audit_logs_Action_OccurredAt] ON [audit_logs] ([Action], [OccurredAt]);");
            migrationBuilder.Sql("CREATE INDEX [IX_audit_logs_TargetId] ON [audit_logs] ([TargetId]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // A dropped ledger table is kept by SQL Server under a new name, as the ledger requires.
            migrationBuilder.Sql("DROP TABLE [audit_logs];");

            migrationBuilder.DropTable(
                name: "authorizations");
        }
    }
}
