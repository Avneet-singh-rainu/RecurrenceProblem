using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.API.Migrations
{
    /// <inheritdoc />
    public partial class Added_MaxDistanceMiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "EndTime",
                table: "CaregiverUnavailabilities",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "StartTime",
                table: "CaregiverUnavailabilities",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<int>(
                name: "MaxDistanceMiles",
                table: "CaregiverConstraints",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "CaregiverClientPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EndTime",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "StartTime",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "MaxDistanceMiles",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "CaregiverClientPreferences");
        }
    }
}
