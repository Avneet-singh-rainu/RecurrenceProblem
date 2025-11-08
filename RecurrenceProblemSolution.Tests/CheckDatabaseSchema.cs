using Npgsql;
using Xunit;

namespace RecurrenceProblemSolution.Tests;

public class CheckDatabaseSchema
{
    private const string ConnectionString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";

    [Fact]
    public void CheckScheduleTableSchema()
    {
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();

        var sql = @"
            SELECT column_name, data_type 
            FROM information_schema.columns 
            WHERE table_name = 'schedule' 
            ORDER BY ordinal_position;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        Console.WriteLine("\n=== SCHEDULE TABLE COLUMNS ===");
        while (reader.Read())
        {
            Console.WriteLine($"{reader["column_name"]}: {reader["data_type"]}");
        }
    }

    [Fact]
    public void CheckClientTableSchema()
    {
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();

        var sql = @"
            SELECT column_name, data_type 
            FROM information_schema.columns 
            WHERE table_name = 'client' 
            ORDER BY ordinal_position;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        Console.WriteLine("\n=== CLIENT TABLE COLUMNS ===");
        while (reader.Read())
        {
            Console.WriteLine($"{reader["column_name"]}: {reader["data_type"]}");
        }
    }

    [Fact]
    public void CheckCaregiverTableSchema()
    {
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();

        var sql = @"
            SELECT column_name, data_type 
            FROM information_schema.columns 
            WHERE table_name = 'caregiver' 
            ORDER BY ordinal_position;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        Console.WriteLine("\n=== CAREGIVER TABLE COLUMNS ===");
        while (reader.Read())
        {
            Console.WriteLine($"{reader["column_name"]}: {reader["data_type"]}");
        }
    }

    [Fact]
    public void CheckSchedulePatternTableSchema()
    {
        using var conn = new NpgsqlConnection(ConnectionString);
        conn.Open();

        var sql = @"
            SELECT column_name, data_type 
            FROM information_schema.columns 
            WHERE table_name = 'schedule_pattern' 
            ORDER BY ordinal_position;
        ";

        using var cmd = new NpgsqlCommand(sql, conn);
        using var reader = cmd.ExecuteReader();

        Console.WriteLine("\n=== SCHEDULE_PATTERN TABLE COLUMNS ===");
        while (reader.Read())
        {
            Console.WriteLine($"{reader["column_name"]}: {reader["data_type"]}");
        }
    }
}
