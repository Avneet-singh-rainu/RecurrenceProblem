using RecurrenceProblemSolution.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RecurrenceProblemSolution.Services
{

    // Recurrence materialization helper
    public static class RecurrenceMaterializer
    {
        // Time Complexity: 
        //   - One-time: O(1)
        //   - Daily: O(D/I) where D = days in range, I = interval
        //   - Weekly: O(W * N) where W = weeks in range, N = number of days per week
        // Space Complexity: O(O) where O = number of occurrences generated
        public static List<DateTime> Materialize(DateTime start, DateTime end, string rule)
        {
            var stopwatch = Stopwatch.StartNew();
            var initialMemory = GC.GetTotalMemory(false);
            var result = MaterializeInternal(start, end, rule);
            stopwatch.Stop();
            var finalMemory = GC.GetTotalMemory(false);
            // Only show detailed metrics for large results or slow operations
            if (result.Count > 50 || stopwatch.ElapsedMilliseconds > 10)
            {
                var metrics = new PerformanceMetrics
                {
                    ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
                    MemoryUsedBytes = Math.Max(0, finalMemory - initialMemory),
                    TotalOccurrencesChecked = result.Count,
                    ConflictsFound = 0,
                    PhaseDescription = "Recurrence Materialization"
                };
                metrics.PrintMetrics();
            }
            return result;
        }
        private static List<DateTime> MaterializeInternal(DateTime start, DateTime end, string rule)
        {
            var result = new List<DateTime>();
            if (string.IsNullOrWhiteSpace(rule)) return result;
            // Clean the rule - remove quotes if present and trim
            string cleanRule = rule.Replace("'", "").Trim();
            string[] parts = cleanRule.Split(' ');
            if (parts.Length == 0) return result;
            int type = int.Parse(parts[0]);
            int interval = parts.Length > 1 ? int.Parse(parts[1]) : 1;
            switch (type)
            {
                case 1:
                    result.Add(start);
                    break;
                case 2:
                    int mode = parts.Length > 2 ? int.Parse(parts[2]) : 0; // 0=all days, 1=weekdays
                    for (DateTime d = start; d <= end; d = d.AddDays(interval))
                    {
                        if (mode == 0 || (mode == 1 && d.DayOfWeek >= DayOfWeek.Monday && d.DayOfWeek <= DayOfWeek.Friday))
                            result.Add(d);
                    }
                    break;
                case 3:
                    int weekInterval = interval;
                    string days = parts.Length > 2 ? parts[2] : "1234567";
                    for (DateTime baseDate = start; baseDate <= end; baseDate = baseDate.AddDays(7 * weekInterval))
                    {
                        foreach (char c in days)
                        {
                            int dow = int.Parse(c.ToString());
                            DateTime occ = GetWeekday(baseDate, dow);
                            if (occ >= start && occ <= end)
                                result.Add(occ);
                        }
                    }
                    break;
            }
            return result;
        }
        private static DateTime GetWeekday(DateTime baseDate, int dayNum)
        {
            int diff = (dayNum - (int)baseDate.DayOfWeek + 7) % 7;
            return baseDate.AddDays(diff);
        }
    }

}
