using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scheduling.API.Migrations
{
    /// <inheritdoc />
    public partial class UpdateExistingPatternDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Update existing SchedulePattern records to inherit dates from parent Schedule
            migrationBuilder.Sql(@"
                UPDATE sp 
                SET 
                    sp.StartDate = s.StartDate, 
                    sp.EndDate = ISNULL(s.EndDate, DATEADD(year, 1, s.StartDate))
                FROM SchedulePatterns sp
                INNER JOIN Schedules s ON sp.ScheduleId = s.ScheduleId
                WHERE sp.StartDate = '0001-01-01' OR sp.EndDate = '0001-01-01';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
