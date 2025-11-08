using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.API.Migrations
{
    /// <inheritdoc />
    public partial class RestorePatternFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "SchedulePatterns",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<decimal>(
                name: "HourlyRate",
                table: "SchedulePatterns",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "SchedulePatterns",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceType",
                table: "SchedulePatterns",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "SchedulePatterns",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_SchedulePatterns_StartDate_EndDate",
                table: "SchedulePatterns",
                columns: new[] { "StartDate", "EndDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SchedulePattern_ValidPeriod",
                table: "SchedulePatterns",
                sql: "[StartDate] <= [EndDate]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SchedulePatterns_StartDate_EndDate",
                table: "SchedulePatterns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SchedulePattern_ValidPeriod",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "HourlyRate",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "ServiceType",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "SchedulePatterns");
        }
    }
}
