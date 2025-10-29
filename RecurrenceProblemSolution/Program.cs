using IntervalTree;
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
    // Create the new task
    static TaskInterval newTask = new TaskInterval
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
    static List<ConflictRule> rules = new List<ConflictRule>
{
    new() { PropertyName = "CaretakerId", Enabled = true },
    new() { PropertyName = "LocationId", Enabled = false },
    new() { PropertyName = "ShiftType", Enabled = false },
    new() { PropertyName = "TaskType", Enabled = false },
    new() { PropertyName = "RoomId", Enabled = false },
    new() { PropertyName = "Zone", Enabled = false }
};

    public static int CaregiverId;
    public static int CaretakerId = newTask.CaretakerId;
    private readonly IntervalService _intervalService;
    public static IntervalTree<DateTime, TaskInterval> CaregiverIntervalTree  = new();
    public static IntervalTree<DateTime, TaskInterval> CaretakerIntervalTree = new();

    public Program(IntervalService intervalService)
    {
        _intervalService = intervalService;
    }

    static void Main()
    {
        //ComplexityEstimator ce = new ComplexityEstimator();
        //ce.Estimate();
        Console.Clear();
        var connString = "Host=localhost;Username=postgres;Password=Ninjah2r@123;Database=Test";
        var repo = new TaskRepository(connString);
        var intervalService = new IntervalService(repo);
        var conflictHandler = new ConflictHandler(repo);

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

        CaregiverId = caregiverId;
        var program = new Program(intervalService);
        program.GenerateIntervalTree();


        var tasks = repo.GetTasksMaterialized(newTask.StartDate, newTask.EndDate, caregiverId).ToList();


        t.Reset();
        Console.WriteLine("\nDo you want to insert a new task? (yes/no)");
        var insertInput = Console.ReadLine()?.Trim().ToLower();
        if (insertInput != "yes" && insertInput != "y") return;

 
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

    private void GenerateIntervalTree()
    {

        Stopwatch sw = Stopwatch.StartNew();
        sw.Start();
        // 1️ Load caregiver tasks
        CaregiverIntervalTree = _intervalService.LoadTasksIntoIntervalTree(newTask.CaregiverId);
        sw.Stop();
        Console.WriteLine($"[ConflictCheck] Caregiver tree load: {sw.ElapsedMilliseconds} ms");

        // 2️ Load caretaker tasks
        sw.Restart();
        CaretakerIntervalTree = _intervalService.LoadTasksIntoIntervalTreeByCaretaker(newTask.CaretakerId);
        Console.WriteLine($"[ConflictCheck] Caretaker tree load: {sw.ElapsedMilliseconds} ms");
    }
}
