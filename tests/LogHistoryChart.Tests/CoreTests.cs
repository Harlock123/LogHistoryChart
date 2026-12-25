using System.Reflection;

namespace LogHistoryChart.Tests;

public class CoreTests
{
    [Theory]
    [InlineData(TimeScale.Logarithmic)]
    [InlineData(TimeScale.Linear)]
    public void Axis_runs_from_now_to_span_and_back(TimeScale scale)
    {
        var axis = new TimeAxis(scale, 3600, 10);
        Assert.Equal(0, axis.Fraction(0), 9);
        Assert.Equal(1, axis.Fraction(3600), 9);
        var last = double.NegativeInfinity;
        for (var age = -5.0; age <= 3600; age += 0.5)
        {
            var f = axis.Fraction(age);
            Assert.True(f > last);
            Assert.Equal(age, axis.Age(f), 6);
            last = f;
        }
    }

    [Fact]
    public void Older_time_gets_less_room()
    {
        var axis = new TimeAxis(TimeScale.Logarithmic, 3600, 10);
        double Width(double age) => axis.Fraction(age + 1) - axis.Fraction(age);
        Assert.True(Width(0) > 5 * Width(60));
        Assert.True(Width(60) > 20 * Width(1800));
    }

    [Fact]
    public void Ticks_keep_their_distance()
    {
        foreach (var scale in Enum.GetValues<TimeScale>())
            foreach (var span in new[] { 5.0, 60, 3600, 86400 * 30 })
            {
                var axis = new TimeAxis(scale, span, 10);
                var at = axis.Ticks(0.05).Select(t => axis.Fraction(t.Age)).ToList();
                Assert.NotEmpty(at);
                for (var i = 1; i < at.Count; i++) Assert.True(at[i] - at[i - 1] >= 0.05 - 1e-9);
            }
    }

    private static List<Bucket> All(History h)
    {
        var list = new List<Bucket>();
        h.CopyTo(list, double.NegativeInfinity);
        return list;
    }

    [Fact]
    public void A_million_values_stay_small_and_lose_no_spike_or_total()
    {
        var h = new History();
        const int n = 1_000_000;
        double sum = 0;
        for (var i = 0; i < n; i++)
        {
            var v = i == 1234 ? 999 : i % 10;
            sum += v;
            Assert.True(h.Add(i, v));
        }
        var all = All(h);
        Assert.True(all.Count < 8000, $"{all.Count} buckets");
        Assert.Equal(n, all.Sum(b => b.Count));
        Assert.Equal(999, all.Max(b => b.Max));
        Assert.Equal(sum, all.Sum(b => b.Mean * b.Count), sum * 1e-9);
        for (var i = 1; i < all.Count; i++) Assert.True(all[i].Start > all[i - 1].End);
        // Detail falls off with age and no faster: every bucket is a small part of its own age.
        Assert.All(all, b => Assert.True(b.End - b.Start <= 2.1 / History.TierSize * (n - b.Start)));
    }

    [Fact]
    public void Gaps_survive_until_too_small_to_see()
    {
        var h = new History();
        for (var i = 0; i < 1000; i++) h.Add(i, 1);
        h.Add(1000, double.NaN);
        for (var i = 1100; i < 5000; i++) h.Add(i, 1);
        Assert.Single(All(h), b => b.GapBefore);
        for (var i = 5000; i < 200_000; i++) h.Add(i, 1);
        Assert.DoesNotContain(All(h), b => b.GapBefore);
    }

    [Fact]
    public void A_gap_before_every_value_still_keeps_the_history()
    {
        var h = new History();
        for (var i = 0; i < 200_000; i++) { h.MarkGap(); h.Add(i, i); }
        var all = All(h);
        Assert.True(all.Count < 8000);
        Assert.Equal(200_000, all.Sum(b => b.Count));
    }

    [Fact]
    public void Late_values_are_refused()
    {
        var h = new History();
        Assert.True(h.Add(5, 1));
        Assert.False(h.Add(5, 2));
        Assert.False(h.Add(4, 2));
        Assert.Single(All(h));
    }

    [Fact]
    public async Task Values_can_come_from_many_threads()
    {
        var s = new ChartSeries();
        var copy = new List<Bucket>();
        var writers = Enumerable.Range(0, 4).Select(_ => Task.Run(() => { for (var i = 0; i < 20_000; i++) s.Add(i); })).ToArray();
        while (!writers.All(w => w.IsCompleted)) { s.CopyTo(copy, double.NegativeInfinity); await Task.Delay(1, TestContext.Current.CancellationToken); }
        await Task.WhenAll(writers);
        s.CopyTo(copy, double.NegativeInfinity);
        for (var i = 1; i < copy.Count; i++) Assert.True(copy[i].Start > copy[i - 1].End);
    }

    [Fact]
    public void Thinning_keeps_every_value_and_steady_groups()
    {
        var h = new History();
        for (var i = 1; i <= 100_000; i++) h.Add(i * 0.1, i == 50_000 ? 500 : i % 7);
        var axis = new TimeAxis(TimeScale.Logarithmic, 10_000, 10);
        List<Bucket> At(double now)
        {
            var all = All(h);
            HistoryChart.Thin(all, axis, now, 1000);
            return all;
        }
        var first = At(10_000);
        Assert.InRange(first.Count, 200, 1100);
        Assert.Equal(100_000, first.Sum(b => b.Count));
        Assert.Equal(500, first.Max(b => b.Max));
        // A frame later nearly every point is the same one, only further left.
        var next = At(10_000.033);
        Assert.True(next.Intersect(first).Count() > first.Count * 0.97);
    }

    [Fact]
    public void Numbers_are_short_and_zero_has_no_sign()
    {
        Assert.Equal("0", HistoryChart.Short(-0.0));
        Assert.Equal("20M", HistoryChart.Short(2e7));
        Assert.Equal("100", HistoryChart.Short(100));
    }

    /// <summary>
    /// A shared AvaloniaObject belongs to the thread that first touches its class, and drawing with it then throws on
    /// the window's own thread. Values may be added from any thread, so nothing shared may be one.
    /// </summary>
    [Fact]
    public void Nothing_shared_belongs_to_a_thread()
    {
        var owned = typeof(HistoryChart).Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(f => !f.IsLiteral && !f.DeclaringType!.ContainsGenericParameters && f.GetValue(null) is Avalonia.AvaloniaObject)
            .Select(f => $"{f.DeclaringType!.Name}.{f.Name}");
        Assert.Empty(owned);
    }
}
