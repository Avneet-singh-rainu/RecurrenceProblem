using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.API.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurrenceRuleAndIsActiveToSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Schedules",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "RecurrenceRule",
                table: "Schedules",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "1 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Schedule_ValidPeriod",
                table: "Schedules",
                sql: "[StartDate] <= ISNULL([EndDate], '9999-12-31')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Schedule_ValidPeriod",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "RecurrenceRule",
                table: "Schedules");
        }
    }
}
