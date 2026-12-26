using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OneOrganizationPerAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_org_members_UserId",
                table: "org_members");

            migrationBuilder.CreateIndex(
                name: "IX_org_members_UserId",
                table: "org_members",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_org_members_UserId",
                table: "org_members");

            migrationBuilder.CreateIndex(
                name: "IX_org_members_UserId",
                table: "org_members",
                column: "UserId");
        }
    }
}
