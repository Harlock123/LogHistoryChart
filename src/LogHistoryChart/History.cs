namespace LogHistoryChart;

/// <summary>One sample, or several neighbouring ones merged: when they ran from and to, and their least, most and mean.</summary>
internal readonly record struct Bucket(double Start, double End, double Min, double Max, double Mean, long Count, bool GapBefore)
{
    public double Time => (Start + End) / 2;

    public static Bucket Merge(in Bucket a, in Bucket b)
    {
        var n = a.Count + b.Count;
        return new Bucket(a.Start, b.End, Math.Min(a.Min, b.Min), Math.Max(a.Max, b.Max),
            a.Mean + (b.Mean - a.Mean) * b.Count / n, n, a.GapBefore);
    }
}

/// <summary>
/// A series' past, in bounded memory. The newest samples are kept as they came. When a tier is full its two oldest
/// buckets are merged into one and passed to the next, so detail falls off in proportion to age, which is just what a
/// logarithmic axis shows. The least and most survive every merge, so a spike never disappears.
/// </summary>
internal sealed class History
{
    internal const int TierSize = 512;
    internal const int MaxTiers = 24;

    private sealed class Ring
    {
        private readonly Bucket[] _items = new Bucket[TierSize];
        private int _head;
        public int Count { get; private set; }
        public Bucket this[int i] => _items[(_head + i) % TierSize];
        public void Push(in Bucket b) => _items[(_head + Count++) % TierSize] = b;
        public Bucket Pop()
        {
            var b = _items[_head];
            _head = (_head + 1) % TierSize;
            Count--;
            return b;
        }
    }

    private readonly List<Ring> _tiers = [];
    private bool _gap;

    public double Newest { get; private set; } = double.NegativeInfinity;

    public int BucketCount => _tiers.Sum(t => t.Count);

    /// <summary>Adds a sample. False, and nothing kept, when it is not newer than the last one.</summary>
    public bool Add(double time, double value)
    {
        if (!(time > Newest)) return false;
        if (!double.IsFinite(value)) { _gap = true; return true; }
        Newest = time;
        Push(0, new Bucket(time, time, value, value, value, 1, _gap));
        _gap = false;
        return true;
    }

    public void MarkGap() => _gap = true;

    public void Clear()
    {
        _tiers.Clear();
        _gap = false;
        Newest = double.NegativeInfinity;
    }

    private void Push(int level, in Bucket bucket)
    {
        if (level == MaxTiers) return; // Older than anything can show: let it go.
        if (level == _tiers.Count) _tiers.Add(new Ring());
        var tier = _tiers[level];
        if (tier.Count == TierSize)
        {
            var a = tier.Pop();
            var b = tier[0];
            if (!GapShows(a, b))
            {
                tier.Pop();
                a = Bucket.Merge(a, b);
            }
            Push(level + 1, a);
        }
        // The gap may lie between this bucket and the one passed down before it, so look there too.
        var closed = level > 0 && tier.Count > 0 && bucket.GapBefore && !GapShows(tier[tier.Count - 1], bucket);
        tier.Push(closed ? bucket with { GapBefore = false } : bucket);
    }

    /// <summary>Whether there is a gap between two neighbours that is wide enough to see at its age.</summary>
    private bool GapShows(in Bucket a, in Bucket b) => b.GapBefore && b.Start - a.End > (Newest - a.Start) * 2 / TierSize;

    /// <summary>Copies the buckets from <paramref name="since"/> on, oldest first, with one before it to draw in from.</summary>
    public void CopyTo(List<Bucket> into, double since)
    {
        into.Clear();
        Bucket? before = null;
        for (var level = _tiers.Count - 1; level >= 0; level--)
        {
            var tier = _tiers[level];
            for (var i = 0; i < tier.Count; i++)
            {
                var b = tier[i];
                if (b.End < since) { before = b; continue; }
                if (before is { } p) { into.Add(p); before = null; }
                into.Add(b);
            }
        }
        if (into.Count == 0 && before is { } only) into.Add(only);
    }

    public double Oldest => _tiers.Count == 0 ? double.NaN : _tiers[^1][0].Start;
}
