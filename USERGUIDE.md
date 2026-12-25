# LogHistoryChart User Guide

## What it does

LogHistoryChart is a line chart control for Avalonia apps that show live values: processor load, network traffic,
temperatures, queue lengths, sensor readings. Now is at the right edge, and the lines slide left as time passes.

An ordinary live chart makes you choose. Show the last minute and you lose the last hour; show the last hour and the
last minute is a sliver. This chart shows both, by using a **logarithmic time axis**: the newest seconds get the most
room, and the older a value is, the closer it is squeezed to its neighbours.

![An hour of values on the logarithmic axis](docs/images/guide-log.png)

Here are the same values on a linear axis. The last thirty seconds, easy to read above, are now a few pixels wide:

![The same hour on a linear axis](docs/images/guide-linear.png)

It needs .NET 10 or later and Avalonia 12, and runs on Windows, macOS and Linux.

## Getting started

Reference the project, or install the `.nupkg` attached to a release; the README has the details. Then add the
namespace and a chart to a window. No style include is needed.

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:c="using:LogHistoryChart"
        x:Class="MyApp.MainWindow">
  <c:HistoryChart x:Name="Cpu" Maximum="100" Unit="%">
    <c:ChartSeries Name="CPU" />
  </c:HistoryChart>
</Window>
```

Each `ChartSeries` is one line. Give it a value whenever you have one:

```csharp
Cpu.Series[0].Add(42.5);
```

That is all it needs. The chart times the value, redraws itself, and forgets detail as it ages.

## Adding values

- `Add(value)` records a value as of now. It can be called **from any thread**, so a background reader can feed the
  chart directly.
- `Add(time, value)` records a value with its own time, for loading past data. Add values oldest first. One that is not
  later than the last is ignored, and the method returns false.
- `AddGap()` breaks the line, so the next value starts a new one. Adding `double.NaN` does the same.
- `Clear()` forgets everything in the series.

Values need not come at regular intervals.

This fills a chart with the past before going live:

```csharp
foreach (var row in log.OrderBy(r => r.Time))
    Cpu.Series[0].Add(row.Time, row.Load);
```

**Gaps stay gaps.** When a measurement stops, call `AddGap()` or add NaN and the chart leaves a space instead of
drawing a line through values that never existed. A gap closes only once it is too old, and so too narrow, to see.

## The time axis

- `Span` is how far back the left edge is: one hour unless you set it. In XAML, `Span="1:00:00"` is an hour and
  `Span="7.00:00:00"` is a week.
- `RecentWindow` is the stretch of recent time that stays close to linear, ten seconds unless you set it. Compression
  sets in beyond it. A smaller window gives the newest seconds more room; a larger one shares the width more evenly.
- `TimeScale` can be set to `Linear` for an ordinary axis.

With the defaults, the width is shared out like this:

| Age | Share of the width, from the right |
| --- | --- |
| Last 10 seconds | 12% |
| Last minute | 33% |
| Last 10 minutes | 70% |
| Last hour | 100% |

The rule is log(1 + age / RecentWindow), scaled so that `Span` lands on the left edge. This is the same hour with
`RecentWindow` at one minute:

![The same hour with a one-minute recent window](docs/images/guide-recent.png)

**Fixed or fitted.** Normally the axis is fixed: a new chart starts empty and fills from the right. Set `FitToHistory`
to true and the lines always fill the width instead. The oldest value stays at the left edge, and the axis tightens as
history builds up, until it reaches `Span`.

**Smooth arrival.** By default the newest value is held level until the next one comes, then the line jumps to it. Set
`DisplayDelay` to a little more than the time between values, such as 1.1 seconds for one value a second, and each new
value slides in from the right edge. The chart then runs that far behind the clock.

## The value axis

`Minimum` is zero and `Maximum` is fitted to the data, unless you set them. `Maximum="100"` suits a percentage. Set
either to `NaN` to fit it to the values in view; the axis eases to a new fit rather than jumping.

`Unit` is written after each value, such as `%` or `B/s`. Large numbers are shortened: 20M, 1.5G. To write them your own
way, set `ValueFormatter` in code:

```csharp
Temperature.ValueFormatter = v => $"{v:0.0} °C";
```

## Reading the chart

![Hovering over an old spike](docs/images/guide-hover.png)

- The **line** is the value, or the average where several values share a point.
- The **band** behind it runs from the least to the most of those values. A spike that lasted half a second still
  stands out in the band long after the average has hidden it. Turn it off with `ShowRange`.
- **Hover** for how long ago a point was and each line's value there, with the least and most in brackets.
- `IsPaused` holds the display still so you can look at something. Values are still recorded, and show when you let go.

## Appearance

![The Green theme, with glow on the lines](docs/images/demo-Green.png)

`ChartTheme` sets the colours. `Dark`, `Light`, `Green` and `Amber` are built in:

```xml
<c:HistoryChart ChartTheme="{x:Static c:ChartTheme.Green}" ShowGlow="True" />
```

For your own, start from one and change what you like:

```csharp
Cpu.ChartTheme = ChartTheme.Dark with
{
    Name = "Mine",
    Background = Colors.Black,
};
```

Series take their colours from the theme in order. Set `Color` on a series to choose its own, `StrokeThickness` for its
width, and `IsVisible` to hide it while it goes on recording.

`ShowFill`, `ShowGrid`, `ShowLabels` and `ShowLegend` turn off parts of the drawing. For a small sparkline, turn off the
grid, labels and legend.

## Memory and speed

A series keeps its newest 512 values exactly as they came. After that, neighbours are merged: two at a time, then four,
then eight, and so on. Detail falls off in proportion to age, just as it does on the axis, so what is lost was too small
to see. The least, the most and the average survive every merge.

A series holds at most 12,288 points however long it runs, which is under a megabyte.

Drawing costs more than recording. If the chart uses more of the processor than you'd like, lower `FrameRate` first; 10
to 15 a second still looks lively. Charts that are hidden or in a minimised window don't redraw.

## Property reference

### HistoryChart

| Property | Default | What it does |
| --- | --- | --- |
| `Series` | empty | The lines, drawn in order |
| `TimeScale` | `Logarithmic` | Or `Linear` |
| `Span` | 1 hour | How far back the left edge is |
| `RecentWindow` | 10 seconds | Recent time that stays close to linear |
| `FitToHistory` | false | Keep the oldest value at the left edge |
| `DisplayDelay` | 0 | How far the right edge runs behind the clock |
| `Minimum` | 0 | Bottom of the value axis; NaN fits |
| `Maximum` | NaN | Top of the value axis; NaN fits |
| `Unit` | empty | Written after each value |
| `ValueFormatter` | null | Writes values your own way |
| `ChartTheme` | `Dark` | The colours |
| `IsPaused` | false | Holds the display still |
| `ShowFill` | true | Tint under each line |
| `ShowRange` | true | Band from least to most |
| `ShowGlow` | false | Glowing lines |
| `ShowGrid` | true | Grid lines |
| `ShowLabels` | true | Axis labels |
| `ShowLegend` | true | Names in the top left corner |
| `FrameRate` | 30 | Redraws a second, 1 to 240 |

### ChartSeries

| Property | Default | What it does |
| --- | --- | --- |
| `Name` | empty | Shown in the legend and readout |
| `Color` | from the theme | The line's colour |
| `IsVisible` | true | Hidden series still record |
| `StrokeThickness` | 1.6 | The line's width |
