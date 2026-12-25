using Avalonia.Controls;
using Avalonia.Threading;

namespace LogHistoryChart.Demo;

/// <summary>Two charts on made-up data: an hour of it to start with, then four values a second.</summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);
    private readonly Random _random = new(1);
    private double _cpu = 25, _memory = 48, _receive = 2e6;
    private int _spike, _gap;

    public MainWindow()
    {
        InitializeComponent();
        HistoryChart[] charts = [Cpu, Net];

        for (var time = DateTimeOffset.UtcNow - TimeSpan.FromHours(1); time < DateTimeOffset.UtcNow; time += Interval) Next(time);

        void Each(Action<HistoryChart> change) { foreach (var c in charts) change(c); }
        Log.IsCheckedChanged += (_, _) => Each(c => c.TimeScale = Log.IsChecked == true ? TimeScale.Logarithmic : TimeScale.Linear);
        Fit.IsCheckedChanged += (_, _) => Each(c => c.FitToHistory = Fit.IsChecked == true);
        Glow.IsCheckedChanged += (_, _) => Each(c => c.ShowGlow = Glow.IsChecked == true);
        Range.IsCheckedChanged += (_, _) => Each(c => c.ShowRange = Range.IsChecked == true);
        Pause.IsCheckedChanged += (_, _) => Each(c => c.IsPaused = Pause.IsChecked == true);
        Spike.Click += (_, _) => _spike = 3;
        Gap.Click += (_, _) => _gap = 12;
        Restart.Click += (_, _) => Each(c => { foreach (var s in c.Series) s.Clear(); });

        (string Name, TimeSpan Span)[] spans = [("1 minute", TimeSpan.FromMinutes(1)), ("10 minutes", TimeSpan.FromMinutes(10)), ("1 hour", TimeSpan.FromHours(1)), ("1 day", TimeSpan.FromDays(1))];
        Spans.ItemsSource = spans.Select(s => s.Name).ToList();
        Spans.SelectionChanged += (_, _) => Each(c => c.Span = spans[Spans.SelectedIndex].Span);
        Spans.SelectedIndex = 2;
        Themes.ItemsSource = ChartTheme.All;
        Themes.SelectionChanged += (_, _) => Each(c => c.ChartTheme = (ChartTheme)Themes.SelectedItem!);
        Themes.SelectedIndex = 0;

        var timer = new DispatcherTimer(Interval, DispatcherPriority.Background, (_, _) => Next(DateTimeOffset.UtcNow));
        Closed += (_, _) => timer.Stop();
        timer.Start();
    }

    private void Next(DateTimeOffset time)
    {
        if (_random.Next(700) == 0) _spike = 4;
        _cpu = Math.Clamp(_cpu + (_random.NextDouble() - 0.5) * 9 + (25 - _cpu) * 0.04, 1, 100);
        _memory = Math.Clamp(_memory + (_random.NextDouble() - 0.5) * 0.7 + (48 - _memory) * 0.002, 5, 95);
        _receive = Math.Clamp(_receive * (1 + (_random.NextDouble() - 0.5) * 0.3) + (2e6 - _receive) * 0.03, 1e4, 9e6);
        var missing = _gap > 0;
        if (missing) _gap--;
        var peak = _spike > 0;
        if (peak) _spike--;
        Cpu.Series[0].Add(time, missing ? double.NaN : peak ? 96 : _cpu);
        Cpu.Series[1].Add(time, missing ? double.NaN : _memory);
        Net.Series[0].Add(time, missing ? double.NaN : peak ? 14e6 : _receive);
        Net.Series[1].Add(time, missing ? double.NaN : _receive * 0.3);
    }
}
