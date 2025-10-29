using System;

namespace RecurrenceProblemSolution.Services
{
    public class ComplexityEstimator
    {
        public void Estimate()
        {
            int tasksPerDay = 20;
            int years = 20;
            int daysPerYear = 365;

            int totalDays = daysPerYear * years; // 365 * 20 = 7,300
            long totalTasks = (long)tasksPerDay * totalDays; // 20 * 7,300 = 146,000

            double k = totalTasks;
            double log2k = Math.Log(k) / Math.Log(2.0);
            double buildOps = k * log2k;
            double materializationOps = k;

            int conflictsSingleDay = tasksPerDay;
            int conflictsOneYear = tasksPerDay * daysPerYear;
            int conflictsAllYears = (int)totalTasks;

            int perTaskBytesLower = 200;
            int perTaskBytesUpper = 2000;

            long memBytesLower = totalTasks * (long)perTaskBytesLower;
            long memBytesUpper = totalTasks * (long)perTaskBytesUpper;

            double memMBLower = memBytesLower / 1024.0 / 1024.0;
            double memMBUpper = memBytesUpper / 1024.0 / 1024.0;

            Console.WriteLine("===== Scheduling Complexity Estimates =====");
            Console.WriteLine($"Tasks per day: {tasksPerDay}, Years: {years}, Days total: {totalDays}");
            Console.WriteLine($"Total materialized tasks (k): {totalTasks:N0}");

            Console.WriteLine("\nAlgorithmic Big-O (substitute k = 146,000):");
            Console.WriteLine(" - Build interval tree: O(k log k)");
            Console.WriteLine(" - Materialization: O(D) where D = k");
            Console.WriteLine(" - Query for time conflicts: O(log k + c)");
            Console.WriteLine(" - Conflict handling loop: O(c)");

            Console.WriteLine("\nNumeric operation estimates:");
            Console.WriteLine($" - k = {k:N0}");
            Console.WriteLine($" - log2(k) ≈ {log2k:F3}");
            Console.WriteLine($" - Build ops ≈ {buildOps:N0}");
            Console.WriteLine($" - Materialization entries (D) = {materializationOps:N0}");

            Console.WriteLine("\nConflict examples:");
            Console.WriteLine($" - Single-day conflicts: {conflictsSingleDay}");
            Console.WriteLine($" - One-year conflicts: {conflictsOneYear:N0}");
            Console.WriteLine($" - All-year conflicts: {conflictsAllYears:N0}");

            Console.WriteLine("\nConcrete cost examples:");
            Console.WriteLine($" - Single day insert: O(log k + {conflictsSingleDay}) ≈ {(Math.Log(k) / Math.Log(2.0) + conflictsSingleDay):F0} ops");
            Console.WriteLine($" - 20-year insert: O(log k + {conflictsAllYears:N0}) → dominated by {conflictsAllYears:N0}");

            Console.WriteLine("\nMemory footprint estimates:");
            Console.WriteLine($" - Per-task object: {perTaskBytesLower}–{perTaskBytesUpper} bytes");
            Console.WriteLine($" - Lower bound: {memBytesLower:N0} bytes ({memMBLower:F2} MB)");
            Console.WriteLine($" - Upper bound: {memBytesUpper:N0} bytes ({memMBUpper:F2} MB)");

            Console.WriteLine("\nSummary:");
            Console.WriteLine($" - k = {k:N0} → O(k log k) ≈ {buildOps:N0} operations");
            Console.WriteLine($" - Materialization D = {materializationOps:N0}");
            Console.WriteLine(" - Typical insert: cheap (~20 conflicts).");
            Console.WriteLine(" - Large inserts (multi-day): linear cost growth.");
        }
    }
}
