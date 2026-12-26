using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Penloop.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleAnchorDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AnchorDay",
                table: "schedules",
                type: "int",
                nullable: false,
                defaultValue: 0);
            migrationBuilder.Sql("UPDATE [schedules] SET [AnchorDay] = DAY([NextRunAt]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnchorDay",
                table: "schedules");
        }
    }
}
