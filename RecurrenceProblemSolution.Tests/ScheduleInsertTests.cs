using Xunit;
using FluentAssertions;
using Npgsql;
using RecurrenceProblemSolution.Repository;
using RecurrenceProblemSolution.Models;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Tests;

/// <summary>
/// Comprehensive tests for ALL INSERT operations in ScheduleRepository
/// Tests create real data in database and verify insertion success
/// </summary>
public class ScheduleInsertTests : IDisposable
{
    private readonly string _connString;
    private readonly NpgsqlConnection _conn;
    private readonly List<int> _createdScheduleIds;
    private readonly List<int> _createdClientIds;
    private readonly List<int> _createdCaregiverIds;

    public ScheduleInsertTests()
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
        // Cleanup test data
        CleanupTestData();
        _conn?.Dispose();
    }

    private void CleanupTestData()
    {
        try
        {
            // Delete in reverse order due to foreign key constraints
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

    private int CreateTestClient(string clientName)
    {
        string sql = @"
            INSERT INTO client (client_name)
            VALUES (@name)
            RETURNING client_id;
        ";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@name", clientName);

        return Convert.ToInt32(cmd.ExecuteScalar()!);
    }

    private int CreateTestCaregiver(string caregiverName)
    {
        string sql = @"
            INSERT INTO caregiver (caregiver_name, is_active)
            VALUES (@name, true)
            RETURNING caregiver_id;
        ";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@name", caregiverName);

        return Convert.ToInt32(cmd.ExecuteScalar()!);
    }

    [Fact]
    public void InsertSchedule_ValidData_ReturnsScheduleId()
    {
        // Arrange
        var clientId = CreateTestClient("Insert Test Client 1");
        var startDate = new DateTime(2026, 1, 1);
        var endDate = new DateTime(2026, 12, 31);
        var recurrenceRule = "2 1 0"; // Daily

        // Act
        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, startDate, endDate, recurrenceRule);
        tran.Commit();

        // Assert
        scheduleId.Should().BeGreaterThan(0, "should return valid schedule ID");
        _createdScheduleIds.Add(scheduleId);

        // Verify in database
        var sql = "SELECT client_name, start_date, end_date, recurrence_rule FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        reader.Read().Should().BeTrue("schedule should exist");
        reader.GetString(0).Should().Be(clientId);
        reader.GetDateTime(1).Should().Be(startDate);
        reader.GetDateTime(2).Should().Be(endDate);
        reader.GetString(3).Should().Be(recurrenceRule);

        Console.WriteLine($"✓ Inserted schedule {scheduleId} for client {clientId}");
    }

    [Fact]
    public void InsertSchedule_WithTransaction_CommitsSuccessfully()
    {
        // Arrange
        var clientId = CreateTestClient("Transaction Test Client");
        var startDate = new DateTime(2026, 2, 1);
        var endDate = new DateTime(2026, 2, 28);
        var recurrenceRule = "3 1 135"; // Mon/Wed/Fri

        // Act
        int scheduleId;
        using (var tran = _conn.BeginTransaction())
        {
            scheduleId = ScheduleRepository.InsertSchedule(
                _conn, tran, clientId, startDate, endDate, recurrenceRule);
            tran.Commit();
        }

        // Assert
        _createdScheduleIds.Add(scheduleId);
        
        // Verify data persisted after transaction commit
        var sql = "SELECT COUNT(*) FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var count = Convert.ToInt32(cmd.ExecuteScalar()!);

        count.Should().Be(1, "schedule should persist after commit");

        Console.WriteLine($"✓ Transaction committed successfully for schedule {scheduleId}");
    }

    [Fact]
    public void InsertSchedule_TransactionRollback_DataNotPersisted()
    {
        // Arrange
        var clientId = CreateTestClient("Rollback Test Client");
        var startDate = new DateTime(2026, 3, 1);
        var endDate = new DateTime(2026, 3, 31);
        var recurrenceRule = "2 1 0";

        // Act
        int scheduleId;
        using (var tran = _conn.BeginTransaction())
        {
            scheduleId = ScheduleRepository.InsertSchedule(
                _conn, tran, clientId, startDate, endDate, recurrenceRule);
            tran.Rollback(); // Rollback instead of commit
        }

        // Assert
        // Verify data was NOT persisted
        var sql = "SELECT COUNT(*) FROM schedule WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var count = Convert.ToInt32(cmd.ExecuteScalar()!);

        count.Should().Be(0, "schedule should not exist after rollback");

        Console.WriteLine($"✓ Transaction rollback worked correctly (schedule {scheduleId} not saved)");
    }

    [Fact]
    public void InsertSchedulePattern_ValidData_InsertsSuccessfully()
    {
        // Arrange
        var clientId = CreateTestClient("Pattern Test Client");
        var caregiverId = CreateTestCaregiver("Pattern Test Caregiver");

        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, new DateTime(2026, 4, 1), new DateTime(2026, 4, 30), "2 1 0");
        _createdScheduleIds.Add(scheduleId);

        var startDate = new DateTime(2026, 4, 1);
        var endDate = new DateTime(2026, 4, 30);
        var startTime = new TimeSpan(9, 0, 0);
        var endTime = new TimeSpan(17, 0, 0);
        var serviceType = "Home Care";
        var recurrenceRule = "2 1 0";

        // Act
        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId, startDate, endDate, startTime, endTime,
            caregiverId, serviceType, recurrenceRule);
        tran.Commit();

        // Assert
        var sql = @"
            SELECT caregiver_name, start_date, end_date, start_time, end_time, service_type, recurrence_rule
            FROM schedule_pattern 
            WHERE schedule_id = @id";

        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        using var reader = cmd.ExecuteReader();

        reader.Read().Should().BeTrue("pattern should exist");
        reader.GetString(0).Should().Be(caregiverId);
        reader.GetDateTime(1).Should().Be(startDate);
        reader.GetDateTime(2).Should().Be(endDate);
        reader.GetTimeSpan(3).Should().Be(startTime);
        reader.GetTimeSpan(4).Should().Be(endTime);
        reader.GetString(5).Should().Be(serviceType);
        reader.GetString(6).Should().Be(recurrenceRule);

        Console.WriteLine($"✓ Inserted pattern for schedule {scheduleId}");
    }

    [Fact]
    public void InsertSchedulePattern_NullServiceType_HandlesCorrectly()
    {
        // Arrange
        var clientId = CreateTestClient("Null Service Type Client");
        var caregiverId = CreateTestCaregiver("Null Service Type Caregiver");

        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, new DateTime(2026, 5, 1), new DateTime(2026, 5, 31), "3 1 67");
        _createdScheduleIds.Add(scheduleId);

        // Act
        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            new DateTime(2026, 5, 1), new DateTime(2026, 5, 31),
            new TimeSpan(8, 0, 0), new TimeSpan(16, 0, 0),
            caregiverId, null, "3 1 67"); // NULL service type
        tran.Commit();

        // Assert
        var sql = "SELECT service_type FROM schedule_pattern WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var serviceType = cmd.ExecuteScalar();

        serviceType.Should().Be(DBNull.Value, "service type should be NULL");

        Console.WriteLine($"✓ NULL service type handled correctly");
    }

    [Fact]
    public void InsertSchedule_MultiplePatterns_AllInsertSuccessfully()
    {
        // Arrange
        var clientId = CreateTestClient("Multi Pattern Client");
        var caregiver1 = CreateTestCaregiver("Multi Pattern Caregiver 1");
        var caregiver2 = CreateTestCaregiver("Multi Pattern Caregiver 2");

        using var tran = _conn.BeginTransaction();
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, new DateTime(2026, 6, 1), new DateTime(2026, 6, 30), "2 1 0");
        _createdScheduleIds.Add(scheduleId);

        // Act - Insert 2 patterns
        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 15),
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiver1, "Morning Shift", "2 1 0");

        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            new DateTime(2026, 6, 16), new DateTime(2026, 6, 30),
            new TimeSpan(17, 0, 0), new TimeSpan(23, 0, 0),
            caregiver2, "Evening Shift", "2 1 0");

        tran.Commit();

        // Assert
        var sql = "SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = @id";
        using var cmd = new NpgsqlCommand(sql, _conn);
        cmd.Parameters.AddWithValue("@id", scheduleId);
        var count = Convert.ToInt32(cmd.ExecuteScalar()!);

        count.Should().Be(2, "should have 2 patterns");

        Console.WriteLine($"✓ Inserted 2 patterns for schedule {scheduleId}");
    }

    [Fact]
    public void InsertSchedule_CompleteWorkflow_CreatesFullSchedule()
    {
        // Arrange
        var clientId = CreateTestClient("Complete Workflow Client");
        var caregiverId = CreateTestCaregiver("Complete Workflow Caregiver");

        var startDate = new DateTime(2026, 7, 1);
        var endDate = new DateTime(2026, 7, 31);
        var recurrenceRule = "3 1 12345"; // Weekdays

        var stopwatch = Stopwatch.StartNew();

        // Act - Complete insert workflow
        using var tran = _conn.BeginTransaction();

        // Step 1: Insert schedule
        var scheduleId = ScheduleRepository.InsertSchedule(
            _conn, tran, clientId, startDate, endDate, recurrenceRule);
        _createdScheduleIds.Add(scheduleId);

        // Step 2: Insert pattern
        ScheduleRepository.InsertSchedulePattern(
            _conn, tran, scheduleId,
            startDate, endDate,
            new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
            caregiverId, "Standard Care", recurrenceRule);

        tran.Commit();
        stopwatch.Stop();

        // Assert
        // Verify schedule
        var scheduleSql = "SELECT COUNT(*) FROM schedule WHERE schedule_id = @id AND is_active = true";
        using var scheduleCmd = new NpgsqlCommand(scheduleSql, _conn);
        scheduleCmd.Parameters.AddWithValue("@id", scheduleId);
        var scheduleCount = Convert.ToInt32(scheduleCmd.ExecuteScalar()!);
        scheduleCount.Should().Be(1);

        // Verify pattern
        var patternSql = "SELECT COUNT(*) FROM schedule_pattern WHERE schedule_id = @id";
        using var patternCmd = new NpgsqlCommand(patternSql, _conn);
        patternCmd.Parameters.AddWithValue("@id", scheduleId);
        var patternCount = Convert.ToInt32(patternCmd.ExecuteScalar()!);
        patternCount.Should().Be(1);

        Console.WriteLine($"\n=== Complete Workflow Test ===");
        Console.WriteLine($"Schedule ID: {scheduleId}");
        Console.WriteLine($"Execution Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Schedule Active: ✓");
        Console.WriteLine($"Pattern Created: ✓");
    }

    [Fact]
    public void InsertSchedule_Performance_HandlesMultipleInserts()
    {
        // Arrange
        var clientId = CreateTestClient("Performance Test Client");
        var caregiverId = CreateTestCaregiver("Performance Test Caregiver");

        var stopwatch = Stopwatch.StartNew();
        var insertedIds = new List<int>();

        // Act - Insert 10 schedules
        for (int i = 0; i < 10; i++)
        {
            using var tran = _conn.BeginTransaction();
            var scheduleId = ScheduleRepository.InsertSchedule(
                _conn, tran, clientId,
                new DateTime(2026, 8, 1).AddDays(i * 7),
                new DateTime(2026, 8, 7).AddDays(i * 7),
                "2 1 0");

            ScheduleRepository.InsertSchedulePattern(
                _conn, tran, scheduleId,
                new DateTime(2026, 8, 1).AddDays(i * 7),
                new DateTime(2026, 8, 7).AddDays(i * 7),
                new TimeSpan(9, 0, 0), new TimeSpan(17, 0, 0),
                caregiverId, "Test Service", "2 1 0");

            tran.Commit();
            insertedIds.Add(scheduleId);
            _createdScheduleIds.Add(scheduleId);
        }

        stopwatch.Stop();

        // Assert
        stopwatch.ElapsedMilliseconds.Should().BeLessThan(5000, "should complete within 5 seconds");
        insertedIds.Should().HaveCount(10);
        insertedIds.Should().OnlyHaveUniqueItems("all schedule IDs should be unique");

        Console.WriteLine($"\n=== Performance Test ===");
        Console.WriteLine($"Schedules Inserted: 10");
        Console.WriteLine($"Total Time: {stopwatch.ElapsedMilliseconds} ms");
        Console.WriteLine($"Average Time: {stopwatch.ElapsedMilliseconds / 10.0:F1} ms/insert");
    }

    [Fact]
    public void InsertSchedule_DifferentRecurrenceRules_AllSupported()
    {
        // Arrange
        var clientId = CreateTestClient("Recurrence Test Client");
        var caregiverId = CreateTestCaregiver("Recurrence Test Caregiver");

        var testCases = new[]
        {
            ("2 1 0", "Daily"),
            ("3 1 135", "Mon/Wed/Fri"),
            ("3 1 67", "Weekends"),
            ("3 1 12345", "Weekdays"),
            ("2 2 0", "Every 2 days")
        };

        var insertedIds = new List<int>();

        // Act & Assert
        foreach (var (rule, description) in testCases)
        {
            using var tran = _conn.BeginTransaction();
            var scheduleId = ScheduleRepository.InsertSchedule(
                _conn, tran, clientId,
                new DateTime(2026, 9, 1),
                new DateTime(2026, 9, 30),
                rule);

            tran.Commit();
            _createdScheduleIds.Add(scheduleId);
            insertedIds.Add(scheduleId);

            // Verify rule was saved correctly
            var sql = "SELECT recurrence_rule FROM schedule WHERE schedule_id = @id";
            using var cmd = new NpgsqlCommand(sql, _conn);
            cmd.Parameters.AddWithValue("@id", scheduleId);
            var savedRule = cmd.ExecuteScalar()?.ToString();

            savedRule.Should().Be(rule, $"{description} rule should be saved correctly");

            Console.WriteLine($"✓ {description}: {rule}");
        }

        insertedIds.Should().HaveCount(5, "all 5 schedules should be inserted");
    }
}
