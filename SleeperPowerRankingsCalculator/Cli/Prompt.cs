using SleeperPowerRankings.Reporting;

namespace SleeperPowerRankings.Cli;

/// <summary>Console prompts that re-ask on bad input instead of crashing.</summary>
internal static class Prompt
{
    /// <summary>Asks for text, returning <paramref name="defaultValue"/> when the user just presses Enter.</summary>
    internal static string Text(string question, string? defaultValue = null)
    {
        while (true)
        {
            Write(question, defaultValue);
            var input = Console.ReadLine()?.Trim();

            if (!string.IsNullOrEmpty(input))
            {
                return input;
            }

            if (defaultValue is not null)
            {
                return defaultValue;
            }

            Error("A value is required.");
        }
    }

    /// <summary>Asks for a whole number inside <paramref name="min"/>..<paramref name="max"/>.</summary>
    internal static int Integer(string question, int min, int max, int? defaultValue = null)
    {
        while (true)
        {
            Write(question, defaultValue?.ToString());
            var input = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(input) && defaultValue is { } fallback)
            {
                return fallback;
            }

            if (!int.TryParse(input, out var value))
            {
                Error("Enter a number.");
                continue;
            }

            if (value < min || value > max)
            {
                Error($"Enter a number between {min} and {max}.");
                continue;
            }

            return value;
        }
    }

    internal static bool Confirm(string question, bool defaultValue)
    {
        while (true)
        {
            Write(question, defaultValue ? "Y/n" : "y/N");
            var input = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(input))
            {
                return defaultValue;
            }

            switch (input.ToLowerInvariant())
            {
                case "y" or "yes":
                    return true;
                case "n" or "no":
                    return false;
                default:
                    Error("Enter y or n.");
                    break;
            }
        }
    }

    private static void Write(string question, string? defaultValue)
    {
        Console.Write(Ansi.Style("? ", Ansi.Cyan, Ansi.Bold));
        Console.Write(question);

        if (defaultValue is not null)
        {
            Console.Write(Ansi.Style($" [{defaultValue}]", Ansi.Dim));
        }

        Console.Write(": ");
    }

    private static void Error(string message) =>
        Console.WriteLine(Ansi.Style($"  {message}", Ansi.Red));
}
