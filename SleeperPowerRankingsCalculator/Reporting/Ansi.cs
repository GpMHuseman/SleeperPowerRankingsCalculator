namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Minimal ANSI styling. Colour is dropped automatically when output is redirected
/// to a file or pipe, and when the NO_COLOR convention is set.
/// </summary>
internal static class Ansi
{
    private const char Escape = (char)27;

    /// <summary>Control Sequence Introducer, the prefix on every code below.</summary>
    private static readonly string Csi = $"{Escape}[";

    internal static bool Enabled { get; } =
        !Console.IsOutputRedirected
        && Environment.GetEnvironmentVariable("NO_COLOR") is null;

    internal static readonly string Reset = Csi + "0m";
    internal static readonly string Bold = Csi + "1m";
    internal static readonly string Dim = Csi + "2m";
    internal static readonly string Red = Csi + "31m";
    internal static readonly string Green = Csi + "32m";
    internal static readonly string Yellow = Csi + "33m";
    internal static readonly string Cyan = Csi + "36m";
    internal static readonly string White = Csi + "97m";

    internal static string Style(string text, params string[] codes) =>
        Enabled ? $"{string.Concat(codes)}{text}{Reset}" : text;

    /// <summary>
    /// Pads to a visible width, ignoring any escape sequences the text already carries.
    /// Plain <see cref="string.PadRight(int)"/> would count those invisible characters.
    /// </summary>
    internal static string Pad(string text, int width, bool alignRight = false)
    {
        var padding = Math.Max(0, width - VisibleLength(text));
        return alignRight ? new string(' ', padding) + text : text + new string(' ', padding);
    }

    internal static int VisibleLength(string text)
    {
        var length = 0;
        var inEscape = false;

        foreach (var c in text)
        {
            if (inEscape)
            {
                // A CSI sequence runs until its final letter.
                if (char.IsLetter(c))
                {
                    inEscape = false;
                }
            }
            else if (c == Escape)
            {
                inEscape = true;
            }
            else
            {
                length++;
            }
        }

        return length;
    }

    /// <summary>Shortens over-long text with an ellipsis so table columns stay aligned.</summary>
    internal static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, Math.Max(0, maxLength - 1)), "…");
}
