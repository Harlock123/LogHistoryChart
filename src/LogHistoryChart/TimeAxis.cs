namespace LogHistoryChart;

/// <summary>How the time axis spaces out the past.</summary>
public enum TimeScale
{
    /// <summary>Recent time gets the most room; older time is squeezed together towards the left.</summary>
    Logarithmic,
    /// <summary>Every second is the same width.</summary>
    Linear,
}

/// <summary>
/// Turns an age (seconds before now) into a fraction of the chart's width, measured from the right edge: 0 is now,
/// 1 is the oldest time shown. The logarithmic scale is log(1 + age / knee), which is close to linear while the age
/// is well under the knee, and compresses more and more beyond it.
/// </summary>
internal readonly struct TimeAxis(TimeScale scale, double span, double knee)
{
    private static readonly (double Age, string Label)[] Steps =
    [
        (1, "1s"), (2, "2s"), (5, "5s"), (10, "10s"), (15, "15s"), (30, "30s"),
        (60, "1m"), (120, "2m"), (300, "5m"), (600, "10m"), (900, "15m"), (1800, "30m"),
        (3600, "1h"), (7200, "2h"), (10800, "3h"), (21600, "6h"), (43200, "12h"),
        (86400, "1d"), (172800, "2d"), (604800, "7d"), (1209600, "14d"), (2592000, "30d"),
        (7776000, "90d"), (15552000, "180d"), (31536000, "1y"),
    ];

    private readonly double _span = Math.Max(span, 0.001);
    private readonly double _knee = Math.Max(knee, 0.001);

    public double Fraction(double age)
    {
        if (scale == TimeScale.Linear) return age / _span;
        var whole = Math.Log(1 + _span / _knee);
        // Ahead of now (a delayed display holds samples it has yet to reach) carry on at the slope the axis has at 0.
        return age < 0 ? age / _knee / whole : Math.Log(1 + age / _knee) / whole;
    }

    public double Age(double fraction)
    {
        if (scale == TimeScale.Linear) return fraction * _span;
        var whole = Math.Log(1 + _span / _knee);
        return fraction < 0 ? fraction * whole * _knee : _knee * (Math.Exp(fraction * whole) - 1);
    }

    /// <summary>Round ages to mark, at least <paramref name="spacing"/> (a fraction of the width) apart.</summary>
    public List<(double Age, string Label)> Ticks(double spacing)
    {
        var ticks = new List<(double, string)>();
        if (scale == TimeScale.Linear)
        {
            foreach (var (step, _) in Steps)
            {
                if (step / _span < spacing) continue;
                for (var age = step; age < _span; age += step) ticks.Add((age, Describe(age)));
                break;
            }
            return ticks;
        }
        var last = 0.0;
        foreach (var (age, label) in Steps)
        {
            if (age >= _span) break;
            var at = Fraction(age);
            if (at - last < spacing) continue;
            ticks.Add((age, label));
            last = at;
        }
        return ticks;
    }

    /// <summary>An age in its two largest units: 45s, 2m 30s, 3h 5m.</summary>
    public static string Describe(double seconds)
    {
        var s = (long)Math.Round(Math.Max(0, seconds));
        (long, string)[] parts = [(s / 86400, "d"), (s / 3600 % 24, "h"), (s / 60 % 60, "m"), (s % 60, "s")];
        var first = Array.FindIndex(parts, p => p.Item1 > 0);
        if (first < 0) return "0s";
        return string.Join(' ', parts.Skip(first).Take(2).Where(p => p.Item1 > 0).Select(p => p.Item1 + p.Item2));
    }
}
