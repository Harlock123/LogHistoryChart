using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Metadata;
using Avalonia.Threading;

namespace LogHistoryChart;

/// <summary>
/// A live line chart. Now is at the right edge and the lines slide left; on the logarithmic time axis they are squeezed
/// together as they age, so one chart shows both the last few seconds in detail and the last hours in outline.
/// </summary>
public class HistoryChart : Control
{
    /// <summary>Defines <see cref="TimeScale"/>.</summary>
    public static readonly StyledProperty<TimeScale> TimeScaleProperty = AvaloniaProperty.Register<HistoryChart, TimeScale>(nameof(TimeScale));
    /// <summary>Defines <see cref="Span"/>.</summary>
    public static readonly StyledProperty<TimeSpan> SpanProperty = AvaloniaProperty.Register<HistoryChart, TimeSpan>(nameof(Span), TimeSpan.FromHours(1), validate: v => v > TimeSpan.Zero);
    /// <summary>Defines <see cref="RecentWindow"/>.</summary>
    public static readonly StyledProperty<TimeSpan> RecentWindowProperty = AvaloniaProperty.Register<HistoryChart, TimeSpan>(nameof(RecentWindow), TimeSpan.FromSeconds(10), validate: v => v > TimeSpan.Zero);
    /// <summary>Defines <see cref="FitToHistory"/>.</summary>
    public static readonly StyledProperty<bool> FitToHistoryProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(FitToHistory));
    /// <summary>Defines <see cref="DisplayDelay"/>.</summary>
    public static readonly StyledProperty<TimeSpan> DisplayDelayProperty = AvaloniaProperty.Register<HistoryChart, TimeSpan>(nameof(DisplayDelay), validate: v => v >= TimeSpan.Zero);
    /// <summary>Defines <see cref="Minimum"/>.</summary>
    public static readonly StyledProperty<double> MinimumProperty = AvaloniaProperty.Register<HistoryChart, double>(nameof(Minimum));
    /// <summary>Defines <see cref="Maximum"/>.</summary>
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<HistoryChart, double>(nameof(Maximum), double.NaN);
    /// <summary>Defines <see cref="Unit"/>.</summary>
    public static readonly StyledProperty<string> UnitProperty = AvaloniaProperty.Register<HistoryChart, string>(nameof(Unit), "");
    /// <summary>Defines <see cref="ChartTheme"/>.</summary>
    public static readonly StyledProperty<ChartTheme> ChartThemeProperty = AvaloniaProperty.Register<HistoryChart, ChartTheme>(nameof(ChartTheme), LogHistoryChart.ChartTheme.Dark);
    /// <summary>Defines <see cref="IsPaused"/>.</summary>
    public static readonly StyledProperty<bool> IsPausedProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(IsPaused));
    /// <summary>Defines <see cref="ShowFill"/>.</summary>
    public static readonly StyledProperty<bool> ShowFillProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowFill), true);
    /// <summary>Defines <see cref="ShowRange"/>.</summary>
    public static readonly StyledProperty<bool> ShowRangeProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowRange), true);
    /// <summary>Defines <see cref="ShowGlow"/>.</summary>
    public static readonly StyledProperty<bool> ShowGlowProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowGlow));
    /// <summary>Defines <see cref="ShowGrid"/>.</summary>
    public static readonly StyledProperty<bool> ShowGridProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowGrid), true);
    /// <summary>Defines <see cref="ShowLabels"/>.</summary>
    public static readonly StyledProperty<bool> ShowLabelsProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowLabels), true);
    /// <summary>Defines <see cref="ShowLegend"/>.</summary>
    public static readonly StyledProperty<bool> ShowLegendProperty = AvaloniaProperty.Register<HistoryChart, bool>(nameof(ShowLegend), true);
    /// <summary>Defines <see cref="FrameRate"/>.</summary>
    public static readonly StyledProperty<int> FrameRateProperty = AvaloniaProperty.Register<HistoryChart, int>(nameof(FrameRate), 30, validate: v => v is >= 1 and <= 240);

    // Immutable, so no thread owns it: the class may first be touched on a thread other than the window's.
    private static readonly ImmutableDashStyle CursorDash = new([3, 3], 0);

    private readonly List<Bucket> _buckets = [];
    private readonly List<Point> _line = [], _top = [], _bottom = [];
    private DispatcherTimer? _timer;
    private Point? _pointer;
    private double _pausedAt = double.NaN;
    private double _low = double.NaN, _high = double.NaN;

    static HistoryChart()
    {
        AffectsRender<HistoryChart>(TimeScaleProperty, SpanProperty, RecentWindowProperty, FitToHistoryProperty, DisplayDelayProperty,
            MinimumProperty, MaximumProperty, UnitProperty, ChartThemeProperty, IsPausedProperty, ShowFillProperty, ShowRangeProperty,
            ShowGlowProperty, ShowGridProperty, ShowLabelsProperty, ShowLegendProperty);
        ClipToBoundsProperty.OverrideDefaultValue<HistoryChart>(true);
    }

    /// <summary>Makes an empty chart.</summary>
    public HistoryChart() => Series.CollectionChanged += (_, _) => InvalidateVisual();

    /// <summary>The lines, drawn in order.</summary>
    [Content]
    public AvaloniaList<ChartSeries> Series { get; } = [];

    /// <summary>Logarithmic (the default) or linear time.</summary>
    public TimeScale TimeScale { get => GetValue(TimeScaleProperty); set => SetValue(TimeScaleProperty, value); }

    /// <summary>How far back the left edge is. One hour unless set.</summary>
    public TimeSpan Span { get => GetValue(SpanProperty); set => SetValue(SpanProperty, value); }

    /// <summary>
    /// The recent time that stays close to linear on the logarithmic axis; compression sets in beyond it. Smaller gives
    /// the newest seconds more room. Ten seconds unless set.
    /// </summary>
    public TimeSpan RecentWindow { get => GetValue(RecentWindowProperty); set => SetValue(RecentWindowProperty, value); }

    /// <summary>
    /// When true the left edge is the oldest value, so the lines always fill the width and the axis tightens as history
    /// builds up, until it reaches <see cref="Span"/>. When false the axis is fixed and fills from the right.
    /// </summary>
    public bool FitToHistory { get => GetValue(FitToHistoryProperty); set => SetValue(FitToHistoryProperty, value); }

    /// <summary>
    /// How far the right edge runs behind the clock. Set it to a little over the time between values and each new one
    /// slides in from the edge; at zero the last value is held level until the next arrives.
    /// </summary>
    public TimeSpan DisplayDelay { get => GetValue(DisplayDelayProperty); set => SetValue(DisplayDelayProperty, value); }

    /// <summary>The bottom of the value axis; NaN fits it to the data. Zero unless set.</summary>
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

    /// <summary>The top of the value axis; NaN (the default) fits it to the data.</summary>
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    /// <summary>Written after each value, such as "%" or "B/s".</summary>
    public string Unit { get => GetValue(UnitProperty); set => SetValue(UnitProperty, value); }

    /// <summary>The colours.</summary>
    public ChartTheme ChartTheme { get => GetValue(ChartThemeProperty); set => SetValue(ChartThemeProperty, value); }

    /// <summary>Holds the display still. Values are still recorded, and show when it is let go.</summary>
    public bool IsPaused { get => GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }

    /// <summary>Whether the area under each line is tinted.</summary>
    public bool ShowFill { get => GetValue(ShowFillProperty); set => SetValue(ShowFillProperty, value); }

    /// <summary>Whether a band shows the least and most behind each averaged point, so old spikes stay in sight.</summary>
    public bool ShowRange { get => GetValue(ShowRangeProperty); set => SetValue(ShowRangeProperty, value); }

    /// <summary>Whether the lines glow.</summary>
    public bool ShowGlow { get => GetValue(ShowGlowProperty); set => SetValue(ShowGlowProperty, value); }

    /// <summary>Whether grid lines show.</summary>
    public bool ShowGrid { get => GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }

    /// <summary>Whether the axes are labelled. Turn off for a small sparkline.</summary>
    public bool ShowLabels { get => GetValue(ShowLabelsProperty); set => SetValue(ShowLabelsProperty, value); }

    /// <summary>Whether named series are listed in the top left corner.</summary>
    public bool ShowLegend { get => GetValue(ShowLegendProperty); set => SetValue(ShowLegendProperty, value); }

    /// <summary>How many times a second the chart moves, 1 to 240. Thirty unless set.</summary>
    public int FrameRate { get => GetValue(FrameRateProperty); set => SetValue(FrameRateProperty, value); }

    /// <summary>Writes a value for the axis and readout; null uses 1.5k, 20M and so on, followed by <see cref="Unit"/>.</summary>
    public Func<double, string>? ValueFormatter { get; set; }

    /// <summary>Stands in for the clock in tests.</summary>
    internal double? FixedNow { get; set; }

    private double Now => double.IsNaN(_pausedAt) ? (FixedNow ?? ChartClock.Now) - DisplayDelay.TotalSeconds : _pausedAt;

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1.0 / FrameRate), DispatcherPriority.Render, (_, _) => Tick());
        _timer.Start();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop();
        _timer = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPausedProperty)
        {
            _pausedAt = double.NaN;
            if (IsPaused) _pausedAt = Now;
        }
        else if (change.Property == FrameRateProperty && _timer != null) _timer.Interval = TimeSpan.FromSeconds(1.0 / FrameRate);
        else if (change.Property == MinimumProperty || change.Property == MaximumProperty) _low = _high = double.NaN;
    }

    private void Tick()
    {
        if (IsPaused || !IsEffectivelyVisible) return;
        if (TopLevel.GetTopLevel(this) is Window { WindowState: WindowState.Minimized }) return;
        InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(this);
        InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        InvalidateVisual();
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var theme = ChartTheme;
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(theme.Background), bounds);
        var area = ShowLabels ? new Rect(58, 8, bounds.Width - 68, bounds.Height - 32) : bounds.Deflate(1);
        if (area.Width < 10 || area.Height < 10) return;

        var now = Now;
        var shown = Series.Select((s, i) => (Series: s, Color: s.Color ?? theme.Lines[i % theme.Lines.Count])).Where(s => s.Series.IsVisible).ToList();
        var axis = new TimeAxis(TimeScale, VisibleSpan(shown.Select(s => s.Series), now), RecentWindow.TotalSeconds);
        var since = now - axis.Age(1);
        double X(double time) => area.Right - axis.Fraction(now - time) * area.Width;

        FitValues(shown.Select(s => s.Series), since, now);
        double low = _low, high = _high;
        double Y(double v) => area.Bottom - (v - low) / (high - low) * area.Height;

        DrawAxes(context, theme, area, axis, low, high, Y);
        using (context.PushClip(area))
            foreach (var (s, color) in shown)
            {
                s.CopyTo(_buckets, since);
                Thin(_buckets, axis, now, area.Width);
                DrawSeries(context, s, color, area, now, X, Y);
            }
        context.DrawRectangle(null, new Pen(new SolidColorBrush(theme.Border)), area);
        if (ShowLegend) DrawLegend(context, theme, area, shown);
        if (_pointer is { } p && area.Contains(p)) DrawReadout(context, theme, area, p, axis, now, shown, X, Y);
    }

    private double VisibleSpan(IEnumerable<ChartSeries> shown, double now)
    {
        var span = Span.TotalSeconds;
        if (!FitToHistory) return span;
        var oldest = shown.Select(s => s.Oldest).Where(double.IsFinite).DefaultIfEmpty(now).Min();
        return Math.Min(span, Math.Max(now - oldest, RecentWindow.TotalSeconds));
    }

    /// <summary>Works out the value axis, easing towards a new fit so that it doesn't jump.</summary>
    private void FitValues(IEnumerable<ChartSeries> shown, double since, double now)
    {
        double low = Minimum, high = Maximum;
        if (!double.IsFinite(low) || !double.IsFinite(high))
        {
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (var s in shown)
            {
                s.CopyTo(_buckets, since);
                foreach (var b in _buckets)
                {
                    if (b.End < since || b.Start > now) continue;
                    min = Math.Min(min, b.Min);
                    max = Math.Max(max, b.Max);
                }
            }
            if (min > max) (min, max) = (0, 1);
            var from = double.IsFinite(low) ? low : min;
            var to = double.IsFinite(high) ? high : max;
            var step = Step(Math.Max(to - from, Math.Max(Math.Abs(to) * 1e-3, 1e-9)));
            if (!double.IsFinite(low)) low = Math.Floor(from / step) * step;
            if (!double.IsFinite(high)) high = Math.Ceiling(to / step) * step;
        }
        if (!(high > low)) high = low + 1;
        if (double.IsNaN(_low) || FixedNow != null || IsPaused) { _low = low; _high = high; return; }
        var near = (high - low) * 0.002;
        _low = Math.Abs(low - _low) < near ? low : _low + (low - _low) * 0.2;
        _high = Math.Abs(high - _high) < near ? high : _high + (high - _high) * 0.2;
    }

    /// <summary>A round step (1, 2 or 5 times a power of ten) that divides the range into about four.</summary>
    internal static double Step(double range)
    {
        var rough = range / 4;
        var power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        foreach (var m in (ReadOnlySpan<double>)[1, 2, 5]) if (m * power >= rough * 0.999) return m * power;
        return 10 * power;
    }

    private void DrawAxes(DrawingContext context, ChartTheme theme, Rect area, TimeAxis axis, double low, double high, Func<double, double> y)
    {
        var grid = new Pen(new SolidColorBrush(theme.Grid));
        var label = new SolidColorBrush(theme.Label);
        var step = Step(high - low);
        for (var k = Math.Ceiling(low / step - 1e-9); k * step <= high + step * 1e-6; k++)
        {
            var at = y(k * step);
            if (ShowGrid) context.DrawLine(grid, new Point(area.Left, at), new Point(area.Right, at));
            if (!ShowLabels) continue;
            var text = Text(Format(k * step), 11, label);
            context.DrawText(text, new Point(area.Left - text.Width - 6, Math.Clamp(at - text.Height / 2, 0, area.Bottom - text.Height / 2)));
        }
        foreach (var (age, name) in axis.Ticks(46 / area.Width))
        {
            var x = area.Right - axis.Fraction(age) * area.Width;
            if (ShowGrid) context.DrawLine(grid, new Point(x, area.Top), new Point(x, area.Bottom));
            if (!ShowLabels) continue;
            var text = Text(name, 11, label);
            context.DrawText(text, new Point(x - text.Width / 2, area.Bottom + 5));
        }
        if (!ShowLabels) return;
        var end = Text("now", 11, label);
        context.DrawText(end, new Point(area.Right - end.Width / 2 - 4, area.Bottom + 5));
    }

    /// <summary>
    /// Merges points closer together than the eye can use, in place. Groups are whole steps of a power-of-two grid fixed
    /// in time, not on the screen, so a point keeps its neighbours as it slides and the line doesn't shimmer.
    /// </summary>
    internal static void Thin(List<Bucket> buckets, TimeAxis axis, double now, double width)
    {
        var kept = 0;
        (int Level, double Cell) last = default;
        for (var i = 0; i < buckets.Count; i++)
        {
            var b = buckets[i];
            var at = axis.Fraction(now - b.Time);
            var seconds = axis.Age(at + 1.5 / width) - axis.Age(at);
            var level = (int)Math.Ceiling(Math.Log2(seconds));
            var group = (level, Math.Floor(b.Time / Math.ScaleB(1, level)));
            if (kept > 0 && group == last && !b.GapBefore) buckets[kept - 1] = Bucket.Merge(buckets[kept - 1], b);
            else buckets[kept++] = b;
            last = group;
        }
        buckets.RemoveRange(kept, buckets.Count - kept);
    }

    private void DrawSeries(DrawingContext context, ChartSeries series, Color color, Rect area, double now, Func<double, double> x, Func<double, double> y)
    {
        var pen = new Pen(new SolidColorBrush(color), series.StrokeThickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        var i = 0;
        while (i < _buckets.Count)
        {
            _line.Clear(); _top.Clear(); _bottom.Clear();
            var ranged = false;
            do
            {
                var b = _buckets[i];
                var at = x(b.Time);
                _line.Add(new Point(at, y(b.Mean)));
                _top.Add(new Point(at, y(b.Max)));
                _bottom.Add(new Point(at, y(b.Min)));
                ranged |= b.Max > b.Min;
                i++;
            } while (i < _buckets.Count && !_buckets[i].GapBefore);

            // Hold the newest value level up to the right edge until the next one comes.
            if (i == _buckets.Count && _buckets[^1].End < now) _line.Add(new Point(area.Right, _line[^1].Y));

            if (ShowFill && _line.Count > 1)
            {
                var floor = Math.Clamp(y(0), area.Top, area.Bottom);
                context.DrawGeometry(new SolidColorBrush(color, 0.16), null, Shape(_line, [new(_line[^1].X, floor), new(_line[0].X, floor)], true));
            }
            if (ShowRange && ranged)
            {
                _bottom.Reverse();
                context.DrawGeometry(new SolidColorBrush(color, 0.28), null, Shape(_top, _bottom, true));
            }
            if (_line.Count == 1)
            {
                context.DrawEllipse(pen.Brush, null, _line[0], series.StrokeThickness, series.StrokeThickness);
                continue;
            }
            var line = Shape(_line, [], false);
            if (ShowGlow)
                foreach (var (extra, opacity) in (ReadOnlySpan<(double, double)>)[(9, 0.07), (5, 0.12), (2.5, 0.2)])
                    context.DrawGeometry(null, new Pen(new SolidColorBrush(color, opacity), series.StrokeThickness + extra, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line);
            context.DrawGeometry(null, pen, line);
        }
    }

    private static StreamGeometry Shape(List<Point> points, List<Point> then, bool closed)
    {
        var shape = new StreamGeometry();
        using var g = shape.Open();
        g.BeginFigure(points[0], closed);
        for (var i = 1; i < points.Count; i++) g.LineTo(points[i]);
        foreach (var p in then) g.LineTo(p);
        g.EndFigure(closed);
        return shape;
    }

    private static void DrawLegend(DrawingContext context, ChartTheme theme, Rect area, List<(ChartSeries Series, Color Color)> shown)
    {
        var x = area.Left + 10;
        foreach (var (s, color) in shown)
        {
            if (s.Name.Length == 0) continue;
            var text = Text(s.Name, 12, new SolidColorBrush(theme.Text));
            if (x + 14 + text.Width > area.Right) break;
            context.FillRectangle(new SolidColorBrush(color), new Rect(x, area.Top + 11, 9, 9), 2);
            context.DrawText(text, new Point(x + 14, area.Top + 15.5 - text.Height / 2));
            x += text.Width + 30;
        }
    }

    /// <summary>A line at the pointer, how long ago that was, and each series' value there.</summary>
    private void DrawReadout(DrawingContext context, ChartTheme theme, Rect area, Point p, TimeAxis axis, double now,
        List<(ChartSeries Series, Color Color)> shown, Func<double, double> x, Func<double, double> y)
    {
        context.DrawLine(new Pen(new SolidColorBrush(theme.Label), 1, CursorDash), new Point(p.X, area.Top), new Point(p.X, area.Bottom));
        var age = axis.Age((area.Right - p.X) / area.Width);
        var brush = new SolidColorBrush(theme.Text);
        var rows = new List<(Color? Color, FormattedText Text)> { (null, Text(TimeAxis.Describe(age) + " ago", 12, brush)) };
        foreach (var (s, color) in shown)
        {
            s.CopyTo(_buckets, now - axis.Age(1));
            Thin(_buckets, axis, now, area.Width);
            if (Nearest(now - age) is not { } b) continue;
            var value = Format(b.Mean);
            if (b.Max > b.Min) value += $"  ({Format(b.Min)} to {Format(b.Max)})";
            rows.Add((color, Text(s.Name.Length > 0 ? $"{s.Name}  {value}" : value, 12, brush)));
            context.DrawEllipse(new SolidColorBrush(color), null, new Point(x(b.Time), y(b.Mean)), 3.5, 3.5);
        }
        var width = rows.Max(r => r.Text.Width) + 32;
        var left = p.X + 12 + width > area.Right ? p.X - 12 - width : p.X + 12;
        var box = new Rect(Math.Max(left, area.Left), area.Top + 30, width, rows.Count * 18 + 8);
        context.DrawRectangle(new SolidColorBrush(theme.Background, 0.92), new Pen(new SolidColorBrush(theme.Border)), box, 4, 4);
        for (var i = 0; i < rows.Count; i++)
        {
            var top = box.Top + 5 + i * 18;
            if (rows[i].Color is { } c) context.FillRectangle(new SolidColorBrush(c), new Rect(box.Left + 8, top + 4, 8, 8), 2);
            context.DrawText(rows[i].Text, new Point(box.Left + 22, top));
        }
    }

    /// <summary>The drawn point nearest a time, or null when the time is in a gap or before the first value.</summary>
    private Bucket? Nearest(double time)
    {
        for (var i = _buckets.Count - 1; i >= 0; i--)
        {
            var b = _buckets[i];
            if (b.Start > time) continue;
            if (b.End >= time || i == _buckets.Count - 1) return b;
            var next = _buckets[i + 1];
            if (next.GapBefore) return null;
            return time - b.Time < next.Time - time ? b : next;
        }
        return null;
    }

    private string Format(double value)
    {
        if (ValueFormatter is { } f) return f(value);
        return Short(value) + Unit;
    }

    /// <summary>A number to three or so figures: 0.25, 12, 1.5k, 20M.</summary>
    internal static string Short(double value)
    {
        var size = Math.Abs(value);
        var (scale, suffix) = size >= 1e12 ? (1e12, "T") : size >= 1e9 ? (1e9, "G") : size >= 1e6 ? (1e6, "M") : size >= 1e4 ? (1e3, "k") : (1.0, "");
        var scaled = value / scale + 0.0; // Adding zero turns -0 into 0.
        return scaled.ToString(Math.Abs(scaled) >= 100 ? "0" : Math.Abs(scaled) >= 1 || scaled == 0 ? "0.#" : "0.###", CultureInfo.CurrentCulture) + suffix;
    }

    private static FormattedText Text(string text, double size, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, size, brush);
}
