# Charts from data

`ChartModel` draws your numbers: lines, areas, bars, steps, points, histograms and pies. It needs no Mermaid.

To write a diagram that lives in a document, use a [`MermaidDiagram` builder](builders.md). To draw data, above all data that
changes, use a `ChartModel`.

## The first one

```csharp
using Diagramma;
using Diagramma.Charts;

var chart = new ChartModel { Title = "Response time" };
chart.XAxis.Categories = ["Mon", "Tue", "Wed", "Thu", "Fri"];
chart.YAxis.Unit = "ms";
chart.Add(ChartKind.Area, "median", [48, 52, 50, 61, 55]);
chart.Add(ChartKind.Line, "slowest 5 %", [120, 135, 128, 160, 142]);

File.WriteAllText("response.svg", chart.ToSvg(DiagramTheme.Default));
```

![A chart of two series over five days: an area for the median and a line above it for the slowest 5 %](images/chart.svg)

`ToSvg`, `ToPng` and `ToTerminal` take the theme, the width and the height, all optional. The width and the height are the size of the
image in pixels. Without them, the chart takes the room it needs.

A chart is always a picture. It has no output as text, as a diagram has with `ToText`.

## Kinds

| `ChartKind` | Draws |
|---|---|
| `Line` | points joined by straight lines |
| `Area` | a line, and the area down to zero |
| `Bars` | a bar from zero to each value |
| `Step` | points joined by level lines that jump at the next point |
| `Scatter` | points alone |
| `Histogram` | how many values fall in each of a number of equal ranges |

One chart can mix them, except that a histogram shares a chart only with histograms.

- `Stacking` puts bars and areas on each other, as sums or as percentages.
- `Horizontal` turns the chart: names down the side, values to the right.
- `ShowAxes` and `ShowLegend` can be turned off. A small chart without axes is a sparkline.
- `Color` on a series is a number, `0xRRGGBB`, or `RgbaColor.Parse("#E65100")`. Without it, the series has the next colour of the theme.
- A value of `double.NaN` is a gap.

## From objects

Take one array for the names and one for the values:

```csharp
var files = new[] { (Name: "video.mp4", Size: 734_003_200), (Name: "photos.zip", Size: 209_715_200), (Name: "notes.txt", Size: 20_480) };

var sizes = new ChartModel { Title = "Largest files", Horizontal = true };
sizes.XAxis.Categories = [.. files.Select(file => file.Name)];
sizes.YAxis.Unit = "MB";
sizes.Add(ChartKind.Bars, null, [.. files.Select(file => file.Size / 1e6)]);

File.WriteAllText("sizes.svg", sizes.ToSvg());
```

The X axis is the one with the names, also when the chart is turned.

## A pie

```csharp
ChartModel orders = ChartModel.Pie(["Paid", "Open", "Late"], [42, 8, 3], "Orders");
File.WriteAllBytes("orders.png", orders.ToPng(width: 600));
```

## Axes

`XAxis` and `YAxis` have a `Title`, a `Unit`, the ends `Minimum` and `Maximum`, and a .NET `Format` for the labels, such as `N0`.

What the X axis shows follows from the data: names when there are `Categories`, times when the series have times, and else numbers.
Set `Scale` for something else, such as `ChartScale.Logarithmic`. An axis that
reaches a million writes its numbers in full and in groups, as in `1,000,000`; a `Format` such as `0,,.# M` makes them shorter.

```csharp
DateTimeOffset[] days = [new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 8, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 29, 0, 0, 0, TimeSpan.Zero)];

var visits = new ChartModel { Title = "Visits" };
visits.Add(ChartKind.Line, "site", days, [1200, 1350, 2100]);
visits.YAxis.Minimum = 0;
visits.YAxis.Format = "N0";

var options = new ChartOptions { Width = 640, Height = 320, Theme = DiagramTheme.Dark, Culture = CultureInfo.GetCultureInfo("sv-SE") };
File.WriteAllText("visits.svg", visits.ToSvg(options: options));
```

Points stand where their times are, so the last gap here is three times as wide as the first.

Numbers and dates are written the same way on every machine, and times are in UTC. Set `Culture` and `TimeZone` in
`ChartOptions` to change that.

On an axis of times, `Minimum` and `Maximum` are numbers too: `TimeSeries.ToSeconds(time)` gives them.

## Data that changes

`Arrange` lays a chart out once and gives a `ChartView`. After the data has changed, `Update` draws it again, in the same `Scene` and the same
memory. A `TimeSeries` keeps the newest samples; any thread may add to it while another draws.

```csharp
using System.Buffers;
using Diagramma.Charts;
using Diagramma.Imaging;

var cpu = new TimeSeries(window: TimeSpan.FromMinutes(2));
var live = new ChartModel { Title = "CPU" };
live.Add(ChartKind.Area, null, cpu);
(live.YAxis.Minimum, live.YAxis.Maximum) = (0, 100);

ChartView view = live.Arrange(new ChartOptions { Width = 800, Height = 240 });
var frames = new FrameRenderer();
var output = new ArrayBufferWriter<char>();

void Tick(double percent) {
    cpu.Add(DateTimeOffset.UtcNow, percent);
    view.Update();
    output.Clear();
    if (frames.Render(view.Scene, column: 0, row: 0, output)) {
        // Something changed: write output.WrittenSpan to the terminal.
    }
}

Tick(35);
Tick(60);
```

`TimeSeries.Version` changes with every sample, so you can skip the drawing when nothing is new.

To show only the newest part of a history, move the ends of the X axis before you update. `Latest` is the time of the newest sample:

```csharp
var load = new TimeSeries();
load.Add(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), 40);
load.Add(new DateTimeOffset(2026, 3, 1, 12, 20, 0, TimeSpan.Zero), 70);

var recent = new ChartModel();
ChartSeries series = recent.Add(ChartKind.Line, null, load);
if (load.Latest is { } newest) {
    recent.XAxis.Maximum = TimeSeries.ToSeconds(newest);
    recent.XAxis.Minimum = TimeSeries.ToSeconds(newest.AddMinutes(-10));
}
```

A series can also change its `Kind`, such as `series.Kind = ChartKind.Bars`; the next update draws it so.

The other series read your own arrays. Write new values into the array you gave, or give another with `SetValues`, and call `Update`.

One thread at a time may change a chart, update its view and draw its scene.

## What is under the pointer

`HitTest` takes a place in the picture, in pixels, and finds the bar or slice there, or else the nearest point. `Describe` puts it in words,
and `Mark` lights it up.

```csharp
var chart = new ChartModel();
chart.XAxis.Categories = ["Mon", "Tue"];
chart.Add(ChartKind.Bars, "orders", [12, 30]);
ChartView view = chart.Arrange(new ChartOptions { Width = 400, Height = 300 });

if (view.HitTest(new Vector2(300, 200)) is { } hit) {
    Console.WriteLine($"Series {hit.Series}, value {hit.Index}: {hit.Y}");
    Console.WriteLine(view.Describe(hit));
    view.Mark(hit);
}
```

It prints:

```text
Series 0, value 1: 30
orders, Tue: 30
```

`HitTest` needs the pointer to be near a point. For a tooltip that follows the pointer all over the plot, `NearestByX` finds the value nearest
along the X axis, however far above or below it the pointer is:

```csharp
var chart = new ChartModel();
chart.Add(ChartKind.Line, "load", [3, 8, 5]);
ChartView view = chart.Arrange(new ChartOptions { Width = 400, Height = 300 });
if (view.NearestByX(new Vector2(200, 200)) is { } nearest)
    Console.WriteLine(view.Describe(nearest));
```

It prints:

```text
load, 1: 8
```

What a hit says:

| | `Index` | `X` | `Y` |
|---|---|---|---|
| line, area, bars, step, scatter | the value, from 0 | its number or, with names, its index | its own value, also when it is stacked |
| the same with times | the value; in a `TimeSeries`, from the oldest sample | seconds: `TimeSeries.ToTime(hit.X)` gives the time | its own value |
| histogram | the range | where the range starts | how many values are in it |
| pie | the slice | its index | its value |

An update can move what a hit found, so ask again after one.

## Mistakes

Data that cannot be drawn throws an `ArgumentException` from the call that gets it: `Add`, `SetValues` or `Pie`. Settings that do not fit each other,
such as a minimum above the maximum, throw an `InvalidOperationException` when the chart is drawn. The message says what is wrong.

## PowerShell

The [module](powershell.md) has `New-DiagramChart`. For everything on this page, load the library as in [the library in PowerShell](powershell-library.md).

```powershell
$top = @(
    [pscustomobject]@{ Name = 'pwsh'; Memory = 312MB }
    [pscustomobject]@{ Name = 'code'; Memory = 845MB }
)
$chart = [Diagramma.Charts.ChartModel]::new()
$chart.Title = 'Memory'
$chart.YAxis.Unit = 'MB'
$chart.XAxis.Categories = $top.Name
$null = $chart.Add('Bars', 'Working set', [double[]]($top | ForEach-Object { $_.Memory / 1MB }))
Set-Content -Path memory.svg -Value $chart.ToSvg()
```

A pie of groups. `$groups.Count` would be the number of groups, so the counts need `ForEach-Object`:

```powershell
$groups = 'open', 'paid', 'paid' | Group-Object
$counts = [double[]]($groups | ForEach-Object { $_.Count })
$pie = [Diagramma.Charts.ChartModel]::Pie($groups.Name, $counts, 'Orders')
Set-Content -Path pie.png -Value $pie.ToPng() -AsByteStream
```

Dates, with a size and a theme:

```powershell
$days = [DateTimeOffset[]]('2026-03-01Z', '2026-03-02Z', '2026-03-05Z')
$chart = [Diagramma.Charts.ChartModel]::new()
$null = $chart.Add('Line', 'visits', $days, [double[]](120, 180, 90))
$options = [Diagramma.Charts.ChartOptions]@{ Width = 640; Height = 320; Theme = [Diagramma.DiagramTheme]::Dark }
$view = $chart.Arrange($options)
$view.Describe($view.HitTest([System.Numerics.Vector2]::new(320, 100), 1000))
Set-Content -Path visits.svg -Value $chart.ToSvg($null, $null, $null, $options)
```

It prints the point nearest to the middle:

```text
visits, 03/02/2026 00:00:00: 180
```

- `$chart.ToTerminal()` shows a chart in a terminal that can show images.
- `[double[]](1, $null)` makes a 0, not a gap. Write `[double]::NaN` for a gap.
- PowerShell turns `$null` into an empty text, so an empty name or title counts as none.
- A `[datetime]` without a zone is taken as this computer's local time.
