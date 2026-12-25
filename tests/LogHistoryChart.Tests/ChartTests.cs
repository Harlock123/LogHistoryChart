using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;

[assembly: AvaloniaTestApplication(typeof(LogHistoryChart.Tests.TestApp))]

namespace LogHistoryChart.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<LogHistoryChart.Demo.App>()
        .UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class ChartTests
{
    /// <summary>Set LOGCHART_SHOTS to a folder to keep the pictures.</summary>
    private static WriteableBitmap Shoot(Window window, string name)
    {
        window.Show();
        var frame = window.CaptureRenderedFrame()!;
        if (Environment.GetEnvironmentVariable("LOGCHART_SHOTS") is { Length: > 0 } folder) frame.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
        return frame;
    }

    private static (Window, HistoryChart, ChartSeries) Make()
    {
        var series = new ChartSeries { Name = "CPU" };
        var chart = new HistoryChart { Maximum = 100, Unit = "%", FixedNow = 3600 };
        chart.Series.Add(series);
        return (new Window { Width = 900, Height = 300, Content = chart }, chart, series);
    }

    [AvaloniaFact]
    public void Demo_draws_in_every_theme()
    {
        foreach (var theme in ChartTheme.All)
        {
            var window = new LogHistoryChart.Demo.MainWindow();
            window.FindControl<ComboBox>("Themes")!.SelectedItem = theme;
            window.FindControl<CheckBox>("Glow")!.IsChecked = theme.Name == "Green";
            Shoot(window, "demo-" + theme.Name);
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Hover_gap_fit_and_linear_draw()
    {
        var (window, chart, series) = Make();
        for (var t = 3000.0; t < 3600; t += 0.25) series.AddAt(t, t is > 3570 and < 3580 ? double.NaN : 50 + 30 * Math.Sin(t / 3));
        Shoot(window, "fixed");
        window.MouseMove(new Point(450, 150));
        Shoot(window, "hover");
        chart.FitToHistory = true;
        Shoot(window, "fit");
        chart.TimeScale = TimeScale.Linear;
        Shoot(window, "linear");
        window.Close();
    }

    [AvaloniaFact]
    public void Empty_single_flat_and_tiny_charts_draw()
    {
        var (window, chart, series) = Make();
        chart.Minimum = chart.Maximum = double.NaN;
        Shoot(window, "empty");
        series.AddAt(3599, 5);
        Shoot(window, "single");
        window.Width = 20; window.Height = 12;
        Shoot(window, "tiny");
        window.Close();
    }

    [AvaloniaFact]
    public void A_full_history_draws_quickly()
    {
        var (window, chart, series) = Make();
        for (var i = 0; i < 500_000; i++) series.AddAt(3600 - 5e5 * 0.01 + i * 0.01, 50 + 40 * Math.Sin(i / 500.0));
        Shoot(window, "full");
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < 30; i++) { chart.FixedNow = 3600 + i * 0.03; chart.InvalidateVisual(); window.CaptureRenderedFrame(); }
        var each = clock.Elapsed.TotalMilliseconds / 30;
        TestContext.Current.TestOutputHelper?.WriteLine($"{each:0.0} ms a frame");
        Assert.True(each < 50, $"{each:0.0} ms a frame");
        window.Close();
    }

    /// <summary>The pictures in the user guide: an hour of the same made-up values, shown each way.</summary>
    [AvaloniaFact]
    public void Guide_pictures()
    {
        var (window, chart, series) = Make();
        window.Height = 260;
        var random = new Random(3);
        var value = 25.0;
        for (var t = 0.5; t < 3600; t += 0.5)
        {
            value = Math.Clamp(value + (random.NextDouble() - 0.5) * 9 + (28 - value) * 0.04, 1, 100);
            var peak = (int)t is 900 or 2400 or 3300 or 3301;
            series.AddAt(t, t is > 3550 and < 3562 ? double.NaN : peak ? 94 : value);
        }
        Shoot(window, "guide-log");
        chart.TimeScale = TimeScale.Linear;
        Shoot(window, "guide-linear");
        chart.TimeScale = TimeScale.Logarithmic;
        window.MouseMove(new Point(405, 150));
        Shoot(window, "guide-hover");
        window.MouseMove(new Point(2, 2));
        chart.RecentWindow = TimeSpan.FromMinutes(1);
        Shoot(window, "guide-recent");
        window.Close();
    }
}
