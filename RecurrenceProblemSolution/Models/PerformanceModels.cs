using System;
using System.Collections.Generic;
using System.Linq;

namespace RecurrenceProblemSolution.Models
{
    public class PerformanceMetrics
    {
        public long ExecutionTimeMs { get; set; }
        public long MemoryUsedBytes { get; set; }
        public int TotalOccurrencesChecked { get; set; }
        public int ConflictsFound { get; set; }
        public string PhaseDescription { get; set; } = string.Empty;

        public void PrintMetrics()
        {
            Console.WriteLine($"?? Performance Metrics - {PhaseDescription}:");
            Console.WriteLine($"   ??  Execution Time: {ExecutionTimeMs:N0} ms");
            Console.WriteLine($"   ?? Memory Used: {MemoryUsedBytes / 1024.0:N1} KB");
            Console.WriteLine($"   ?? Occurrences Checked: {TotalOccurrencesChecked:N0}");
            Console.WriteLine($"   ??  Conflicts Found: {ConflictsFound:N0}");
            Console.WriteLine($"   ?? Performance: {(TotalOccurrencesChecked > 0 ? TotalOccurrencesChecked / (double)ExecutionTimeMs * 1000 : 0):N0} occurrences/sec");
            Console.WriteLine();

            // Add to session tracking
            PerformanceTracker.AddMetrics(this);
        }
    }

    public static class PerformanceTracker
    {
        public static List<PerformanceMetrics> SessionMetrics = new List<PerformanceMetrics>();

        public static void AddMetrics(PerformanceMetrics metrics)
        {
            SessionMetrics.Add(metrics);
        }

        public static void PrintSessionSummary()
        {
            if (!SessionMetrics.Any()) return;

            Console.WriteLine("\n" + new string('=', 70));
            Console.WriteLine("?? SESSION PERFORMANCE SUMMARY");
            Console.WriteLine(new string('=', 70));

            var totalTime = SessionMetrics.Sum(m => m.ExecutionTimeMs);
            var totalMemory = SessionMetrics.Sum(m => m.MemoryUsedBytes);
            var totalOccurrences = SessionMetrics.Sum(m => m.TotalOccurrencesChecked);
            var totalConflicts = SessionMetrics.Sum(m => m.ConflictsFound);

            Console.WriteLine($"?? Total Operations: {SessionMetrics.Count}");
            Console.WriteLine($"??  Total Time: {totalTime:N0} ms ({totalTime / 1000.0:F2} seconds)");
            Console.WriteLine($"?? Total Memory: {totalMemory / 1024.0:N1} KB");
            Console.WriteLine($"?? Total Occurrences Processed: {totalOccurrences:N0}");
            Console.WriteLine($"??  Total Conflicts Found: {totalConflicts:N0}");
            Console.WriteLine($"?? Overall Rate: {(totalOccurrences > 0 ? totalOccurrences / (double)totalTime * 1000 : 0):N0} occurrences/sec");

            Console.WriteLine("\n?? Operation Breakdown:");
            foreach (var group in SessionMetrics.GroupBy(m => m.PhaseDescription))
            {
                var groupTime = group.Sum(m => m.ExecutionTimeMs);
                var groupOccurrences = group.Sum(m => m.TotalOccurrencesChecked);
                var groupConflicts = group.Sum(m => m.ConflictsFound);
                Console.WriteLine($"   {group.Key}: {group.Count()} ops, {groupTime:N0}ms, {groupOccurrences:N0} occurrences, {groupConflicts:N0} conflicts");
            }

            Console.WriteLine(new string('=', 70));
        }
    }
}