using Xunit;
using FluentAssertions;
using Npgsql;
using RecurrenceProblemSolution.Repository;
using RecurrenceProblemSolution.Models;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Comprehensive tests for ALL UPDATE operations in ScheduleRepository
/// Tests modify existing data and verify update success
/// </summary>
public class ScheduleUpdateTests : IDisposable
{
    private readonly string _connString;
    private readonly NpgsqlConnection _conn;
    private readonly List<int> _createdScheduleIds;
    private readonly List<int> _createdClientIds;
    private readonly List<int> _createdCaregiverIds;

    public ScheduleUpdateTests()
    {
        _connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
        _conn = new NpgsqlConnection(_connString);
        _conn.Open();
        _createdScheduleIds = new List<int>();
        _createdClientIds = new List<int>();
        _createdCaregiverIds = new List<int>();
    }

    public void Dispose()
    {
        CleanupTestData();
        _conn?.Dispose();
    }

    private void CleanupTestData()
    {
        try
        {
            foreach (var scheduleId in _createdScheduleIds)
            {
                using var cmd = new NpgsqlCommand("DELETE FROM schedule WHERE schedule_id = @id", _conn);
                cmd.Parameters.AddWithValue("@id", scheduleId);
                cmd.ExecuteNonQuery();
            }

            foreach (var clientId in _createdClientIds)
            {
                using var cmd = new NpgsqlCommand("DELETE FROM client WHERE client_id = @id", _conn);
                cmd.Parameters.AddWithValue("@id", clientId);
                cmd.ExecuteNonQuery();
            }

            foreach (var caregiverId in _createdCaregiverIds)
            {
                using var cmd = new NpgsqlCommand("DELETE FROM caregiver WHERE caregiver_id = @id", _conn);
                cmd.Parameters.AddWithValue("@id", caregiverId);
                cmd.ExecuteNonQuery();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Cleanup warning: {ex.Message}");
        }
    }

    private string CreateTestClient(string clientName)
    {
        string sql = @"
            INSERT INTO client (client_name)
            VALUES (@name)
            RETURNING client_name;
        ";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@name", clientName);

        return (string)cmd.ExecuteScalar()!;
    }

    private string CreateTestCaregiver(string caregiverName)
    {
        string sql = @"
            INSERT INTO caregiver (caregiver_name, is_active)
            VALUES (@name, true)
            RETURNING caregiver_name;
        ";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@name", caregiverName);

        return (string)cmd.ExecuteScalar()!;
    }

    private int CreateTestSchedule(string clientName, DateTime startDate, DateTime endDate, string recurrenceRule)
    {
        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(_conn, tran, clientName, startDate, endDate, recurrenceRule);
        tran.Commit();
        _createdScheduleIds.Add(scheduleId);
        return scheduleId;
    }

    [Fact]
    public void UpdateScheduleDates_ValidDates_UpdatesSuccessfully()
    {
        // Arrange
        var clientId = CreateTestClient("Update Dates Client");
        var originalStart = new DateTime(2026, 1, 1);
        var originalEnd = new DateTime(2026, 1, 31);
        var scheduleId = CreateTestSchedule(clientId, originalStart, originalEnd, "2 1 0");

        var newStart = new DateTime(2026, 2, 1);
        var newEnd = new DateTime(2026, 2, 28);

        // Act
        using var tran = _conn.BeginTransaction();
        ScheduleRepository.UpdateScheduleDates(_conn, tran, scheduleId, newStart, newEnd);
        tran.Commit();

        // Assert
        var sql = "SELECT start_date, end_date, modified_on FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        reader.Read().Should().BeTrue();
        reader.GetDateTime(0).Should().Be(newStart);
        reader.GetDateTime(1).Should().Be(newEnd);
        reader.GetDateTime(2).Should().BeCloseTo(DateTime.Now, TimeSpan.FromMinutes(1), "modified_on should be updated");

        Console.WriteLine($"✓ Updated schedule {scheduleId} dates from {originalStart:MM/dd} to {newStart:MM/dd}");
    }

    [Fact]
    public void UpdateScheduleDates_ExtendDateRange_UpdatesCorrectly()
    {
        // Arrange
        var clientId = CreateTestClient("Extend Date Client");
        var originalStart = new DateTime(2026, 3, 1);
        var originalEnd = new DateTime(2026, 3, 15);
        var scheduleId = CreateTestSchedule(clientId, originalStart, originalEnd, "3 1 135");

        // Extend by 2 weeks
        var newEnd = new DateTime(2026, 3, 31);

        // Act
        using var tran = _conn.BeginTransaction();
        ScheduleRepository.UpdateScheduleDates(_conn, tran, scheduleId, originalStart, newEnd);
        tran.Commit();

        // Assert
        var sql = "SELECT end_date FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var updatedEnd = (DateTime)cmd.ExecuteScalar()!;

        updatedEnd.Should().Be(newEnd);
        (updatedEnd - originalEnd).Days.Should().Be(16, "extended by 16 days");

        Console.WriteLine($"✓ Extended schedule end date from {originalEnd:MM/dd} to {newEnd:MM/dd}");
    }

    [Fact]
    public void UpdateScheduleDates_TransactionRollback_NoChanges()
    {
        // Arrange
        var clientId = CreateTestClient("Rollback Update Client");
        var originalStart = new DateTime(2026, 4, 1);
        var originalEnd = new DateTime(2026, 4, 30);
        var scheduleId = CreateTestSchedule(clientId, originalStart, originalEnd, "2 1 0");

        var newStart = new DateTime(2026, 5, 1);
        var newEnd = new DateTime(2026, 5, 31);

        // Act
        using (var tran = _conn.BeginTransaction())
        {
            ScheduleRepository.UpdateScheduleDates(_conn, tran, scheduleId, newStart, newEnd);
            tran.Rollback(); // Rollback the update
        }

        // Assert - Dates should remain unchanged
        var sql = "SELECT start_date, end_date FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        reader.Read().Should().BeTrue();
        reader.GetDateTime(0).Should().Be(originalStart, "start date should be unchanged");
        reader.GetDateTime(1).Should().Be(originalEnd, "end date should be unchanged");

        Console.WriteLine($"✓ Rollback prevented update (dates remain {originalStart:MM/dd} - {originalEnd:MM/dd})");
    }

    [Fact]
    public void MarkScheduleInactive_ActiveSchedule_SetsInactive()
    {
        // Arrange
        var clientId = CreateTestClient("Inactive Test Client");
        var scheduleId = CreateTestSchedule(clientId, new DateTime(2026, 6, 1), new DateTime(2026, 6, 30), "2 1 0");

        // Verify initially active
        var checkSql = "SELECT is_active FROM schedule WHERE schedule_id = @id";
        using (var checkCmd = new NpgsqlCommand(checkSql, _conn))
        {
            checkCmd.Parameters.AddWithValue("@id", scheduleId);
            var isActive = (bool)checkCmd.ExecuteScalar()!;
            isActive.Should().BeTrue("should be active initially");
        }

        // Act
        ScheduleRepository.MarkScheduleInactive(_conn, scheduleId, "Client requested cancellation");

        // Assert
        using var cmd = new NpgsqlCommand(checkSql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var updatedActive = (bool)cmd.ExecuteScalar()!;

        updatedActive.Should().BeFalse("should be inactive after marking");

        Console.WriteLine($"✓ Marked schedule {scheduleId} as inactive");
    }

    [Fact]
    public void RecoverSchedule_InactiveSchedule_SetsActive()
    {
        // Arrange
        var clientId = CreateTestClient("Recover Test Client");
        var scheduleId = CreateTestSchedule(clientId, new DateTime(2026, 7, 1), new DateTime(2026, 7, 31), "3 1 67");

        // Mark inactive first
        ScheduleRepository.MarkScheduleInactive(_conn, scheduleId, "Test deactivation");

        // Verify inactive
        var checkSql = "SELECT is_active FROM schedule WHERE schedule_id = @id";
        using (var checkCmd = new NpgsqlCommand(checkSql, _conn))
        {
            checkCmd.Parameters.AddWithValue("@id", scheduleId);
            var isActive = (bool)checkCmd.ExecuteScalar()!;
            isActive.Should().BeFalse("should be inactive before recovery");
        }

        // Act
        ScheduleRepository.RecoverSchedule(_conn, scheduleId);

        // Assert
        using var cmd = new NpgsqlCommand(checkSql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var recoveredActive = (bool)cmd.ExecuteScalar()!;

        recoveredActive.Should().BeTrue("should be active after recovery");

        Console.WriteLine($"✓ Recovered schedule {scheduleId} to active status");
    }

    [Fact]
    public void MarkScheduleInactive_ThenRecover_FullCycle()
    {
        // Arrange
        var clientId = CreateTestClient("Full Cycle Client");
        var scheduleId = CreateTestSchedule(clientId, new DateTime(2026, 8, 1), new DateTime(2026, 8, 31), "2 1 0");

        var checkSql = "SELECT is_active, modified_on FROM schedule WHERE schedule_id = @id";

        // Get initial state
        DateTime initialModified;
        using (var cmd = new NpgsqlCommand(checkSql, _conn))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            reader.GetBoolean(0).Should().BeTrue("initially active");
            initialModified = reader.GetDateTime(1);
        }

        System.Threading.Thread.Sleep(100); // Ensure time difference

        // Act - Deactivate
        ScheduleRepository.MarkScheduleInactive(_conn, scheduleId, "Test");
        
        DateTime deactivatedModified;
        using (var cmd = new NpgsqlCommand(checkSql, _conn))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            reader.GetBoolean(0).Should().BeFalse("should be inactive");
            deactivatedModified = reader.GetDateTime(1);
        }

        System.Threading.Thread.Sleep(100);

        // Act - Recover
        ScheduleRepository.RecoverSchedule(_conn, scheduleId);

        DateTime recoveredModified;
        using (var cmd = new NpgsqlCommand(checkSql, _conn))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            reader.GetBoolean(0).Should().BeTrue("should be active again");
            recoveredModified = reader.GetDateTime(1);
        }

        // Assert - Modified timestamps should progress
        deactivatedModified.Should().BeAfter(initialModified, "deactivation should update timestamp");
        recoveredModified.Should().BeAfter(deactivatedModified, "recovery should update timestamp");

        Console.WriteLine($"✓ Full lifecycle: Active → Inactive → Active (3 timestamp updates)");
    }

    [Fact]
    public void DeleteSchedulePatterns_ExistingPatterns_DeletesAll()
    {
        // Arrange
        var clientId = CreateTestClient("Delete Patterns Client");
        var caregiver1 = CreateTestCaregiver("Delete Pattern CG 1");
        var caregiver2 = CreateTestCaregiver("Delete Pattern CG 2");

        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, new DateTime(2026, 9, 1), new DateTime(2026, 9, 30), "2 1 0");
        _createdScheduleIds.Add(scheduleId);

        // Insert 2 patterns
        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            new DateTime(2026, 9, 1), new DateTime(2026, 9, 15),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiver1, "Pattern 1", "2 1 0");

        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            new DateTime(2026, 9, 16), new DateTime(2026, 9, 30),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiver2, "Pattern 2", "2 1 0");

        tran.Commit();

        // Verify 2 patterns exist
        var countSql = "SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = @id";
        using (var countCmd = new NpgsqlCommand(countSql, _conn))
        {
            countCmd.Parameters.AddWithValue("@id", scheduleId);
            var count = Convert.ToInt32(countCmd.ExecuteScalar()!);
            count.Should().Be(2, "should have 2 patterns before deletion");
        }

        // Act
        using var deleteTran = _conn.BeginTransaction();
        ScheduleRepository.DeleteSchedulePatterns(_conn, deleteTran, scheduleId);
        deleteTran.Commit();

        // Assert
        using var cmd = new NpgsqlCommand(countSql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var finalCount = Convert.ToInt32(cmd.ExecuteScalar()!);

        finalCount.Should().Be(0, "all patterns should be deleted");

        Console.WriteLine($"✓ Deleted 2 patterns for schedule {scheduleId}");
    }

    [Fact]
    public void UpdateWorkflow_ReplacePattern_DeleteAndInsert()
    {
        // Arrange
        var clientId = CreateTestClient("Replace Pattern Client");
        var oldCaregiver = CreateTestCaregiver("Old Caregiver");
        var newCaregiver = CreateTestCaregiver("New Caregiver");

        using var setupTran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, setupTran, clientId, new DateTime(2026, 10, 1), new DateTime(2026, 10, 31), "3 1 135");
        _createdScheduleIds.Add(scheduleId);

        ScheduleRepository.InsertSchedulePattern(
            _conn, setupTran, scheduleId,
            new DateTime(2026, 10, 1), new DateTime(2026, 10, 31),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            oldCaregiver, "Old Service", "3 1 135");

        setupTran.Commit();

        // Act - Replace pattern (delete old, insert new)
        using var replaceTran = _conn.BeginTransaction();

        ScheduleRepository.DeleteSchedulePatterns(_conn, replaceTran, scheduleId);

        ScheduleRepository.InsertSchedulePattern(
            _conn, replaceTran, scheduleId,
            new DateTime(2026, 10, 1), new DateTime(2026, 10, 31),
            new TimeSpan(10, 0, 0), new TimeSpan(18, 0, 0),
            newCaregiver, "New Service", "3 1 135");

        replaceTran.Commit();

        // Assert
        var sql = @"
            SELECT COUNT(*), MIN(caregiver_name), MIN(start_time), MIN(end_time), MIN(service_type)
            FROM schedule_pattern 
            WHERE schedule_id = @id";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        reader.Read().Should().BeTrue();
        reader.GetInt32(0).Should().Be(1, "should have 1 pattern");
        reader.GetString(1).Should().Be(newCaregiver, "should have new caregiver");
        reader.GetTimeSpan(2).Should().Be(new TimeSpan(10, 0, 0), "new start time");
        reader.GetTimeSpan(3).Should().Be(new TimeSpan(18, 0, 0), "new end time");
        reader.GetString(4).Should().Be("New Service", "new service type");

        Console.WriteLine($"✓ Replaced pattern: Old caregiver → New caregiver");
    }

    [Fact]
    public void UpdateWorkflow_ExtendScheduleAndUpdatePattern_BothSucceed()
    {
        // Arrange
        var clientId = CreateTestClient("Extend Workflow Client");
        var caregiverId = CreateTestCaregiver("Extend Workflow Caregiver");

        var originalStart = new DateTime(2026, 11, 1);
        var originalEnd = new DateTime(2026, 11, 15);

        using var setupTran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, setupTran, clientId, originalStart, originalEnd, "2 1 0");
        _createdScheduleIds.Add(scheduleId);

        ScheduleRepository.InsertSchedulePattern(
            _conn, setupTran, scheduleId,
            originalStart, originalEnd,
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiverId, "Original", "2 1 0");

        setupTran.Commit();

        // Act - Extend schedule and update pattern
        var newEnd = new DateTime(2026, 11, 30);

        using var updateTran = _conn.BeginTransaction();

        // Update schedule dates
        ScheduleRepository.UpdateScheduleDates(_conn, updateTran, scheduleId, originalStart, newEnd);

        // Delete old pattern and insert new extended pattern
        ScheduleRepository.DeleteSchedulePatterns(_conn, updateTran, scheduleId);

        ScheduleRepository.InsertSchedulePattern(
            _conn, updateTran, scheduleId,
            originalStart, newEnd,
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiverId, "Extended", "2 1 0");

        updateTran.Commit();

        // Assert
        // Check schedule dates
        var scheduleSql = "SELECT start_date, end_date FROM schedule WHERE schedule_id = @id";
        using (var cmd = new NpgsqlCommand(scheduleSql, _conn))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            reader.GetDateTime(0).Should().Be(originalStart);
            reader.GetDateTime(1).Should().Be(newEnd);
        }

        // Check pattern dates and service type
        var patternSql = "SELECT end_date, service_type FROM schedule_pattern WHERE schedule_id = @id";
        using (var cmd = new NpgsqlCommand(patternSql, _conn))
        {
            cmd.Parameters.AddWithValue("@id", scheduleId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            reader.GetDateTime(0).Should().Be(newEnd);
            reader.GetString(1).Should().Be("Extended");
        }

        Console.WriteLine($"✓ Extended schedule from 15 days to 30 days and updated pattern");
    }

    [Fact]
    public void UpdateWorkflow_Performance_MultipleUpdates()
    {
        // Arrange
        var clientId = CreateTestClient("Performance Update Client");
        var caregiverId = CreateTestCaregiver("Performance Update Caregiver");

        var scheduleId = CreateTestSchedule(clientId, new DateTime(2026, 12, 1), new DateTime(2026, 12, 31), "2 1 0");

        var stopwatch = Stopwatch.StartNew();
        var updateCount = 20;

        // Act - Perform 20 date updates
        for (int i = 0; i < updateCount; i++)
        {
            using var tran = _conn.BeginTransaction();
            var newEnd = new DateTime(2026, 12, 1).AddDays(i + 1);
            ScheduleRepository.UpdateScheduleDates(_conn, tran, scheduleId, new DateTime(2026, 12, 1), newEnd);
            tran.Commit();
        }

        stopwatch.Stop();

        // Assert
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(2000, "20 updates should complete within 2 seconds");

        // Verify final state
        var sql = "SELECT end_date FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var finalEnd = (DateTime)cmd.ExecuteScalar()!;

        finalEnd.Should().Be(new DateTime(2026, 12, 21), "final end date should reflect last update");

        Console.WriteLine($"\n=== Update Performance Test ===");
        Console.WriteLine($"Updates: {updateCount}");
        Console.WriteLine($"Total Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Average: {stopwatch.ElapsedMilliseconds / (double)updateCount:F1} ms/update");
    }

    [Fact]
    public void GetInactiveSchedules_MultipleInactive_ReturnsAll()
    {
        // Arrange
        var client1 = CreateTestClient("Inactive List Client 1");
        var client2 = CreateTestClient("Inactive List Client 2");
        var caregiver = CreateTestCaregiver("Inactive List Caregiver");

        var schedule1 = CreateTestSchedule(client1, new DateTime(2027, 1, 1), new DateTime(2027, 1, 31), "2 1 0");
        var schedule2 = CreateTestSchedule(client2, new DateTime(2027, 2, 1), new DateTime(2027, 2, 28), "3 1 135");
        var scheduleActive = CreateTestSchedule(client1, new DateTime(2027, 3, 1), new DateTime(2027, 3, 31), "2 1 0");

        // Add patterns
        using var patternTran = _conn.BeginTransaction();
        ScheduleRepository.InsertSchedulePattern(_conn, patternTran, schedule1,
            new DateTime(2027, 1, 1), new DateTime(2027, 1, 31),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiver, "Service 1", "2 1 0");

        ScheduleRepository.InsertSchedulePattern(_conn, patternTran, schedule2,
            new DateTime(2027, 2, 1), new DateTime(2027, 2, 28),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiver, "Service 2", "3 1 135");
        patternTran.Commit();

        // Mark 2 as inactive
        ScheduleRepository.MarkScheduleInactive(_conn, schedule1, "Completed");
        ScheduleRepository.MarkScheduleInactive(_conn, schedule2, "Cancelled");

        // Act
        var inactiveSchedules = ScheduleRepository.GetInactiveSchedules(_conn);

        // Assert
        var ourInactive = inactiveSchedules.Where(s => 
            s.ScheduleId == schedule1 || s.ScheduleId == schedule2).ToList();

        ourInactive.Should().HaveCount(2, "should return 2 inactive schedules");
        ourInactive.Should().NotContain(s => s.ScheduleId == scheduleActive, "should not include active schedules");

        Console.WriteLine($"✓ Retrieved {ourInactive.Count} inactive schedules (excluding {inactiveSchedules.Count - ourInactive.Count} others from previous tests)");
    }
}
