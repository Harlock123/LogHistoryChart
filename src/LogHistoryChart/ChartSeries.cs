using System.Diagnostics;
using Avalonia.Media;

namespace LogHistoryChart;

/// <summary>The time every series and chart shares: seconds since the program first used one, never running backwards.</summary>
internal static class ChartClock
{
    private static readonly long Origin = Stopwatch.GetTimestamp();
    private static readonly DateTimeOffset OriginTime = DateTimeOffset.UtcNow;
    public static double Now => Stopwatch.GetElapsedTime(Origin).TotalSeconds;
    public static double At(DateTimeOffset time) => (time - OriginTime).TotalSeconds;
}

/// <summary>One line on a <see cref="HistoryChart"/>. Values can be added from any thread.</summary>
public sealed class ChartSeries
{
    private readonly History _history = new();
    private readonly Lock _lock = new();

    /// <summary>The name shown in the legend and the readout.</summary>
    public string Name { get; set; } = "";

    /// <summary>The line's colour, or null to take the next from the chart's theme.</summary>
    public Color? Color { get; set; }

    /// <summary>Whether the line is drawn. A hidden series still records.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>The line's width.</summary>
    public double StrokeThickness { get; set; } = 1.6;

    /// <summary>Adds a value, timed now. NaN or infinity leaves a gap.</summary>
    /// <param name="value">The value.</param>
    public void Add(double value)
    {
        lock (_lock) _history.Add(ChartClock.Now, value);
    }

    /// <summary>Adds a value with its own time, for loading past data. Values must be added oldest first.</summary>
    /// <param name="time">When the value was measured.</param>
    /// <param name="value">The value.</param>
    /// <returns>False when the time is not later than the last value's; the value is then ignored.</returns>
    public bool Add(DateTimeOffset time, double value) => AddAt(ChartClock.At(time), value);

    /// <summary>Breaks the line: the next value starts a new one instead of joining to the last.</summary>
    public void AddGap()
    {
        lock (_lock) _history.MarkGap();
    }

    /// <summary>Forgets every value.</summary>
    public void Clear()
    {
        lock (_lock) _history.Clear();
    }

    internal bool AddAt(double seconds, double value)
    {
        lock (_lock) return _history.Add(seconds, value);
    }

    internal double Oldest
    {
        get { lock (_lock) return _history.Oldest; }
    }

    internal void CopyTo(List<Bucket> into, double since)
    {
        lock (_lock) _history.CopyTo(into, since);
    }
}
