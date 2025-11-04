using System;
using System.Collections.Generic;

// Quick calculation for ravi's schedule occurrences

public class RecurrenceCalculator
{
    public static void Main()
    {
        Console.WriteLine("=== Calculating Ravi's Schedule Occurrences ===");
        
        // Pattern 1: 2025-01-01 to 2025-01-10, rule "2 1 0" (daily)
        var pattern1Start = new DateTime(2025, 1, 1);
        var pattern1End = new DateTime(2025, 1, 10);
        var pattern1Occurrences = MaterializeDaily(pattern1Start, pattern1End);
        
        Console.WriteLine($"Pattern 1 (Daily from {pattern1Start:yyyy-MM-dd} to {pattern1End:yyyy-MM-dd}):");
        Console.WriteLine($"  Occurrences: {pattern1Occurrences.Count}");
        foreach (var date in pattern1Occurrences)
        {
            Console.WriteLine($"    - {date:yyyy-MM-dd} ({date.DayOfWeek})");
        }
        
        // Pattern 2: 2025-01-11 to 2029-12-31, rule "2 2 0" (every 2 days)
        var pattern2Start = new DateTime(2025, 1, 11);
        var pattern2End = new DateTime(2029, 12, 31);
        var pattern2Occurrences = MaterializeEveryNDays(pattern2Start, pattern2End, 2);
        
        Console.WriteLine($"\nPattern 2 (Every 2 days from {pattern2Start:yyyy-MM-dd} to {pattern2End:yyyy-MM-dd}):");
        Console.WriteLine($"  Occurrences: {pattern2Occurrences.Count}");
        Console.WriteLine($"  First 10 occurrences:");
        for (int i = 0; i < Math.Min(10, pattern2Occurrences.Count); i++)
        {
            Console.WriteLine($"    - {pattern2Occurrences[i]:yyyy-MM-dd} ({pattern2Occurrences[i].DayOfWeek})");
        }
        
        if (pattern2Occurrences.Count > 10)
        {
            Console.WriteLine($"    ... and {pattern2Occurrences.Count - 10} more occurrences");
        }
        
        var totalOccurrences = pattern1Occurrences.Count + pattern2Occurrences.Count;
        Console.WriteLine($"\n=== TOTAL OCCURRENCES FOR RAVI: {totalOccurrences} ===");
        
        // Show current date context
        var today = new DateTime(2025, 11, 3);
        var futureOccurrences = 0;
        var pastOccurrences = 0;
        
        foreach (var date in pattern1Occurrences)
        {
            if (date >= today) futureOccurrences++;
            else pastOccurrences++;
        }
        
        foreach (var date in pattern2Occurrences)
        {
            if (date >= today) futureOccurrences++;
            else pastOccurrences++;
        }
        
        Console.WriteLine($"\nAs of {today:yyyy-MM-dd}:");
        Console.WriteLine($"  Past occurrences: {pastOccurrences}");
        Console.WriteLine($"  Future occurrences: {futureOccurrences}");
    }
    
    static List<DateTime> MaterializeDaily(DateTime start, DateTime end)
    {
        var dates = new List<DateTime>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            dates.Add(date);
        }
        return dates;
    }
    
    static List<DateTime> MaterializeEveryNDays(DateTime start, DateTime end, int interval)
    {
        var dates = new List<DateTime>();
        for (var date = start; date <= end; date = date.AddDays(interval))
        {
            dates.Add(date);
        }
        return dates;
    }
}