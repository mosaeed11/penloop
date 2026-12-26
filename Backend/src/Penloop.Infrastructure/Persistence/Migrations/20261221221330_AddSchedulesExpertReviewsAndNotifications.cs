using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSchedulesExpertReviewsAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_reports_ScanId_Kind_ExpertRequestId",
                table: "reports");

            migrationBuilder.CreateTable(
                name: "expert_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    RequestedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedExpertId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinalSummary = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    FinalReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssessmentPackageJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expert_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_expert_requests_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_expert_requests_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_expert_requests_reports_FinalReportId",
                        column: x => x.FinalReportId,
                        principalTable: "reports",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_expert_requests_scans_ScanId",
                        column: x => x.ScanId,
                        principalTable: "scans",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_expert_requests_users_AssignedExpertId",
                        column: x => x.AssignedExpertId,
                        principalTable: "users",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_expert_requests_users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_notifications_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "schedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NextRunAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastRunAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastRunOutcome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    LastRunMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastScanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_schedules_organizations_OrgId",
                        column: x => x.OrgId,
                        principalTable: "organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_schedules_projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_schedules_scans_LastScanId",
                        column: x => x.LastScanId,
                        principalTable: "scans",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_schedules_users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "expert_request_messages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderRole = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expert_request_messages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_expert_request_messages_expert_requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "expert_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_expert_request_messages_users_SenderId",
                        column: x => x.SenderId,
                        principalTable: "users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_reports_ScanId_Kind_ExpertRequestId",
                table: "reports",
                columns: new[] { "ScanId", "Kind", "ExpertRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_expert_request_messages_RequestId_CreatedAt",
                table: "expert_request_messages",
                columns: new[] { "RequestId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_expert_request_messages_SenderId",
                table: "expert_request_messages",
                column: "SenderId");

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_AssignedExpertId_Status",
                table: "expert_requests",
                columns: new[] { "AssignedExpertId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_FinalReportId",
                table: "expert_requests",
                column: "FinalReportId");

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_OrgId",
                table: "expert_requests",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_ProjectId",
                table: "expert_requests",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_RequestedBy",
                table: "expert_requests",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_expert_requests_Status_CreatedAt",
                table: "expert_requests",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_expert_requests_one_open_per_scan",
                table: "expert_requests",
                column: "ScanId",
                unique: true,
                filter: "[Status] IN ('Open', 'Assigned', 'InReview')");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_UserId_ReadAt_CreatedAt",
                table: "notifications",
                columns: new[] { "UserId", "ReadAt", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_schedules_CreatedBy",
                table: "schedules",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_schedules_IsActive_NextRunAt",
                table: "schedules",
                columns: new[] { "IsActive", "NextRunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_schedules_LastScanId",
                table: "schedules",
                column: "LastScanId");

            migrationBuilder.CreateIndex(
                name: "IX_schedules_OrgId",
                table: "schedules",
                column: "OrgId");

            migrationBuilder.CreateIndex(
                name: "IX_schedules_ProjectId",
                table: "schedules",
                column: "ProjectId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "expert_request_messages");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "schedules");

            migrationBuilder.DropTable(
                name: "expert_requests");

            migrationBuilder.DropIndex(
                name: "IX_reports_ScanId_Kind_ExpertRequestId",
                table: "reports");

            migrationBuilder.CreateIndex(
                name: "IX_reports_ScanId_Kind_ExpertRequestId",
                table: "reports",
                columns: new[] { "ScanId", "Kind", "ExpertRequestId" },
                unique: true,
                filter: "[ExpertRequestId] IS NOT NULL");
        }
    }
}
