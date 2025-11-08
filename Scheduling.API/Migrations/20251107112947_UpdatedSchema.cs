using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.API.Migrations
{
    /// <inheritdoc />
    public partial class UpdatedSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Schedule_ValidPeriod",
                table: "Schedules");

            migrationBuilder.DropIndex(
                name: "IX_SchedulePatterns_StartDate_EndDate",
                table: "SchedulePatterns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SchedulePattern_ValidPeriod",
                table: "SchedulePatterns");

            migrationBuilder.DropIndex(
                name: "IX_Clients_ClientName",
                table: "Clients");

            migrationBuilder.DropIndex(
                name: "IX_ClientAuthorizations_AuthorizationStart_AuthorizationEnd",
                table: "ClientAuthorizations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Authorization_ValidPeriod",
                table: "ClientAuthorizations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Unavailability_ValidDate",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropIndex(
                name: "IX_Caregivers_CaregiverName",
                table: "Caregivers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Availability_ValidDay",
                table: "CaregiverAvailabilities");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Availability_ValidTime",
                table: "CaregiverAvailabilities");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "RecurrenceRule",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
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

            migrationBuilder.DropColumn(
                name: "ClientName",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "AuthorizationEnd",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "MaxDailyHours",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "MaxWeeklyHours",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "ServiceType",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "TotalAuthorizedHours",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "EndTime",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "IsApproved",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "StartTime",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "CaregiverName",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "HourlyRate",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "CertificationExpiry",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "CertificationType",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "InsuranceExpiry",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "InsuranceNumber",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "LicenseNumber",
                table: "CaregiverConstraints");

            migrationBuilder.DropColumn(
                name: "ComplianceType",
                table: "CaregiverCompliances");

            migrationBuilder.DropColumn(
                name: "CreatedOn",
                table: "CaregiverCompliances");

            migrationBuilder.DropColumn(
                name: "DocumentNumber",
                table: "CaregiverCompliances");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "CaregiverCompliances");

            migrationBuilder.DropColumn(
                name: "EffectiveDate",
                table: "CaregiverAvailabilities");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "Schedules",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "SchedulePatterns",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "Clients",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "ClientAuthorizations",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "AuthorizationStart",
                table: "ClientAuthorizations",
                newName: "StartDate");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "CaregiverUnavailabilities",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "SkillLevel",
                table: "Caregivers",
                newName: "CertificationLevel");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "Caregivers",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "CaregiverConstraints",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "LicenseExpiry",
                table: "CaregiverConstraints",
                newName: "ModifiedAt");

            migrationBuilder.RenameColumn(
                name: "ModifiedOn",
                table: "CaregiverCompliances",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "IssuingAuthority",
                table: "CaregiverCompliances",
                newName: "RequirementType");

            migrationBuilder.RenameColumn(
                name: "IssueDate",
                table: "CaregiverCompliances",
                newName: "ModifiedAt");

            migrationBuilder.RenameColumn(
                name: "ExpiryDate",
                table: "CaregiverCompliances",
                newName: "ExpirationDate");

            migrationBuilder.RenameColumn(
                name: "Reason",
                table: "CaregiverClientPreferences",
                newName: "Notes");

            migrationBuilder.RenameColumn(
                name: "CreatedOn",
                table: "CaregiverClientPreferences",
                newName: "CreatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedOn",
                table: "CaregiverAvailabilities",
                newName: "CreatedAt");

            migrationBuilder.AlterColumn<DateTime>(
                name: "EndDate",
                table: "Schedules",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "Schedules",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RecurrenceRule",
                table: "SchedulePatterns",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "1 1",
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "SchedulePatterns",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "SchedulePatterns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "Clients",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Clients",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "Clients",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "Clients",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AuthorizedHours",
                table: "ClientAuthorizations",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                table: "ClientAuthorizations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "ClientAuthorizations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "ClientAuthorizations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "EndDate",
                table: "CaregiverUnavailabilities",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "CaregiverUnavailabilities",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "CaregiverUnavailabilities",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "Caregivers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "Caregivers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "Caregivers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCompliant",
                table: "CaregiverCompliances",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AlterColumn<string>(
                name: "PreferenceType",
                table: "CaregiverClientPreferences",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Neutral",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.CreateIndex(
                name: "IX_Clients_LastName_FirstName",
                table: "Clients",
                columns: new[] { "LastName", "FirstName" });

            migrationBuilder.CreateIndex(
                name: "IX_ClientAuthorizations_StartDate_EndDate",
                table: "ClientAuthorizations",
                columns: new[] { "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Caregivers_LastName_FirstName",
                table: "Caregivers",
                columns: new[] { "LastName", "FirstName" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clients_LastName_FirstName",
                table: "Clients");

            migrationBuilder.DropIndex(
                name: "IX_ClientAuthorizations_StartDate_EndDate",
                table: "ClientAuthorizations");

            migrationBuilder.DropIndex(
                name: "IX_Caregivers_LastName_FirstName",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "Schedules");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "SchedulePatterns");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "AuthorizedHours",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "ClientAuthorizations");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "CaregiverUnavailabilities");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "Caregivers");

            migrationBuilder.DropColumn(
                name: "IsCompliant",
                table: "CaregiverCompliances");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "Schedules",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "SchedulePatterns",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "Clients",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "StartDate",
                table: "ClientAuthorizations",
                newName: "AuthorizationStart");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "ClientAuthorizations",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "CaregiverUnavailabilities",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "Caregivers",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "CertificationLevel",
                table: "Caregivers",
                newName: "SkillLevel");

            migrationBuilder.RenameColumn(
                name: "ModifiedAt",
                table: "CaregiverConstraints",
                newName: "LicenseExpiry");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "CaregiverConstraints",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "RequirementType",
                table: "CaregiverCompliances",
                newName: "IssuingAuthority");

            migrationBuilder.RenameColumn(
                name: "ModifiedAt",
                table: "CaregiverCompliances",
                newName: "IssueDate");

            migrationBuilder.RenameColumn(
                name: "ExpirationDate",
                table: "CaregiverCompliances",
                newName: "ExpiryDate");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "CaregiverCompliances",
                newName: "ModifiedOn");

            migrationBuilder.RenameColumn(
                name: "Notes",
                table: "CaregiverClientPreferences",
                newName: "Reason");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "CaregiverClientPreferences",
                newName: "CreatedOn");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "CaregiverAvailabilities",
                newName: "CreatedOn");

            migrationBuilder.AlterColumn<DateTime>(
                name: "EndDate",
                table: "Schedules",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "Schedules",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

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
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "RecurrenceRule",
                table: "SchedulePatterns",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldDefaultValue: "1 1");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "SchedulePatterns",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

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

            migrationBuilder.AddColumn<string>(
                name: "ClientName",
                table: "Clients",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "Clients",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<DateTime>(
                name: "AuthorizationEnd",
                table: "ClientAuthorizations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "ClientAuthorizations",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<int>(
                name: "MaxDailyHours",
                table: "ClientAuthorizations",
                type: "int",
                nullable: false,
                defaultValue: 8);

            migrationBuilder.AddColumn<int>(
                name: "MaxWeeklyHours",
                table: "ClientAuthorizations",
                type: "int",
                nullable: false,
                defaultValue: 40);

            migrationBuilder.AddColumn<string>(
                name: "ServiceType",
                table: "ClientAuthorizations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalAuthorizedHours",
                table: "ClientAuthorizations",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "EndDate",
                table: "CaregiverUnavailabilities",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "CaregiverUnavailabilities",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<TimeSpan>(
                name: "EndTime",
                table: "CaregiverUnavailabilities",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsApproved",
                table: "CaregiverUnavailabilities",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "StartTime",
                table: "CaregiverUnavailabilities",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CaregiverName",
                table: "Caregivers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "Caregivers",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<decimal>(
                name: "HourlyRate",
                table: "Caregivers",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CertificationExpiry",
                table: "CaregiverConstraints",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CertificationType",
                table: "CaregiverConstraints",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "CaregiverConstraints",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<DateTime>(
                name: "InsuranceExpiry",
                table: "CaregiverConstraints",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InsuranceNumber",
                table: "CaregiverConstraints",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenseNumber",
                table: "CaregiverConstraints",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ComplianceType",
                table: "CaregiverCompliances",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedOn",
                table: "CaregiverCompliances",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "GETUTCDATE()");

            migrationBuilder.AddColumn<string>(
                name: "DocumentNumber",
                table: "CaregiverCompliances",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "CaregiverCompliances",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "VALID");

            migrationBuilder.AlterColumn<string>(
                name: "PreferenceType",
                table: "CaregiverClientPreferences",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldDefaultValue: "Neutral");

            migrationBuilder.AddColumn<DateTime>(
                name: "EffectiveDate",
                table: "CaregiverAvailabilities",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddCheckConstraint(
                name: "CK_Schedule_ValidPeriod",
                table: "Schedules",
                sql: "[StartDate] <= [EndDate]");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulePatterns_StartDate_EndDate",
                table: "SchedulePatterns",
                columns: new[] { "StartDate", "EndDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SchedulePattern_ValidPeriod",
                table: "SchedulePatterns",
                sql: "[StartDate] <= [EndDate]");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_ClientName",
                table: "Clients",
                column: "ClientName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientAuthorizations_AuthorizationStart_AuthorizationEnd",
                table: "ClientAuthorizations",
                columns: new[] { "AuthorizationStart", "AuthorizationEnd" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Authorization_ValidPeriod",
                table: "ClientAuthorizations",
                sql: "[AuthorizationStart] <= [AuthorizationEnd]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Unavailability_ValidDate",
                table: "CaregiverUnavailabilities",
                sql: "[StartDate] <= [EndDate]");

            migrationBuilder.CreateIndex(
                name: "IX_Caregivers_CaregiverName",
                table: "Caregivers",
                column: "CaregiverName",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Availability_ValidDay",
                table: "CaregiverAvailabilities",
                sql: "[DayOfWeek] >= 0 AND [DayOfWeek] <= 6");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Availability_ValidTime",
                table: "CaregiverAvailabilities",
                sql: "[StartTime] < [EndTime]");
        }
    }
}
