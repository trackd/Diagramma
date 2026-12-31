using System.Buffers;
using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Pie;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A pie chart as C#: its slices.</summary>
internal sealed class CSharpPie(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.PieChart}({(Model.Diagram.As<PieDiagram>().HasShowData ? Named(CSharpNames.ShowValues, "true") : "")})";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            Comments(node);
            if (node.Kind != SyntaxKind.PieSlice) {
                TryShared(node);
                continue;
            }
            PieSlice slice = node.As<PieSlice>();
            string written = slice.GetLabelText(), label = Decode(written);
            if (IsKnown(label) || IsMarkup(written))
                Raw(node.Text, "Slice takes each label once, as plain text: Raw has the others.");
            else
                Code.Call(CSharpNames.Slice, Text(label), CSharpText.Number(slice.Value));
            AddName(label);
        }
    }
}

/// <summary>A chart with two axes as C#: the axes, then the series.</summary>
internal sealed class CSharpXyChart(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.XyChart}({(Model.Diagram.As<CartesianDiagram>().IsHorizontal ? Named(CSharpNames.Horizontal, "true") : "")})";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        SyntaxNode across = default, up = default;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.CartesianAxis)
                (across, up) = node.As<CartesianAxis>().Axis == CartesianAxisKind.X ? (node, up) : (across, node);
        }
        Axis(across);
        Axis(up);
        int series = 0;
        bool isRaw = false;
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.CartesianSeries)
                Series(node.As<CartesianSeries>(), series++, ref isRaw);
            else
                TryShared(node);
        }
    }

    private void Axis(SyntaxNode node) {
        if (node.IsDefault)
            return;
        Comments(node);
        CartesianAxis axis = node.As<CartesianAxis>();
        string call = axis.Axis == CartesianAxisKind.X ? CSharpNames.XAxis : CSharpNames.YAxis;
        var arguments = new List<string?> { Text(Decode(axis.Title)) };
        if (axis.Form == CartesianAxisForm.Range)
            arguments.AddRange([CSharpText.Number(axis.Minimum), CSharpText.Number(axis.Maximum)]);
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.CartesianCategory)
                arguments.Add(Text(Decode(child.As<CartesianCategory>().Text)));
        }
        Code.Call(call, arguments.ToArray());
    }

    // The order of the series gives them their colours, so all behind one in Raw are there too.
    private void Series(CartesianSeries series, int index, ref bool isRaw) {
        Comments(series.Node);
        var arguments = new List<string?> { Text(Decode(series.Name)) };
        bool hasLabels = false;
        foreach (CartesianValue value in series.Values) {
            hasLabels |= value.TryGetLabel(out _);
            arguments.Add(CSharpText.Number(value.Value));
        }
        isRaw |= hasLabels && index > 0;
        if (isRaw) {
            Raw(series.Node.Text, "A value has no label of its own in the builder: Raw has the series from the first one with labels on.");
            return;
        }
        if (hasLabels)
            Code.Lost("The labels of the values in the first series.");
        Code.Call(series.Kind == CartesianSeriesKind.Bar ? CSharpNames.Bar : CSharpNames.Line, arguments.ToArray());
    }
}

/// <summary>A Gantt chart as C#: the tasks in their sections, then what the chart says of its axis and its free days.</summary>
internal sealed class CSharpGantt(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    // What AxisFormat takes; it refuses a colon.
    private static readonly SearchValues<char> FormatLetters = SearchValues.Create("%ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ./,-");
    // The name of each task, which is its id or else its label.
    private readonly Dictionary<SyntaxNode, string> _tasks = [];
    private readonly Dictionary<string, GanttTask> _byId = new(StringComparer.Ordinal);
    private bool _hasYear, _hasMonth, _hasDay;

    protected override string Factory => $"{CSharpNames.Gantt}()";

    protected override (string Before, string After) IdBetween => (" :", ",");

    protected override string Declare(List<string> names, Func<int, string> label) {
        GanttBuilder builder = MermaidDiagram.Gantt();
        for (int i = 0; i < names.Count; i++)
            builder.Task(names[i], label(i), new DateTime(2000, 1, 1), TimeSpan.Zero);
        return builder.ToMermaid();
    }

    protected override void Write() {
        string format = "YYYY-MM-DD";
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.GanttSetting && node.As<GanttSetting>() is { Kind: GanttSettingKind.DateFormat } setting) {
                format = setting.Value.ToString();
            }
            else if (node.Kind == SyntaxKind.GanttTask && node.As<GanttTask>() is { HasId: true } task) {
                _tasks[node] = task.Id.ToString();
                _byId.TryAdd(task.Id.ToString(), task);
            }
        }
        // A time stamp or a whole date in one letter has all of them.
        bool isWhole = format.AsSpan().ContainsAny("xXLl");
        (_hasYear, _hasMonth, _hasDay) = (isWhole || format.Contains('Y', StringComparison.Ordinal), isWhole || format.Contains('M', StringComparison.Ordinal), isWhole || format.Contains('D', StringComparison.Ordinal));
        Tasks();
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.GanttSetting)
                Setting(node.As<GanttSetting>());
            else
                TryShared(node);
        }
    }

    private void Tasks() {
        var sections = new HashSet<string>(StringComparer.Ordinal);
        string? previous = null;
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.GanttTask) {
                previous = Task(node.As<GanttTask>(), previous);
            }
            else if (node.Kind == SyntaxKind.GanttSection) {
                string name = Decode(node.As<GanttSection>().Name);
                if (!sections.Add(name))
                    Code.Note($"There are two sections {name}: the builder draws them as one.");
                Comments(node);
                Code.Open(CSharpNames.Section, "section", Text(name));
                foreach (SyntaxNode child in node.Children()) {
                    if (child.Kind == SyntaxKind.GanttTask)
                        previous = Task(child.As<GanttTask>(), previous);
                }
                Code.Close();
            }
        }
    }

    private string Task(GanttTask task, string? previous) {
        Comments(task.Node);
        string label = Decode(task.Label);
        if (!_tasks.TryGetValue(task.Node, out string? name)) {
            name = label;
            for (int i = 2; IsKnown(name) || _byId.ContainsKey(name); i++)
                name = string.Create(CultureInfo.InvariantCulture, $"{label} {i}");
        }
        AddName(name);
        string shown = name == label ? "" : Text(label), start = Start(task, previous);
        if (task is { Tags: GanttTags.Milestone, EndKind: GanttEndKind.Duration, DurationMonths: 0 } && task.Duration == TimeSpan.Zero)
            Code.Call(CSharpNames.Milestone, Text(name), shown, start);
        else
            Code.Call(CSharpNames.Task, Text(name), shown, start, End(task, name), task.Tags == GanttTags.None ? null : Tags(task.Tags));
        return name;
    }

    private string Start(GanttTask task, string? previous) {
        if (task.StartKind == GanttStartKind.Date)
            return Date(task.StartDate);
        var names = new List<string>();
        foreach (SyntaxNode child in task.Node.Children()) {
            if (child.Kind == SyntaxKind.GanttReference && child.As<GanttReference>() is { IsUntil: false } reference)
                names.Add(Text(reference.Id.ToString()));
        }
        if (names.Count == 0 && previous is not null)
            names.Add(Text(previous));
        return names.Count == 0 ? "DateTime.Today" : $"{CSharpNames.After}({string.Join(", ", names)})";
    }

    private string End(GanttTask task, string name) {
        switch (task.EndKind) {
            case GanttEndKind.Date:
                return Date(task.EndDate);
            case GanttEndKind.Duration when task.DurationMonths == 0:
                return Length(task.Duration);
            case GanttEndKind.Duration when task.StartKind == GanttStartKind.Date && _hasYear:
                Code.Note("A task has no length in months or years in the builder: the program has the day it ends.");
                return Date(task.StartDate.AddMonths(task.DurationMonths));
        }
        foreach (SyntaxNode child in task.Node.Children()) {
            if (child.Kind == SyntaxKind.GanttReference && child.As<GanttReference>() is { IsUntil: true } reference
                && _byId.TryGetValue(reference.Id.ToString(), out GanttTask other) && other.StartKind == GanttStartKind.Date) {
                Code.Note("A task cannot last until another one starts in the builder: the program has the time that is.");
                return Date(other.StartDate);
            }
        }
        Code.Lost($"The end of {name}, which the builder has no call for: here it takes a day.");
        return Length(TimeSpan.FromDays(1));
    }

    /// <summary>A date; what the format of the source leaves out is today's, as Mermaid has it.</summary>
    private string Date(DateTime date) {
        string year = _hasYear ? date.Year.ToString(CultureInfo.InvariantCulture) : "DateTime.Today.Year";
        string time = date.TimeOfDay == TimeSpan.Zero ? "" : string.Create(CultureInfo.InvariantCulture, $", {date.Hour}, {date.Minute}, {date.Second}");
        if (!_hasYear && !_hasMonth && !_hasDay)
            return time.Length == 0 ? "DateTime.Today" : $"DateTime.Today.Add(new TimeSpan({time[2..]}))";
        return string.Create(CultureInfo.InvariantCulture, $"new DateTime({year}, {date.Month}, {date.Day}{time})");
    }

    private static string Length(TimeSpan length) {
        if (length == TimeSpan.Zero)
            return "TimeSpan.Zero";
        (string unit, double count) = length switch {
            _ when length.Ticks % TimeSpan.TicksPerDay == 0 => ("FromDays", length.TotalDays),
            _ when length.Ticks % TimeSpan.TicksPerHour == 0 => ("FromHours", length.TotalHours),
            _ when length.Ticks % TimeSpan.TicksPerMinute == 0 => ("FromMinutes", length.TotalMinutes),
            _ => ("FromSeconds", length.TotalSeconds),
        };
        return $"TimeSpan.{unit}({CSharpText.Number(count)})";
    }

    private static string Tags(GanttTags tags) {
        var parts = new List<string>();
        foreach (GanttTags tag in (GanttTags[])[GanttTags.Done, GanttTags.Active, GanttTags.Critical, GanttTags.Milestone, GanttTags.Vertical]) {
            if ((tags & tag) != 0)
                parts.Add(Of(tag));
        }
        return string.Join(" | ", parts);
    }

    private void Setting(GanttSetting setting) {
        Comments(setting.Node);
        const string Others = "The builder has no call for some settings, such as tickInterval and todayMarker: Raw has them.";
        switch (setting.Kind) {
            case GanttSettingKind.DateFormat:
                break; // the builder has its own, and the program has dates
            case GanttSettingKind.AxisFormat when !setting.Value.IsWhiteSpace() && !setting.Value.ContainsAnyExcept(FormatLetters):
                Code.Call(CSharpNames.AxisFormat, Text(setting.Value.ToString()));
                break;
            case GanttSettingKind.Excludes or GanttSettingKind.Includes:
                Days(setting);
                break;
            default:
                Raw(setting.Node.Text, Others);
                break;
        }
    }

    /// <summary>The days in the words that hold with every date format.</summary>
    private void Days(GanttSetting setting) {
        var days = new List<string?>();
        var written = new List<string>();
        bool weekends = false, others = setting.Kind == GanttSettingKind.Includes;
        foreach (SyntaxNode child in setting.Node.Children()) {
            if (child.Kind != SyntaxKind.GanttExclusion)
                continue;
            GanttExclusion day = child.As<GanttExclusion>();
            weekends |= day.Kind == GanttExclusionKind.Weekends;
            others |= day.Kind == GanttExclusionKind.Day;
            written.Add(day.Kind switch {
                GanttExclusionKind.Weekends => "weekends",
                GanttExclusionKind.Day => day.Day.ToString().ToLowerInvariant(),
                _ => day.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
            if (day.Kind == GanttExclusionKind.Date)
                days.Add(string.Create(CultureInfo.InvariantCulture, $"new DateOnly({day.Date.Year}, {day.Date.Month}, {day.Date.Day})"));
        }
        if (written.Count == 0)
            return;
        if (others) {
            Raw($"{(setting.Kind == GanttSettingKind.Includes ? "includes" : "excludes")} {string.Join(", ", written)}", "Exclude takes weekends and dates: Raw has days of the week and what is included.");
        }
        else {
            days.Insert(0, $"{CSharpNames.Weekends}: {(weekends ? "true" : "false")}");
            Code.Call(CSharpNames.Exclude, days.ToArray());
        }
    }
}
