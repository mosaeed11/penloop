using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScansWorkersAndFindings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "findings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Fingerprint = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    TestId = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Asset = table.Column<string>(type: "varchar(253)", unicode: false, maxLength: 253, nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Parameter = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    FirstSeenScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastSeenScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FirstSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsFalsePositive = table.Column<bool>(type: "bit", nullable: false),
                    FalsePositiveReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FalsePositiveMarkedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FalsePositiveMarkedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_findings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_findings_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_findings_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_findings_users_FalsePositiveMarkedBy",
                        column: x => x.FalsePositiveMarkedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "methodology_versions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Changelog = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_methodology_versions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_methodology_versions_users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "workers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ApiKeyHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    ApiKeyPrefix = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastHeartbeatAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Load = table.Column<int>(type: "int", nullable: true),
                    CpuPercent = table.Column<double>(type: "float", nullable: true),
                    MemoryMb = table.Column<int>(type: "int", nullable: true),
                    Version = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CurrentScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisabledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_workers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "methodology_tests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OwaspMapping = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Conditions = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    EvidenceRequirements = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AdvancedOnly = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_methodology_tests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_methodology_tests_methodology_versions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "methodology_versions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MethodologyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Profile = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Trigger = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QueuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastProgressAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsBaseline = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Summary_Critical = table.Column<int>(type: "int", nullable: false),
                    Summary_Fixed = table.Column<int>(type: "int", nullable: false),
                    Summary_High = table.Column<int>(type: "int", nullable: false),
                    Summary_Info = table.Column<int>(type: "int", nullable: false),
                    Summary_Low = table.Column<int>(type: "int", nullable: false),
                    Summary_Medium = table.Column<int>(type: "int", nullable: false),
                    Summary_New = table.Column<int>(type: "int", nullable: false),
                    Summary_Regression = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_scans_authorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalTable: "authorizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scans_methodology_versions_MethodologyVersionId",
                        column: x => x.MethodologyVersionId,
                        principalTable: "methodology_versions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scans_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scans_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_scans_users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scans_workers_WorkerId",
                        column: x => x.WorkerId,
                        principalTable: "workers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "worker_commands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_worker_commands", x => x.Id);
                    table.ForeignKey(
                        name: "FK_worker_commands_users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_worker_commands_workers_WorkerId",
                        column: x => x.WorkerId,
                        principalTable: "workers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scan_findings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FindingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Severity = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    Impact = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    Remediation = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    HttpMethod = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    EvidenceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AddedByExpertId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DetectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ValidationStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ValidationNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ValidatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValidatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scan_findings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_scan_findings_findings_FindingId",
                        column: x => x.FindingId,
                        principalTable: "findings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scan_findings_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scan_findings_scans_ScanId",
                        column: x => x.ScanId,
                        principalTable: "scans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_scan_findings_users_AddedByExpertId",
                        column: x => x.AddedByExpertId,
                        principalTable: "users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_scan_findings_users_ValidatedBy",
                        column: x => x.ValidatedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_findings_FalsePositiveMarkedBy",
                table: "findings",
                column: "FalsePositiveMarkedBy");

            migrationBuilder.CreateIndex(
                name: "IX_findings_OrgId",
                table: "findings",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_findings_ProjectId_Fingerprint",
                table: "findings",
                columns: new[] { "ProjectId", "Fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_methodology_tests_VersionId_TestId",
                table: "methodology_tests",
                columns: new[] { "VersionId", "TestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_methodology_versions_CreatedBy",
                table: "methodology_versions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_methodology_versions_Version",
                table: "methodology_versions",
                column: "Version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_scan_findings_AddedByExpertId",
                table: "scan_findings",
                column: "AddedByExpertId");

            migrationBuilder.CreateIndex(
                name: "IX_scan_findings_FindingId_DetectedAt",
                table: "scan_findings",
                columns: new[] { "FindingId", "DetectedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_scan_findings_OrgId",
                table: "scan_findings",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_scan_findings_ScanId_FindingId",
                table: "scan_findings",
                columns: new[] { "ScanId", "FindingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_scan_findings_ValidatedBy",
                table: "scan_findings",
                column: "ValidatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_scans_AuthorizationId",
                table: "scans",
                column: "AuthorizationId");

            migrationBuilder.CreateIndex(
                name: "IX_scans_MethodologyVersionId",
                table: "scans",
                column: "MethodologyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_scans_OrgId_QueuedAt",
                table: "scans",
                columns: new[] { "OrgId", "QueuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_scans_ProjectId_QueuedAt",
                table: "scans",
                columns: new[] { "ProjectId", "QueuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_scans_RequestedBy",
                table: "scans",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_scans_Status_QueuedAt",
                table: "scans",
                columns: new[] { "Status", "QueuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_scans_WorkerId",
                table: "scans",
                column: "WorkerId");

            migrationBuilder.CreateIndex(
                name: "UX_scans_one_active_per_project",
                table: "scans",
                column: "ProjectId",
                unique: true,
                filter: "[Status] IN ('Queued', 'Running', 'Cancelling')");

            migrationBuilder.CreateIndex(
                name: "IX_worker_commands_RequestedBy",
                table: "worker_commands",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_worker_commands_WorkerId_Status",
                table: "worker_commands",
                columns: new[] { "WorkerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_workers_ApiKeyHash",
                table: "workers",
                column: "ApiKeyHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_workers_Name",
                table: "workers",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "methodology_tests");

            migrationBuilder.DropTable(
                name: "scan_findings");

            migrationBuilder.DropTable(
                name: "worker_commands");

            migrationBuilder.DropTable(
                name: "findings");

            migrationBuilder.DropTable(
                name: "scans");

            migrationBuilder.DropTable(
                name: "methodology_versions");

            migrationBuilder.DropTable(
                name: "workers");
        }
    }
}
