using Npgsql;
using RecurrenceProblemSolution.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Data
{
    /// <summary>
    /// Database access abstraction for Task records.
    /// Provides basic CRUD operations and helper methods to materialize date ranges.
    /// </summary>
    public class TaskRepository
    {
        private readonly string _connString;

        /// <summary>
        /// Create a new repository using provided PostgreSQL connection string.
        /// </summary>
        public TaskRepository(string connString)
        {
            _connString = connString;
        }

        /// <summary>
        /// Get all tasks for a caregiver (original database rows, not materialized per-day).
        /// </summary>
        public IEnumerable<TaskInterval> GetTasksForCaregiver(int caregiverId)
        {
            var list = new List<TaskInterval>();

            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            string sql = @"
                SELECT id, caregiverid, caregivername, start_date, end_date, start_time, end_time, caretaker_id
                FROM Task
                WHERE caregiverid = @caregiverid";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("caregiverid", caregiverId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var task = new TaskInterval
                {
                    Id = reader.GetInt32(0),
                    CaregiverId = reader.GetInt32(1),
                    CaregiverName = reader.GetString(2),
                    StartDate = reader.GetDateTime(3),
                    EndDate = reader.GetDateTime(4),
                    StartTime = reader.GetTimeSpan(5),
                    EndTime = reader.GetTimeSpan(6),
                    CaretakerId = reader.GetInt32(7)
                };

                list.Add(task);
            }

            return list;
        }

        /// <summary>
        /// Insert a new task row into the database.
        /// </summary>
        //public void InsertTask(TaskInterval task)
        //{
        //    using var conn = new NpgsqlConnection(_connString);
        //    conn.Open();

        //    string insertSql = @"
        //        INSERT INTO Task (caregiverid, caregivername, start_date, end_date, start_time, end_time)
        //        VALUES (@caregiverid, @caregivername, @startdate, @enddate, @starttime, @endtime)";

        //    using var cmd = new NpgsqlCommand(insertSql, conn);
        //    cmd.Parameters.AddWithValue("caregiverid", task.CaregiverId);
        //    cmd.Parameters.AddWithValue("caregivername", task.CaregiverName);
        //    cmd.Parameters.AddWithValue("startdate", task.StartDate);
        //    cmd.Parameters.AddWithValue("enddate", task.EndDate);
        //    cmd.Parameters.AddWithValue("starttime", task.StartTime);
        //    cmd.Parameters.AddWithValue("endtime", task.EndTime);

        //    cmd.ExecuteNonQuery();
        //}
        public void InsertTask(TaskInterval task)
        {
            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            string insertSql = @"
        INSERT INTO Task (
            caregiverid,
            caregivername,
            start_date,
            end_date,
            start_time,
            end_time,
            caretaker_id,
            is_active,
            created_on,
            updated_on
        )
        VALUES (
            @caregiverid,
            @caregivername,
            @startdate,
            @enddate,
            @starttime,
            @endtime,
            @caretakerid,
            @isactive,
            @createdon,
            @updatedon
        );";

            using var cmd = new NpgsqlCommand(insertSql, conn);

            cmd.Parameters.AddWithValue("caregiverid", task.CaregiverId);
            cmd.Parameters.AddWithValue("caregivername", task.CaregiverName ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("startdate", task.StartDate);
            cmd.Parameters.AddWithValue("enddate", task.EndDate);
            cmd.Parameters.AddWithValue("starttime", task.StartTime);
            cmd.Parameters.AddWithValue("endtime", task.EndTime);
            cmd.Parameters.AddWithValue("caretakerid", task.CaretakerId);
            //cmd.Parameters.AddWithValue("caretakername", task.CaretakerName ?? (object)DBNull.Value);
            //cmd.Parameters.AddWithValue("tasktitle", task.TaskTitle ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("isactive", "Y");
            cmd.Parameters.AddWithValue("createdon", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("updatedon", DateTime.UtcNow);

            cmd.ExecuteNonQuery();
        }


        /// <summary>
        /// Delete a task by id.
        /// </summary>
        public void DeleteTask(int id)
        {
            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            using var delCmd = new NpgsqlCommand("DELETE FROM Task WHERE id = @id", conn);
            delCmd.Parameters.AddWithValue("id", id);
            delCmd.ExecuteNonQuery();
        }

        /// <summary>
        /// Update only the end_time column for a task.
        /// </summary>
        public void UpdateTaskEndTime(int id, TimeSpan endTime)
        {
            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            using var updateCmd = new NpgsqlCommand("UPDATE Task SET end_time = @endtime WHERE id = @id", conn);
            updateCmd.Parameters.AddWithValue("endtime", endTime);
            updateCmd.Parameters.AddWithValue("id", id);
            updateCmd.ExecuteNonQuery();
        }

        /// <summary>
        /// Update only the start_time column for a task.
        /// </summary>
        public void UpdateTaskStartTime(int id, TimeSpan startTime)
        {
            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            using var updateCmd = new NpgsqlCommand("UPDATE Task SET start_time = @starttime WHERE id = @id", conn);
            updateCmd.Parameters.AddWithValue("starttime", startTime);
            updateCmd.Parameters.AddWithValue("id", id);
            updateCmd.ExecuteNonQuery();
        }

        /// <summary>
        /// Materialize tasks day-by-day for a caregiver within the provided date range.
        /// Useful when you need to work with per-day entries for queries or UI.
        /// </summary>
        /// <param name="startDate">Inclusive range start</param>
        /// <param name="endDate">Inclusive range end</param>
        /// <param name="caregiverId">Caregiver identifier</param>
        /// <returns>A list of TaskInterval where each item represents a single day of a task.</returns>
        public IEnumerable<TaskInterval> GetTasksMaterialized(DateTime startDate, DateTime endDate, int caregiverId)
        {
            var list = new List<TaskInterval>();

            using var conn = new NpgsqlConnection(_connString);
            conn.Open();
            Stopwatch t = new();
            t.Start();

            string sql = @"
        SELECT id, caregiverid, caregivername, start_date, end_date, start_time, end_time
        FROM Task
        WHERE caregiverid = @caregiverId
          AND (start_date <= @endDate AND end_date >= @startDate)";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("caregiverId", caregiverId);
            cmd.Parameters.AddWithValue("startDate", startDate);
            cmd.Parameters.AddWithValue("endDate", endDate);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int id = reader.GetInt32(0);
                int cgId = reader.GetInt32(1);
                string cgName = reader.GetString(2);
                DateTime taskStart = reader.GetDateTime(3);
                DateTime taskEnd = reader.GetDateTime(4);
                TimeSpan startTime = reader.GetTimeSpan(5);
                TimeSpan endTime = reader.GetTimeSpan(6);

                // Determine the overlap range between task and requested range
                DateTime materialStart = taskStart > startDate ? taskStart : startDate;
                DateTime materialEnd = taskEnd < endDate ? taskEnd : endDate;

                // Materialize each day in memory
                for (var day = materialStart.Date; day <= materialEnd.Date; day = day.AddDays(1))
                {
                    list.Add(new TaskInterval
                    {
                        Id = id,
                        CaregiverId = cgId,
                        CaregiverName = cgName,
                        StartDate = day,
                        EndDate = day,
                        StartTime = startTime,
                        EndTime = endTime
                    });
                }
            }
            t.Stop();
            Console.WriteLine($"Query + materialization time: {t.ElapsedMilliseconds} ms");
            return list;
        }

        public IEnumerable<TaskInterval> GetTasksForCaretaker(int caretakerId)
        {
            var list = new List<TaskInterval>();

            using var conn = new NpgsqlConnection(_connString);
            conn.Open();

            string sql = @"
        SELECT id, caregiverid, caregivername, start_date, end_date, start_time, end_time, caretaker_id
        FROM Task
        WHERE caretaker_id = @caretakerid";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("caretakerid", caretakerId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var task = new TaskInterval
                {
                    Id = reader.GetInt32(0),
                    CaregiverId = reader.GetInt32(1),
                    CaregiverName = reader.GetString(2),
                    StartDate = reader.GetDateTime(3),
                    EndDate = reader.GetDateTime(4),
                    StartTime = reader.GetTimeSpan(5),
                    EndTime = reader.GetTimeSpan(6),
                    CaretakerId = reader.GetInt32(7)
                };

                list.Add(task);
            }

            return list;
        }

    }
}
