using Avalonia.Media;

namespace LogHistoryChart;

/// <summary>The colours a <see cref="HistoryChart"/> draws with.</summary>
/// <param name="Name">The theme's name.</param>
/// <param name="Background">Behind everything.</param>
/// <param name="Grid">The grid lines.</param>
/// <param name="Border">The plot's frame.</param>
/// <param name="Label">Axis labels.</param>
/// <param name="Text">The legend and readout.</param>
/// <param name="Lines">Colours for series that don't set their own, in order.</param>
public sealed record ChartTheme(string Name, Color Background, Color Grid, Color Border, Color Label, Color Text, IReadOnlyList<Color> Lines)
{
    /// <summary>Bright lines on near-black.</summary>
    public static ChartTheme Dark { get; } = Make("Dark", "#0B1219", "#1A2A38", "#2E4A5F", "#8FA3B8", "#E4EDF6", "#4CC9F0", "#4EF0A0", "#FFB347", "#F72585", "#B388EB", "#FFE66D");

    /// <summary>Deeper lines on white.</summary>
    public static ChartTheme Light { get; } = Make("Light", "#FFFFFF", "#E3EAF0", "#9DB2C4", "#526579", "#17222D", "#0B78B8", "#1E8A4C", "#C25E00", "#B3165F", "#6B45B0", "#8A6D00");

    /// <summary>A green phosphor screen.</summary>
    public static ChartTheme Green { get; } = Make("Green", "#030A04", "#0C2A12", "#1B5A28", "#3FA557", "#B6FFC5", "#39FF6A", "#B4FF39", "#39FFD0", "#1FA848");

    /// <summary>An amber phosphor screen.</summary>
    public static ChartTheme Amber { get; } = Make("Amber", "#0B0702", "#2E1E08", "#614012", "#B97F2A", "#FFE2AE", "#FFB000", "#FF7A1A", "#FFE066", "#B87800");

    /// <summary>Every built-in theme.</summary>
    public static IReadOnlyList<ChartTheme> All { get; } = [Dark, Light, Green, Amber];

    private static ChartTheme Make(string name, string back, string grid, string border, string label, string text, params string[] lines) =>
        new(name, Avalonia.Media.Color.Parse(back), Avalonia.Media.Color.Parse(grid), Avalonia.Media.Color.Parse(border),
            Avalonia.Media.Color.Parse(label), Avalonia.Media.Color.Parse(text), [.. lines.Select(Avalonia.Media.Color.Parse)]);

    /// <inheritdoc/>
    public override string ToString() => Name;
}
