using RecurrenceProblemSolution.Data;
using RecurrenceProblemSolution.Models;
using RecurrenceProblemSolution.Services;
using System;
using System.Diagnostics;
using System.Linq;
using static RecurrenceProblemSolution.Services.IntervalService;

// Simple console demo to explore tasks for a caregiver and insert a new task while
// resolving scheduling conflicts. This demo is intentionally minimal and intended
// to show usage of TaskRepository, IntervalService and ConflictHandler classes.
class Program
{
    public static Stopwatch t = new();

    static void Main()
    {
        //ComplexityEstimator ce = new ComplexityEstimator();
        //ce.Estimate();
        Console.Clear();
        var connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
        var repo = new TaskRepository(connString);
        var intervalService = new IntervalService(repo);
        var conflictHandler = new ConflictHandler(repo);

        //for (int i = 0; i < 1000; i++)
        //{
        //    var t = new TaskInterval
        //    {
        //        CaregiverId = 101,
        //        CaregiverName = "Ravi",
        //        CaretakerId = 400,
        //        CaretakerName = "Bulma",
        //        StartDate = new DateTime(2025, 10, 20),
        //        EndDate = new DateTime(2030, 10, 20),
        //        StartTime = new TimeSpan(8, 0, 0),
        //        EndTime = new TimeSpan(20, 0, 0),
        //        Title = $"ConflictTest-{i}"
        //    };
        //    repo.InsertTask(t);
        //}

        Console.WriteLine("Fetch tasks by:");
        Console.WriteLine("1. Caregiver ID");
        Console.Write("Select option (1): ");
        var option = Console.ReadLine()?.Trim();

        int caregiverId;

        if (option == "1")
        {
            Console.Write("Enter Caregiver ID: ");
            if (!int.TryParse(Console.ReadLine(), out caregiverId))
            {
                Console.WriteLine("Invalid ID. Exiting.");
                return;
            }
        }
        else
        {
            Console.WriteLine("Invalid option. Exiting.");
            return;
        }


        //t.Start();
        // Fetch tasks materialized by day for the provided range (example range used here)
        var tasks = repo.GetTasksMaterialized(new DateTime(2025, 10, 05), new DateTime(2029, 11, 05), caregiverId).ToList();

        //t.Stop();

        //Console.WriteLine($"\nTime taken to materialise the data: {t.Elapsed}");


        t.Reset();
        //Console.WriteLine("\nTasks found:");
        //foreach (var task in tasks)
        //{
        //    Console.WriteLine($"ID: {task.Id}, Caregiver: {task.CaregiverName}, Date: {task.StartDate:yyyy-MM-dd} to {task.EndDate:yyyy-MM-dd}, Time: {task.StartTime} to {task.EndTime}");
        //}

        // Optionally, proceed to insert new task as before
        Console.WriteLine("\nDo you want to insert a new task? (yes/no)");
        var insertInput = Console.ReadLine()?.Trim().ToLower();
        if (insertInput != "yes" && insertInput != "y") return;

        //var newTask = new TaskInterval
        //{
        //    CaregiverId = caregiverId,
        //    StartDate = new DateTime(2025, 10, 20),
        //    EndDate = new DateTime(2030, 10, 20),
        //    StartTime = TimeSpan.FromHours(8),
        //    EndTime = TimeSpan.FromHours(20)
        //};

        //var conflicts = intervalService.GetTimeConflicts(newTask);

        //if (!conflicts.Any())
        //{
        //    repo.InsertTask(newTask);
        //    Console.WriteLine("No conflicts. Task inserted.");
        //    return;
        //}

        //Console.WriteLine("Conflicts found:");
        //foreach (var c in conflicts)
        //{
        //    Console.WriteLine($"ID: {c.Id}, Date: {c.StartDate:yyyy-MM-dd} to {c.EndDate:yyyy-MM-dd}, Time: {c.StartTime} to {c.EndTime}");
        //}

        //Console.WriteLine("Accept conflicts and update existing tasks? (yes/no)");
        //var input = Console.ReadLine()?.Trim().ToLower();
        //if (input == "yes" || input == "y")
        //{
        //    conflictHandler.HandleConflictsAndInsert(newTask, conflicts);
        //    Console.WriteLine("Conflicts handled and new task inserted.");
        //}
        //else
        //{
        //    Console.WriteLine("Operation canceled.");
        //}

        // Create the new task
        var newTask = new TaskInterval
        {
            CaregiverId = 101,
            CaregiverName = "Ravi",
            StartDate = new DateTime(2025, 1, 1),
            EndDate = new DateTime(2035, 1, 1),
            StartTime = new TimeSpan(17, 30, 0),
            EndTime = new TimeSpan(18, 30, 0),
            CaretakerId = 10,
            CaretakerName = "Overlap-Test",
            //TaskTitle = "Conflict-Test",
            LocationId = 101,
            ShiftType = "Morning",
            TaskType = "Feeding",
            RoomId = 5,
            Zone = "A1"
        };


        // Define which conflict factors are active
        var rules = new List<ConflictRule>
{
    new() { PropertyName = "CaretakerId", Enabled = true },
    new() { PropertyName = "LocationId", Enabled = false },
    new() { PropertyName = "ShiftType", Enabled = false },
    new() { PropertyName = "TaskType", Enabled = false },
    new() { PropertyName = "RoomId", Enabled = false },
    new() { PropertyName = "Zone", Enabled = false }
};




        // Show active rules
        Console.WriteLine("\nActive Conflict Rules:");
        foreach (var rule in rules.Where(r => r.Enabled))
            Console.WriteLine($" - {rule.PropertyName}");

        // Detect multi-factor conflicts
        var conflicts = intervalService.GetMultiFactorConflicts(newTask, rules);

        if (!conflicts.Any())
        {
            repo.InsertTask(newTask);
            Console.WriteLine("No conflicts found. Task inserted.");
            return;
        }

        Console.WriteLine($"Conflicts found: {conflicts.Count}");
        //foreach (var c in conflicts)
        //{
        //    Console.WriteLine(
        //        $"ID: {c.Id}, " +
        //        $"Caregiver: {c.CaregiverName} (ID: {c.CaregiverId}), " +
        //        $"Caretaker: (ID: {c.CaretakerId}), " +
        //        $"Date: {c.StartDate:yyyy-MM-dd}–{c.EndDate:yyyy-MM-dd}, " +
        //        $"Time: {c.StartTime:hh\\:mm\\:ss}–{c.EndTime:hh\\:mm\\:ss}"
        //    );
        //}


        Console.WriteLine("\nAccept conflicts and update existing tasks? (yes/no)");
        var input = Console.ReadLine()?.Trim().ToLower();
        if (input == "yes" || input == "y")
        {
            conflictHandler.HandleConflictsAndInsert(newTask, conflicts);
            Console.WriteLine("Conflicts handled and new task inserted.");
        }
        else
        {
            Console.WriteLine("Operation canceled.");
        }

    }
}
