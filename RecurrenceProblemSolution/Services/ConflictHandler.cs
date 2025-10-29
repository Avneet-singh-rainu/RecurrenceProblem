//using RecurrenceProblemSolution.Data;
//using RecurrenceProblemSolution.Models;
//using System;
//using System.Collections.Generic;

//namespace RecurrenceProblemSolution.Services
//{
//    /// <summary>
//    /// Handles conflict resolution logic when inserting a new task.
//    /// Applies edits to existing tasks (trim/split/delete) and inserts the new task.
//    /// </summary>
//    public class ConflictHandler
//    {
//        private readonly TaskRepository _repo;

//        public ConflictHandler(TaskRepository repo)
//        {
//            _repo = repo;
//        }

//        /// <summary>
//        /// Resolve overlapping tasks relative to the provided newTask and persist changes.
//        /// Scenarios handled:
//        /// - Fully overlapped existing task -> delete
//        /// - Existing task fully contains newTask -> split into two tasks
//        /// - Partial overlaps on either side -> trim start_time or end_time
//        /// Finally inserts the newTask.
//        /// </summary>
//        public void HandleConflictsAndInsert(TaskInterval newTask, List<TaskInterval> conflicts)
//        {
//            foreach (var task in conflicts)
//            {
//                if (task.StartTime >= newTask.StartTime && task.EndTime <= newTask.EndTime)
//                {
//                    // Fully overlapped task - delete
//                    _repo.DeleteTask(task.Id);
//                }
//                else if (task.StartTime < newTask.StartTime && task.EndTime > newTask.EndTime)
//                {
//                    // Split existing task into two parts
//                    _repo.UpdateTaskEndTime(task.Id, newTask.StartTime);

//                    var split = new TaskInterval
//                    {
//                        CaregiverId = task.CaregiverId,
//                        CaregiverName = task.CaregiverName,
//                        StartDate = task.StartDate,
//                        EndDate = task.EndDate,
//                        StartTime = newTask.EndTime,
//                        EndTime = task.EndTime
//                    };

//                    _repo.InsertTask(split);
//                }
//                else if (task.StartTime < newTask.StartTime && task.EndTime > newTask.StartTime && task.EndTime <= newTask.EndTime)
//                {
//                    // Trim the end time of the existing task
//                    _repo.UpdateTaskEndTime(task.Id, newTask.StartTime);
//                }
//                else if (task.StartTime >= newTask.StartTime && task.StartTime < newTask.EndTime && task.EndTime > newTask.EndTime)
//                {
//                    // Trim the start time of the existing task
//                    _repo.UpdateTaskStartTime(task.Id, newTask.EndTime);
//                }
//            }

//            // Insert the new task after resolving conflicts
//            _repo.InsertTask(newTask);
//        }

//    }
//}

using RecurrenceProblemSolution.Data;
using RecurrenceProblemSolution.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace RecurrenceProblemSolution.Services
{
    /// <summary>
    /// Handles conflict resolution logic when inserting a new task.
    /// Applies edits to existing tasks (trim/split/delete) and inserts the new task.
    /// </summary>
    public class ConflictHandler
    {
        private readonly TaskRepository _repo;

        public ConflictHandler(TaskRepository repo)
        {
            _repo = repo;
        }

        /// <summary>
        /// Resolve overlapping tasks relative to the provided newTask and persist changes.
        /// Scenarios handled:
        /// - Fully overlapped existing task -> delete
        /// - Existing task fully contains newTask -> split into two tasks
        /// - Partial overlaps on either side -> trim start_time or end_time
        /// Finally inserts the newTask.
        /// </summary>
        public void HandleConflictsAndInsert(TaskInterval newTask, List<TaskInterval> conflicts)
        {
            var total = Stopwatch.StartNew();
            Console.WriteLine($"[ConflictHandler] Starting conflict resolution for caregiver {newTask.CaregiverId}. Total conflicts: {conflicts.Count}");

            foreach (var task in conflicts)
            {
                var sw = Stopwatch.StartNew();

                if (task.StartTime >= newTask.StartTime && task.EndTime <= newTask.EndTime)
                {
                    // Fully overlapped task - delete
                    _repo.DeleteTask(task.Id);
                    sw.Stop();
                    //Console.WriteLine($"[ConflictHandler] Deleted task ID={task.Id} (Fully overlapped) in {sw.ElapsedMilliseconds} ms");
                }
                else if (task.StartTime < newTask.StartTime && task.EndTime > newTask.EndTime)
                {
                    // Split existing task into two parts
                    _repo.UpdateTaskEndTime(task.Id, newTask.StartTime);

                    var split = new TaskInterval
                    {
                        CaregiverId = task.CaregiverId,
                        CaregiverName = task.CaregiverName,
                        StartDate = task.StartDate,
                        EndDate = task.EndDate,
                        StartTime = newTask.EndTime,
                        EndTime = task.EndTime
                    };

                    _repo.InsertTask(split);

                    sw.Stop();
                    //Console.WriteLine($"[ConflictHandler] Split task ID={task.Id} into two in {sw.ElapsedMilliseconds} ms");
                }
                else if (task.StartTime < newTask.StartTime && task.EndTime > newTask.StartTime && task.EndTime <= newTask.EndTime)
                {
                    // Trim the end time of the existing task
                    _repo.UpdateTaskEndTime(task.Id, newTask.StartTime);
                    sw.Stop();
                    //Console.WriteLine($"[ConflictHandler] Trimmed END of task ID={task.Id} in {sw.ElapsedMilliseconds} ms");
                }
                else if (task.StartTime >= newTask.StartTime && task.StartTime < newTask.EndTime && task.EndTime > newTask.EndTime)
                {
                    // Trim the start time of the existing task
                    _repo.UpdateTaskStartTime(task.Id, newTask.EndTime);
                    sw.Stop();
                    //Console.WriteLine($"[ConflictHandler] Trimmed START of task ID={task.Id} in {sw.ElapsedMilliseconds} ms");
                }
            }

            var insertSw = Stopwatch.StartNew();
            _repo.InsertTask(newTask);
            insertSw.Stop();

            total.Stop();
            Console.WriteLine($"[ConflictHandler] Inserted new task in {insertSw.ElapsedMilliseconds} ms");
            Console.WriteLine($"[ConflictHandler] TOTAL conflict handling time: {total.ElapsedMilliseconds} ms");
        }
    }
}

