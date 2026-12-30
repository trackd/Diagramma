# Gallery: charts

Numbers. The first six are Mermaid diagrams; the others are [charts of your own data](charts.md), which need no Mermaid. Back to [all pictures](gallery.md).

The first picture of each is `Default`, the second is `Dark`.

## Mermaid

### Pie

Shares of a whole.

![A cloud bill: computing is 43 percent of it, databases 27](images/gallery/pie-light.svg)

![The same, dark](images/gallery/pie-dark.svg)

```text
pie showData
  title Cloud bill in euro
  "Computing" : 4200
  "Databases" : 2650
  "Storage" : 980
  "Network" : 740
  "Logs" : 1130
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.PieChart(showValues: true)
    .Title("Cloud bill in euro")
    .Slice("Computing", 4200)
    .Slice("Databases", 2650)
    .Slice("Storage", 980)
    .Slice("Network", 740)
    .Slice("Logs", 1130);
```

</details>

### XY chart

Bars and lines on two axes.

![Response times of six releases, as bars and a line](images/gallery/xychart-light.svg)

![The same, dark](images/gallery/xychart-dark.svg)

```text
xychart-beta
  title "Response time by release"
  x-axis "Release" ["2.0", "2.1", "2.2", "2.3", "2.4", "2.5"]
  y-axis "Milliseconds" 0 --> 500
  bar [180, 175, 160, 190, 140, 120]
  line [420, 410, 380, 470, 330, 290]
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.XyChart()
    .Title("Response time by release")
    .XAxis("Release", "2.0", "2.1", "2.2", "2.3", "2.4", "2.5")
    .YAxis("Milliseconds", 0, 500)
    .Bar("", 180, 175, 160, 190, 140, 120)
    .Line("", 420, 410, 380, 470, 330, 290);
```

</details>

### Quadrant chart

Points in four fields.

| Light | Dark |
|---|---|
| ![Five ideas by effort and value; search by tag is the one to do now](images/gallery/quadrant-light.svg) | ![The same, dark](images/gallery/quadrant-dark.svg) |

```text
quadrantChart
  title What to do next
  x-axis Little effort --> Much effort
  y-axis Little value --> Much value
  quadrant-1 Plan well
  quadrant-2 Do now
  quadrant-3 Maybe later
  quadrant-4 Leave out
  Search by tag: [0.25, 0.82]
  Phone app: [0.86, 0.88]
  Dark mode: [0.3, 0.42]
  New logo: [0.68, 0.2]
  Export as CSV: [0.18, 0.66]
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Quadrant()
    .Title("What to do next")
    .XAxis("Little effort", "Much effort")
    .YAxis("Little value", "Much value")
    .Quadrants(topRight: "Plan well", topLeft: "Do now", bottomLeft: "Maybe later", bottomRight: "Leave out")
    .Point("Search by tag", 0.25, 0.82)
    .Point("Phone app", 0.86, 0.88)
    .Point("Dark mode", 0.3, 0.42)
    .Point("New logo", 0.68, 0.2)
    .Point("Export as CSV", 0.18, 0.66);
```

</details>

### Radar chart

Several values of a few things, to compare their shapes.

![The skills of a web team and a core team on six axes](images/gallery/radar-light.svg)

![The same, dark](images/gallery/radar-dark.svg)

```text
radar-beta
  title Skills of two teams
  axis code["Code"], test["Testing"], ops["Operations"]
  axis design["Design"], data["Data"], talk["Writing"]
  curve web["Web team"]{8, 6, 4, 9, 3, 7}
  curve core["Core team"]{9, 9, 7, 2, 8, 5}
  max 10
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Radar()
    .Title("Skills of two teams")
    .Axis("code", "Code")
    .Axis("test", "Testing")
    .Axis("ops", "Operations")
    .Axis("design", "Design")
    .Axis("data", "Data")
    .Axis("talk", "Writing")
    .Curve("Web team", 8, 6, 4, 9, 3, 7)
    .Curve("Core team", 9, 9, 7, 2, 8, 5)
    .Range(max: 10);
```

</details>

### Sankey

How much goes from where to where.

| Light | Dark |
|---|---|
| ![Energy from solar and grid through a battery and a house to its uses](images/gallery/sankey-light.svg) | ![The same, dark](images/gallery/sankey-dark.svg) |

```text
sankey-beta

Solar,Battery,4
Solar,House,6
Grid,House,9
Battery,House,3
Battery,Losses,1
House,Heating,8
House,Hot water,4
House,Cooking,2
House,Lights and devices,4
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Sankey()
    .Flow("Solar", "Battery", 4)
    .Flow("Solar", "House", 6)
    .Flow("Grid", "House", 9)
    .Flow("Battery", "House", 3)
    .Flow("Battery", "Losses", 1)
    .Flow("House", "Heating", 8)
    .Flow("House", "Hot water", 4)
    .Flow("House", "Cooking", 2)
    .Flow("House", "Lights and devices", 4);
```

</details>

### Treemap

Parts of a whole, in groups, by size.

![A budget: salaries are the largest box, then rent and cloud](images/gallery/treemap-light.svg)

![The same, dark](images/gallery/treemap-dark.svg)

```text
treemap-beta
"Budget"
  "People"
    "Salaries": 420
    "Courses": 120
  "Tools"
    "Cloud": 95
    "Licences": 80
  "Office"
    "Rent": 110
    "Coffee": 60
```

<details><summary>C#</summary>

```csharp
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Treemap()
    .Group("Budget", budget => budget
        .Group("People", people => people
            .Leaf("Salaries", 420)
            .Leaf("Courses", 120))
        .Group("Tools", tools => tools
            .Leaf("Cloud", 95)
            .Leaf("Licences", 80))
        .Group("Office", office => office
            .Leaf("Rent", 110)
            .Leaf("Coffee", 60)));
```

</details>

## Charts of your own data

Each was drawn with `chart.ToSvg(theme, width: 640, height: 320)` or a size near it.

### Line chart

How a value moves.

![Visitors per month, this year above last year](images/gallery/chart-line-light.svg)

![The same, dark](images/gallery/chart-line-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Visitors per month" };
chart.XAxis.Categories = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug"];
chart.YAxis.Minimum = 0;
chart.Add(ChartKind.Line, "this year", [4200, 4650, 5100, 5900, 6400, 6100, 7200, 7900]);
chart.Add(ChartKind.Line, "last year", [3100, 3300, 3700, 3600, 4100, 4300, 4200, 4800]);
```

### Area chart

A line with the amount below it filled.

![Memory in use over a day, with a dip at noon](images/gallery/chart-area-light.svg)

![The same, dark](images/gallery/chart-area-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Memory in use" };
chart.XAxis.Categories = ["08:00", "09:00", "10:00", "11:00", "12:00", "13:00", "14:00", "15:00"];
chart.YAxis.Unit = "GB";
chart.Add(ChartKind.Area, null, [2.1, 3.4, 5.2, 5.8, 4.1, 5.5, 6.7, 6.2]);
```

### Bar chart

Values side by side.

![Orders of four quarters, web beside phone app](images/gallery/chart-bars-light.svg)

![The same, dark](images/gallery/chart-bars-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Orders per quarter" };
chart.XAxis.Categories = ["Q1", "Q2", "Q3", "Q4"];
chart.Add(ChartKind.Bars, "web", [320, 410, 380, 560]);
chart.Add(ChartKind.Bars, "phone app", [140, 220, 310, 470]);
```

### Stacked bars

Parts and their sum. `ChartStacking.Percent` shows shares instead.

![Tests of six builds: passed, skipped and failed on each other](images/gallery/chart-stacked-light.svg)

![The same, dark](images/gallery/chart-stacked-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Tests per build", Stacking = ChartStacking.Stacked };
chart.XAxis.Categories = ["101", "102", "103", "104", "105", "106"];
chart.Add(ChartKind.Bars, "passed", [410, 425, 398, 440, 452, 460]);
chart.Add(ChartKind.Bars, "skipped", [30, 28, 28, 20, 14, 12]);
chart.Add(ChartKind.Bars, "failed", [12, 4, 41, 9, 3, 0]);
```

### Horizontal bars

The same turned, for long names.

![Build times of four projects; the tests take longest](images/gallery/chart-horizontal-light.svg)

![The same, dark](images/gallery/chart-horizontal-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Time to build", Horizontal = true };
chart.XAxis.Categories = ["Library", "Command line", "Editor", "Tests"];
chart.YAxis.Unit = "s";
chart.Add(ChartKind.Bars, null, [14, 6, 22, 31]);
```

### Step chart

A value that stays until it changes.

![Servers running through a day, up to eight at noon](images/gallery/chart-step-light.svg)

![The same, dark](images/gallery/chart-step-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Servers running" };
chart.XAxis.Title = "Hour of the day";
chart.YAxis.Minimum = 0;
chart.Add(ChartKind.Step, null, [0, 6, 8, 12, 14, 18, 22, 24], [2, 3, 5, 8, 6, 4, 2, 2]);
```

### Scatter chart

Points by two values.

![Downloads by size and time; wireless is slower than cable](images/gallery/chart-scatter-light.svg)

![The same, dark](images/gallery/chart-scatter-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Size and time of 16 downloads" };
chart.XAxis.Title = "Megabytes";
chart.YAxis.Title = "Seconds";
chart.Add(ChartKind.Scatter, "cable", [12, 25, 38, 47, 60, 72, 85, 96], [1.1, 2.0, 3.2, 3.6, 5.1, 5.6, 7.2, 7.7]);
chart.Add(ChartKind.Scatter, "wireless", [10, 22, 35, 44, 58, 70, 82, 94], [2.4, 3.1, 6.0, 5.2, 9.4, 8.1, 12.6, 11.9]);
```

### Histogram

How often each range of values comes up.

![How long 40 requests took; most took 30 to 45 milliseconds](images/gallery/chart-histogram-light.svg)

![The same, dark](images/gallery/chart-histogram-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "How long 40 requests took" };
chart.XAxis.Unit = "ms";
chart.Add(ChartKind.Histogram, null, [
    12, 18, 21, 23, 25, 26, 28, 29, 31, 31, 32, 33, 34, 34, 35, 36, 36, 37, 38, 39,
    40, 41, 41, 42, 43, 44, 45, 47, 48, 50, 52, 54, 57, 59, 63, 66, 71, 78, 86, 97,
]);
```

### Pie of your data

Shares, from two arrays.

![Invoices: 64 paid, 21 open, 9 late and 6 returned](images/gallery/chart-pie-light.svg)

![The same, dark](images/gallery/chart-pie-dark.svg)

```csharp
using Diagramma.Charts;

ChartModel chart = ChartModel.Pie(["Paid", "Open", "Late", "Returned"], [64, 21, 9, 6], "Invoices");
```

### Bars and a line

One chart can mix kinds.

![The rain of a week as bars, and the average as a line](images/gallery/chart-mixed-light.svg)

![The same, dark](images/gallery/chart-mixed-dark.svg)

```csharp
using Diagramma.Charts;

var chart = new ChartModel { Title = "Rain, and the average" };
chart.XAxis.Categories = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
chart.YAxis.Unit = "mm";
chart.Add(ChartKind.Bars, "rain", [4, 0, 11, 7, 2, 0, 9]);
chart.Add(ChartKind.Line, "average", [5, 5, 5, 5, 5, 5, 5]);
```

### Sparkline

A small chart without axes, for a table or a card.

| Light | Dark |
|---|---|
| ![A line that rises](images/gallery/chart-sparkline-light.svg) | ![The same, dark](images/gallery/chart-sparkline-dark.svg) |

```csharp
using Diagramma.Charts;

var chart = new ChartModel { ShowAxes = false, ShowLegend = false };
chart.Add(ChartKind.Line, null, [5, 6, 4, 7, 8, 6, 9, 12, 10, 13, 12, 15]);
```
