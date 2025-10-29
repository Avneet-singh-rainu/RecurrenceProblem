//using IntervalTree;
//using RecurrenceProblemSolution.Data;
//using RecurrenceProblemSolution.Models;
//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Reflection;


//namespace RecurrenceProblemSolution.Services
//{
//    /// <summary>
//    /// Provides interval-tree based querying and time overlap logic.
//    /// </summary>
//    public class IntervalService
//    {
//        private readonly TaskRepository _repo;

//        public IntervalService(TaskRepository repo)
//        {
//            _repo = repo;
//        }

//        /// <summary>
//        /// Loads caregiver tasks into an in-memory interval tree keyed by date ranges.
//        /// Note: The interval tree uses [start, end) semantics so EndDate is converted to exclusive by adding one day.
//        /// </summary>
//        public IntervalTree<DateTime, TaskInterval> LoadTasksIntoIntervalTree(int caregiverId)
//        {
//            var tree = new IntervalTree<DateTime, TaskInterval>();

//            var tasks = _repo.GetTasksForCaregiver(caregiverId);
//            foreach (var task in tasks)
//            {
//                // IntervalTree requires [start, end) so make EndDate exclusive
//                tree.Add(task.StartDate, task.EndDate.AddDays(1), task);
//            }

//            return tree;
//        }

//        /// <summary>
//        /// Returns tasks that overlap both by date and time with the provided newTask.
//        /// </summary>
//        public List<TaskInterval> GetTimeConflicts(TaskInterval newTask)
//        {
//            var tree = LoadTasksIntoIntervalTree(newTask.CaregiverId);
//            var dateConflicts = tree.Query(newTask.StartDate, newTask.EndDate.AddDays(1)).ToList();
//            return dateConflicts.Where(t => IntervalsOverlap(t.StartTime, t.EndTime, newTask.StartTime, newTask.EndTime)).ToList();
//        }

//        /// <summary>
//        /// Checks whether two time-of-day intervals overlap.
//        /// Handles intervals that wrap past midnight, e.g. 22:00-02:00.
//        /// </summary>
//        public bool IntervalsOverlap(TimeSpan start1, TimeSpan end1, TimeSpan start2, TimeSpan end2)
//        {
//            var (s1, e1) = ToIntervalOn24Or48HourClock(start1, end1);
//            var (s2, e2) = ToIntervalOn24Or48HourClock(start2, end2);

//            return s1 < e2 && s2 < e1;
//        }

//        private static (int, int) ToIntervalOn24Or48HourClock(TimeSpan start, TimeSpan end)
//        {
//            int startMinutes = (int)start.TotalMinutes;
//            int endMinutes = (int)end.TotalMinutes;

//            if (endMinutes <= startMinutes)
//            {
//                // If end is less-than-or-equal start, it wraps past midnight
//                endMinutes += 1440; // add one day in minutes
//            }

//            return (startMinutes, endMinutes);
//        }

//        public List<TaskInterval> GetMultiFactorConflicts(TaskInterval newTask, List<ConflictRule> rules)
//        {
//            var tree = LoadTasksIntoIntervalTree(newTask.CaregiverId);
//            var dateConflicts = tree.Query(newTask.StartDate, newTask.EndDate.AddDays(1)).ToList();

//            var timeConflicts = dateConflicts
//                .Where(t => IntervalsOverlap(t.StartTime, t.EndTime, newTask.StartTime, newTask.EndTime))
//                .ToList();

//            var enabledProps = rules
//                .Where(r => r.Enabled)
//                .Select(r => r.PropertyName)
//                .ToList();

//            var taskType = typeof(TaskInterval);

//            var conflicts = new List<TaskInterval>();

//            foreach (var existing in timeConflicts)
//            {
//                foreach (var propName in enabledProps)
//                {
//                    var prop = taskType.GetProperty(propName,
//                        BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);

//                    if (prop == null) continue;

//                    var val1 = prop.GetValue(existing);
//                    var val2 = prop.GetValue(newTask);

//                    if (val1 != null && val2 != null && val1.Equals(val2))
//                    {
//                        conflicts.Add(existing);
//                        break; // one matching factor is enough
//                    }
//                }
//            }

//            return conflicts;
//        }

//    }
//}

using IntervalTree;
using RecurrenceProblemSolution.Data;
using RecurrenceProblemSolution.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace RecurrenceProblemSolution.Services
{
    public class IntervalService
    {
        private readonly TaskRepository _repo;

        public IntervalService(TaskRepository repo)
        {
            _repo = repo;
        }

        public IntervalTree<DateTime, TaskInterval> LoadTasksIntoIntervalTree(int caregiverId)
        {
            var sw = Stopwatch.StartNew();

            var tree = new IntervalTree<DateTime, TaskInterval>();

            var tasks = _repo.GetTasksForCaregiver(caregiverId);
            Console.WriteLine($"[LoadTasksIntoIntervalTree] Fetch DB tasks: {sw.ElapsedMilliseconds} ms");

            foreach (var task in tasks)
                tree.Add(task.StartDate, task.EndDate.AddDays(1), task);

            sw.Stop();
            Console.WriteLine($"[LoadTasksIntoIntervalTree] Tree build time: {sw.ElapsedMilliseconds} ms");

            return tree;
        }
        public IntervalTree<DateTime, TaskInterval> LoadTasksIntoIntervalTreeByCaretaker(int caretakerId)
        {
            var sw = Stopwatch.StartNew();

            var tree = new IntervalTree<DateTime, TaskInterval>();

            // Fetch caretaker tasks from repository
            var tasks = _repo.GetTasksForCaretaker(caretakerId);
            Console.WriteLine($"[LoadTasksIntoIntervalTreeByCaretaker] Fetch DB tasks: {sw.ElapsedMilliseconds} ms");

            foreach (var task in tasks)
                tree.Add(task.StartDate, task.EndDate.AddDays(1), task);

            sw.Stop();
            Console.WriteLine($"[LoadTasksIntoIntervalTreeByCaretaker] Tree build time: {sw.ElapsedMilliseconds} ms");

            return tree;
        }

        public List<TaskInterval> GetTimeConflicts(TaskInterval newTask)
        {
            var total = Stopwatch.StartNew();

            var sw = Stopwatch.StartNew();
            var tree = LoadTasksIntoIntervalTree(newTask.CaregiverId);
            Console.WriteLine($"[GetTimeConflicts] Load tree: {sw.ElapsedMilliseconds} ms");

            sw.Restart();
            var dateConflicts = tree.Query(newTask.StartDate, newTask.EndDate.AddDays(1)).ToList();
            Console.WriteLine($"[GetTimeConflicts] Date query: {sw.ElapsedMilliseconds} ms (Found {dateConflicts.Count})");

            sw.Restart();
            var timeConflicts = dateConflicts
                .Where(t => IntervalsOverlap(t.StartTime, t.EndTime, newTask.StartTime, newTask.EndTime))
                .ToList();
            Console.WriteLine($"[GetTimeConflicts] Time overlap filtering: {sw.ElapsedMilliseconds} ms (Found {timeConflicts.Count})");

            total.Stop();
            Console.WriteLine($"[GetTimeConflicts] TOTAL: {total.ElapsedMilliseconds} ms");

            return timeConflicts;
        }

        public bool IntervalsOverlap(TimeSpan start1, TimeSpan end1, TimeSpan start2, TimeSpan end2)
        {
            var (s1, e1) = ToIntervalOn24Or48HourClock(start1, end1);
            var (s2, e2) = ToIntervalOn24Or48HourClock(start2, end2);
            return s1 < e2 && s2 < e1;
        }

        private static (int, int) ToIntervalOn24Or48HourClock(TimeSpan start, TimeSpan end)
        {
            int startMinutes = (int)start.TotalMinutes;
            int endMinutes = (int)end.TotalMinutes;
            if (endMinutes <= startMinutes) endMinutes += 1440;
            return (startMinutes, endMinutes);
        }

        //public List<TaskInterval> GetMultiFactorConflicts(TaskInterval newTask, List<ConflictRule> rules)
        //{

        //    Console.WriteLine("\n================ NEW TASK INSERT REQUEST ================");
        //    Console.WriteLine($"Caregiver: {newTask.CaregiverId}");
        //    Console.WriteLine($"Date Range: {newTask.StartDate:yyyy-MM-dd} -> {newTask.EndDate:yyyy-MM-dd}");
        //    Console.WriteLine($"Time: {newTask.StartTime} -> {newTask.EndTime}");
        //    Console.WriteLine($"CaretakerId: {newTask.CaretakerId}, LocationId: {newTask.LocationId}");
        //    Console.WriteLine($"ShiftType: {newTask.ShiftType}, TaskType: {newTask.TaskType}, RoomId: {newTask.RoomId}, Zone: {newTask.Zone}");
        //    Console.WriteLine("========================================================\n");

        //    var total = Stopwatch.StartNew();

        //    var sw = Stopwatch.StartNew();
        //    var tree = LoadTasksIntoIntervalTree(newTask.CaregiverId);
        //    Console.WriteLine($"[GetMultiFactorConflicts] Load tree: {sw.ElapsedMilliseconds} ms");

        //    sw.Restart();
        //    var dateConflicts = tree.Query(newTask.StartDate, newTask.EndDate.AddDays(1)).ToList();
        //    Console.WriteLine($"[GetMultiFactorConflicts] Date range query: {sw.ElapsedMilliseconds} ms (Found {dateConflicts.Count})");

        //    sw.Restart();
        //    var timeConflicts = dateConflicts
        //        .Where(t => IntervalsOverlap(t.StartTime, t.EndTime, newTask.StartTime, newTask.EndTime))
        //        .ToList();
        //    Console.WriteLine($"[GetMultiFactorConflicts] Time overlap filtering: {sw.ElapsedMilliseconds} ms (Found {timeConflicts.Count})");

        //    // If no rules are enabled, all time conflicts are conflicts
        //    var enabledProps = rules.Where(r => r.Enabled).Select(r => r.PropertyName).ToList();
        //    if (enabledProps.Count == 0)
        //    {
        //        Console.WriteLine("[GetMultiFactorConflicts] No active conflict rules – using date/time overlap only.");
        //        return timeConflicts;
        //    }

        //    sw.Restart();
        //    var taskType = typeof(TaskInterval);
        //    var conflicts = new List<TaskInterval>();

        //    foreach (var existing in timeConflicts)
        //    {
        //        bool matchFound = false;

        //        // Property-level matching
        //        foreach (var propName in enabledProps)
        //        {
        //            var prop = taskType.GetProperty(propName,
        //                BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
        //            if (prop == null) continue;

        //            var val1 = prop.GetValue(existing);
        //            var val2 = prop.GetValue(newTask);

        //            if (val1 != null && val2 != null && val1.Equals(val2))
        //            {
        //                matchFound = true;
        //                break;
        //            }
        //        }

        //        // Always include time overlaps
        //        // If property rule matches OR purely time conflict — include it
        //        if (matchFound || IntervalsOverlap(existing.StartTime, existing.EndTime, newTask.StartTime, newTask.EndTime))
        //        {
        //            conflicts.Add(existing);
        //        }
        //    }

        //    Console.WriteLine($"[GetMultiFactorConflicts] Property comparison: {sw.ElapsedMilliseconds} ms (Conflicts: {conflicts.Count})");

        //    total.Stop();
        //    Console.WriteLine($"[GetMultiFactorConflicts] TOTAL: {total.ElapsedMilliseconds} ms");

        //    return conflicts;
        //}

        public List<TaskInterval> GetMultiFactorConflicts(TaskInterval newTask, List<ConflictRule> rules)
        {

            Console.WriteLine("\n================ NEW TASK INSERT REQUEST ================");
            Console.WriteLine($"Caregiver: {newTask.CaregiverId}");
            Console.WriteLine($"Date Range: {newTask.StartDate:yyyy-MM-dd} -> {newTask.EndDate:yyyy-MM-dd}");
            Console.WriteLine($"Time: {newTask.StartTime} -> {newTask.EndTime}");
            Console.WriteLine($"CaretakerId: {newTask.CaretakerId}, LocationId: {newTask.LocationId}");
            Console.WriteLine($"ShiftType: {newTask.ShiftType}, TaskType: {newTask.TaskType}, RoomId: {newTask.RoomId}, Zone: {newTask.Zone}");
            Console.WriteLine("========================================================\n");

            var total = Stopwatch.StartNew();

            var sw = Stopwatch.StartNew();

            // 1️ Load caregiver tasks
            var caregiverTree = LoadTasksIntoIntervalTree(newTask.CaregiverId);
            Console.WriteLine($"[ConflictCheck] Caregiver tree load: {sw.ElapsedMilliseconds} ms");

            // 2️ Load caretaker tasks
            sw.Restart();
            var caretakerTree = LoadTasksIntoIntervalTreeByCaretaker(newTask.CaretakerId);
            Console.WriteLine($"[ConflictCheck] Caretaker tree load: {sw.ElapsedMilliseconds} ms");

            // 3️ Merge both lists (no duplicates)
            sw.Restart();
            var dateConflicts = caregiverTree
                .Query(newTask.StartDate, newTask.EndDate.AddDays(1))
                .Concat(caretakerTree.Query(newTask.StartDate, newTask.EndDate.AddDays(1)))
                .Where(t => t.StartDate <= newTask.EndDate && t.EndDate >= newTask.StartDate)
                .DistinctBy(t => t.Id)
                .ToList();

            Console.WriteLine($"[ConflictCheck] Date range merged query: {sw.ElapsedMilliseconds} ms (Found {dateConflicts.Count})");

            // 4️ Filter by overlapping time
            sw.Restart();
            var timeConflicts = dateConflicts
                .Where(t => IntervalsOverlap(t.StartTime, t.EndTime, newTask.StartTime, newTask.EndTime))
                .ToList();

            Console.WriteLine($"[ConflictCheck] Time overlap filtering: {sw.ElapsedMilliseconds} ms (Found {timeConflicts.Count})");

            //5️ Apply dynamic property-based rules
            var enabledProps = rules.Where(r => r.Enabled).Select(r => r.PropertyName).ToList();
            if (enabledProps.Count == 0)
            {
                Console.WriteLine("[ConflictCheck] No active rules - using time overlap only.");
                return timeConflicts;
            }

            var taskType = typeof(TaskInterval);
            var conflicts = new List<TaskInterval>();

            foreach (var existing in timeConflicts)
            {
                bool matchFound = false;
                foreach (var propName in enabledProps)
                {
                    var prop = taskType.GetProperty(propName,
                        BindingFlags.IgnoreCase | BindingFlags.Public | BindingFlags.Instance);
                    if (prop == null) continue;

                    var val1 = prop.GetValue(existing);
                    var val2 = prop.GetValue(newTask);

                    if (val1 != null && val2 != null && val1.Equals(val2))
                    {
                        matchFound = true;
                        break;
                    }
                }

                if (matchFound)
                    conflicts.Add(existing);
            }

            Console.WriteLine($"[ConflictCheck] Property comparison: {sw.ElapsedMilliseconds} ms (Conflicts: {conflicts.Count})");

            total.Stop();
            Console.WriteLine($"[ConflictCheck] TOTAL: {total.ElapsedMilliseconds} ms");

            return conflicts;
        }



    }
}

