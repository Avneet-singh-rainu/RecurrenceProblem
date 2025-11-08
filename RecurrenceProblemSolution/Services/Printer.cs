using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RecurrenceProblemSolution.Services
{
    public static class Printer
    {
        public static void PrintWarning(string message)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"WARNING: {message}");
            Console.ResetColor();
        }
        /// <summary>
        /// Prints step completion with time.
        /// </summary>
        public static void PrintStepCompleted(string stepNum, string description, long elapsedMs, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine($"{stepNum} completed in {elapsedMs}ms - {description}");
            Console.ResetColor();
        }
        /// <summary>
        /// Prints a colored header.
        /// </summary>
        public static void PrintHeader(string message, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        /// <summary>
        /// Prints step information with color.
        /// </summary>
        public static void PrintStepInfo(string stepName, string details, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine($"  {stepName}: {details}");
            Console.ResetColor();
        }
    }
}
