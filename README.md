# LogHistoryChart

A live line chart control for [Avalonia](https://avaloniaui.net) with a logarithmic time axis. Now is at the right
edge and the lines slide left. The last few seconds get plenty of room, and older values are squeezed closer and closer
together, so one chart shows both this moment in detail and the last hours in outline.

![The demo: two live charts, each covering an hour](https://raw.githubusercontent.com/Harlock123/LogHistoryChart/main/docs/images/demo-Dark.png)

The **[User Guide (PDF)](USERGUIDE.pdf)** covers everything the control does, with pictures. It is also readable here
as [USERGUIDE.md](USERGUIDE.md).

## Features

- Logarithmic or linear time axis, over any span
- Smooth scrolling, from 1 to 240 frames a second
- Bounded memory, however long it runs, and old spikes stay in sight
- Any number of lines, with values added from any thread
- Missing data shows as a gap, never as a made-up line
- Value axis fixed, or fitted to the data
- Hover readout, legend, pause, area fill, min/max band and optional glow
- Dark, Light, Green and Amber themes, or your own colours

## Requirements

.NET 10 or later and Avalonia 12.1.4 or later in the 12 series. It runs on Windows, macOS and Linux. Avalonia 11 apps
can't use it.

## Try the demo

Releases carry the demo for each platform as one self-contained file, with no .NET to install first:
see [Releases](../../releases). Extract the archive and run `LogHistoryChart.Demo`.

| Platform | Archive |
| --- | --- |
| Windows | `win-x64`, `win-x86` or `win-arm64` (.zip) |
| macOS | `osx-arm64` for Apple Silicon, `osx-x64` for Intel (.tar.gz) |
| Linux | `linux-x64` or `linux-arm64` (.tar.gz) |

The macOS demo is not signed, so clear the quarantine once before the first launch:
`xattr -d com.apple.quarantine LogHistoryChart.Demo`.

Or run it from source: `dotnet run -c Release --project src/LogHistoryChart.Demo`.

## Installation

The package is not on NuGet.org yet. Either reference the project:

```xml
<ProjectReference Include="..\LogHistoryChart\src\LogHistoryChart\LogHistoryChart.csproj" />
```

or put the `.nupkg` from a release in a folder and install it from there:

```bash
dotnet add package LogHistoryChart --source /path/to/folder
```

If Avalonia isn't already restored on that computer, add the folder as a source in `nuget.config` instead, so that
NuGet.org is searched as well.

## Quick start

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:c="using:LogHistoryChart" ...>
  <c:HistoryChart x:Name="Cpu" Maximum="100" Unit="%" Span="1:00:00" DisplayDelay="0:0:1.1">
    <c:ChartSeries Name="CPU" />
    <c:ChartSeries Name="Memory" Color="#FFB347" />
  </c:HistoryChart>
</Window>
```

```csharp
Cpu.Series[0].Add(42.5);          // timed now; any thread
Cpu.Series[0].Add(when, 42.5);    // past data, oldest first
Cpu.Series[0].AddGap();           // break the line (so does adding NaN)
```

No style include is needed: the control draws itself.

## Properties

| Property | Default | What it does |
| --- | --- | --- |
| `TimeScale` | `Logarithmic` | Or `Linear` |
| `Span` | 1 hour | How far back the left edge is |
| `RecentWindow` | 10 s | Recent time that stays close to linear; smaller gives the newest seconds more room |
| `FitToHistory` | false | The lines always fill the width, and the axis tightens as history builds up to `Span` |
| `DisplayDelay` | 0 | Set a little over the time between values and each new one slides in smoothly |
| `Minimum`, `Maximum` | 0, NaN | The value axis; NaN fits it to the data |
| `Unit`, `ValueFormatter` | none | How values are written |
| `ChartTheme` | `Dark` | Also `Light`, `Green`, `Amber`, or your own |
| `IsPaused` | false | Holds the display still; values are still recorded |
| `ShowFill`, `ShowRange`, `ShowGrid`, `ShowLabels`, `ShowLegend` | true | Parts of the drawing |
| `ShowGlow` | false | Glowing lines |
| `FrameRate` | 30 | Redraws a second; lower uses less CPU |

## How history is kept

A series keeps its newest 512 values as they came. Beyond that, neighbours are merged two at a time, then four, then
eight, so detail falls off in proportion to age, as it does on the axis. Each merged point keeps its least, most and
average. The line is the average, and the band behind it runs from least to most, so a brief spike an hour ago still
shows. A series never holds more than 24 × 512 points.

## Building

```bash
dotnet build LogHistoryChart.slnx
dotnet run --project tests/LogHistoryChart.Tests       # the tests
dotnet pack src/LogHistoryChart -c Release -o dist     # the NuGet package
./make-guide.sh                                        # USERGUIDE.pdf from USERGUIDE.md
```

| Folder | What it holds |
| --- | --- |
| `src/LogHistoryChart` | The control |
| `src/LogHistoryChart.Demo` | The demo app |
| `tests/LogHistoryChart.Tests` | The tests, which also take the guide's pictures |
| `Tools/GuideBuilder` | Turns the guide into a PDF |

Pushing a `v*` tag runs `.github/workflows/release.yml`, which tests, builds the demo for every platform, packs the
NuGet package and publishes them with the guide as a GitHub release.

## License

MIT. See [LICENSE](LICENSE).
