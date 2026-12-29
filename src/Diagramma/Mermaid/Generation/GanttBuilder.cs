using System.Buffers;
using Diagramma.Mermaid.Diagrams.Gantt;

namespace Diagramma.Mermaid;

/// <summary>When a task of a Gantt chart starts: at a time, or after other tasks.</summary>
/// <remarks>A <see cref="DateTime"/> or <see cref="DateOnly"/> can be given where a start is expected.</remarks>
public readonly struct GanttStart {
    internal DateTime Time { get; private init; }
    internal string[]? Tasks { get; private init; }

    /// <summary>When the last of some tasks ends.</summary>
    /// <param name="names">The names of the tasks, which may be added later.</param>
    public static GanttStart After(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        if (names.Length == 0)
            throw new ArgumentException("Name at least one task.", nameof(names));
        foreach (string name in names)
            ArgumentNullException.ThrowIfNull(name, nameof(names));
        return new() { Tasks = names };
    }

    /// <summary>At a time.</summary>
    public static implicit operator GanttStart(DateTime time) => new() { Time = time };

    /// <summary>At the beginning of a day.</summary>
    public static implicit operator GanttStart(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);
}

/// <summary>Builds a Gantt chart: tasks along a time axis, in sections. Start with <see cref="MermaidDiagram.Gantt"/>.</summary>
/// <remarks>
/// Tasks are known by their name. Each section has a builder of its own, and the one a task is added with decides where it stands;
/// tasks that are added to the chart itself stand above all sections, because Mermaid has no end of a section.
/// </remarks>
public sealed class GanttBuilder : MermaidBuilder {
    private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
    private static readonly SourceSyntax s_syntax = new(ownFirst: true, words: ["done", "active", "crit", "milestone", "vert", "after", "until"]);
    private static readonly SearchValues<char> s_formatLetters = SearchValues.Create("%ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ./,-");
    private readonly GanttBuilder _chart;
    private List<GanttBuilder>? _sections;
    private bool _hasExcluded;

    internal GanttBuilder() : base("gantt\ndateFormat YYYY-MM-DD HH:mm:ss\n", s_syntax) => _chart = this;

    private GanttBuilder(GanttBuilder chart, int container) : base(chart.Source) {
        _chart = chart;
        Container = container;
    }

    /// <summary>Adds a task with a length.</summary>
    /// <param name="name">The name that other tasks use, which is also what it shows.</param>
    /// <param name="start">When it starts: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <param name="length">How long it takes.</param>
    /// <param name="tags">How far or how important it is, which decides its colour.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Task(string name, GanttStart start, TimeSpan length, GanttTags tags = GanttTags.None) => Task(name, name, start, length, tags);

    /// <summary>Adds a task with a length that does not show its name.</summary>
    /// <param name="name">The name that other tasks use.</param>
    /// <param name="label">What it shows.</param>
    /// <param name="start">When it starts: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <param name="length">How long it takes.</param>
    /// <param name="tags">How far or how important it is, which decides its colour.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Task(string name, string label, GanttStart start, TimeSpan length, GanttTags tags = GanttTags.None) {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, TimeSpan.Zero);
        WriteLength(Begin(name, label, start, tags), length);
        return this;
    }

    /// <summary>Adds a task with an end.</summary>
    /// <param name="name">The name that other tasks use, which is also what it shows.</param>
    /// <param name="start">When it starts: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <param name="end">When it ends.</param>
    /// <param name="tags">How far or how important it is, which decides its colour.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Task(string name, GanttStart start, DateTime end, GanttTags tags = GanttTags.None) => Task(name, name, start, end, tags);

    /// <summary>Adds a task with an end that does not show its name.</summary>
    /// <param name="name">The name that other tasks use.</param>
    /// <param name="label">What it shows.</param>
    /// <param name="start">When it starts: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <param name="end">When it ends.</param>
    /// <param name="tags">How far or how important it is, which decides its colour.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Task(string name, string label, GanttStart start, DateTime end, GanttTags tags = GanttTags.None) {
        CheckTime(end, nameof(end));
        if (start.Tasks is null && end < start.Time)
            throw new ArgumentOutOfRangeException(nameof(end), end, $"The task '{name}' would end before it starts.");
        SourceText output = Begin(name, label, start, tags);
        WriteTime(output, end);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a milestone, drawn as a diamond.</summary>
    /// <param name="name">The name that other tasks use, which is also what it shows.</param>
    /// <param name="start">When it is: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Milestone(string name, GanttStart start) => Task(name, name, start, TimeSpan.Zero, GanttTags.Milestone);

    /// <summary>Adds a milestone that does not show its name.</summary>
    /// <param name="name">The name that other tasks use.</param>
    /// <param name="label">What it shows.</param>
    /// <param name="start">When it is: a <see cref="DateTime"/>, a <see cref="DateOnly"/> or <see cref="GanttStart.After"/>.</param>
    /// <exception cref="ArgumentException">There is a task with this name already.</exception>
    public GanttBuilder Milestone(string name, string label, GanttStart start) => Task(name, label, start, TimeSpan.Zero, GanttTags.Milestone);

    /// <summary>Adds a task for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's task, which is also what it shows.</param>
    /// <param name="start">When it starts.</param>
    /// <param name="length">How long it takes.</param>
    /// <param name="tags">How far or how important it is.</param>
    public GanttBuilder Tasks<T>(IEnumerable<T> items, Func<T, string> name, Func<T, GanttStart> start, Func<T, TimeSpan> length, Func<T, GanttTags>? tags = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(length);
        foreach (T item in items)
            Task(name(item), start(item), length(item), tags?.Invoke(item) ?? GanttTags.None);
        return this;
    }

    /// <summary>Adds a section with the tasks that <paramref name="content"/> adds, or goes on with the one of this title.</summary>
    /// <param name="title">The title.</param>
    /// <param name="content">Adds the tasks in it, with the builder it is given.</param>
    public GanttBuilder Section(string title, Action<GanttBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InSection(title));
        return this;
    }

    /// <summary>Adds a section for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="title">The title of an item's section.</param>
    /// <param name="content">Adds the tasks in it, with the builder it is given.</param>
    public GanttBuilder Sections<T>(IEnumerable<T> items, Func<T, string> title, Action<GanttBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InSection(title(item)), item);
        return this;
    }

    /// <summary>The builder of a section, which is added if there is none of this title. It can be kept in a variable and used at any time.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The section's builder, not this one.</returns>
    public GanttBuilder InSection(string title) {
        ArgumentNullException.ThrowIfNull(title);
        if (Container != 0)
            throw new InvalidOperationException("A section cannot stand in another section.");
        string key = "section " + title; // a task may have the same name
        ref NameEntry entry = ref Source.Names.Use(key);
        if (entry.Number == 0) {
            entry = ref Source.Names.Declare(key);
            entry.Number = Source.Containers.Add(0, title);
            SourceText output = Source.Elements;
            output.Write("section ");
            SourceWriter.Text(output, title.Length == 0 ? " " : title, TextPlace.Gantt);
            output.Write('\n');
            Source.Containers.EndHead();
        }
        List<GanttBuilder> sections = _chart._sections ??= [];
        while (sections.Count < entry.Number)
            sections.Add(new GanttBuilder(_chart, sections.Count + 1));
        return sections[entry.Number - 1];
    }

    /// <summary>Leaves out days on which nobody works, so that a task which spans them takes longer. Call it once.</summary>
    /// <param name="weekends">Whether to leave out Saturdays and Sundays.</param>
    /// <param name="days">Other days, such as holidays.</param>
    public GanttBuilder Exclude(bool weekends, params ReadOnlySpan<DateOnly> days) {
        if (_chart._hasExcluded)
            throw new InvalidOperationException("Mermaid reads only one list of days that are left out. Give all of them in one call.");
        if (!weekends && days.IsEmpty)
            return this;
        SourceText output = Source.Tail;
        _chart._hasExcluded = true;
        output.Write("excludes ");
        if (weekends)
            output.Write("weekends");
        Span<char> text = stackalloc char[10];
        for (int index = 0; index < days.Length; index++) {
            if (weekends || index > 0)
                output.Write(", ");
            _ = days[index].TryFormat(text, out int written, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            output.Write(text[..written]);
        }
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Exclude(bool, ReadOnlySpan{DateOnly})"/>
    public GanttBuilder Exclude(bool weekends, params DateOnly[] days) {
        ArgumentNullException.ThrowIfNull(days);
        return Exclude(weekends, new ReadOnlySpan<DateOnly>(days));
    }

    /// <summary>Sets how the axis writes dates.</summary>
    /// <param name="format">
    /// In the letters of Mermaid's <c>axisFormat</c>, such as <c>%d %b</c>: letters, digits, blanks and the signs <c>% . / , -</c>.
    /// </param>
    public GanttBuilder AxisFormat(string format) {
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        if (format.AsSpan().IndexOfAnyExcept(s_formatLetters) is >= 0 and int at)
            throw new ArgumentException($"A date format cannot have '{ControlText.Visible(format[at].ToString())}'.", nameof(format));
        Source.Tail.Write("axisFormat ");
        Source.Tail.Write(format);
        Source.Tail.Write('\n');
        return this;
    }

    /// <summary>Makes a task a link.</summary>
    /// <param name="name">The task.</param>
    /// <param name="url">
    /// Where it leads. It is checked as the SVG writer checks links: an address that is not http, https, mailto or relative,
    /// such as <c>javascript:</c> in any spelling or encoding, is written as <c>about:blank</c>, as Mermaid's own sanitizer does.
    /// </param>
    /// <remarks>A Gantt chart has no tooltip or target for a link.</remarks>
    public GanttBuilder Link(string name, string url) {
        ArgumentNullException.ThrowIfNull(url);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Tail;
        output.Write("click ");
        output.Write(id);
        output.Write(" href ");
        SourceLinks.Quoted(output, url);
        output.Write('\n');
        return this;
    }

    private protected override string Missing => "with Task or Milestone.";

    private protected override void Start() => _hasExcluded = false;

    /// <summary>Writes a task up to its end.</summary>
    private SourceText Begin(string name, string label, GanttStart start, GanttTags tags) {
        const GanttTags All = GanttTags.Done | GanttTags.Active | GanttTags.Critical | GanttTags.Milestone | GanttTags.Vertical;
        ArgumentNullException.ThrowIfNull(label);
        if ((tags & ~All) != 0)
            throw new ArgumentOutOfRangeException(nameof(tags));
        if (start.Tasks is null)
            CheckTime(start.Time, nameof(start));
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        SourceWriter.Text(output, label.Length == 0 ? " " : label, TextPlace.Gantt);
        output.Write(" :");
        WriteTag(output, tags, GanttTags.Done, "done, ");
        WriteTag(output, tags, GanttTags.Active, "active, ");
        WriteTag(output, tags, GanttTags.Critical, "crit, ");
        WriteTag(output, tags, GanttTags.Milestone, "milestone, ");
        WriteTag(output, tags, GanttTags.Vertical, "vert, ");
        output.Write(id);
        output.Write(", ");
        if (start.Tasks is null)
            WriteTime(output, start.Time);
        else {
            output.Write("after");
            foreach (string task in start.Tasks) {
                string other = Source.Names.Use(task).Id!;
                output.Write(' ');
                output.Write(other);
            }
        }
        output.Write(", ");
        return output;
    }

    private static void WriteTag(SourceText output, GanttTags tags, GanttTags tag, string text) {
        if ((tags & tag) != 0)
            output.Write(text);
    }

    private static void CheckTime(DateTime time, string parameter) {
        // Mermaid's date library reads a year before 100 as one of the last century.
        if (time.Year < 100)
            throw new ArgumentOutOfRangeException(parameter, time, "Give a time, or After with the name of a task.");
    }

    private static void WriteTime(SourceText output, DateTime time) {
        Span<char> text = stackalloc char[TimeFormat.Length];
        _ = time.TryFormat(text, out int written, TimeFormat, CultureInfo.InvariantCulture);
        output.Write(text[..written]);
    }

    /// <summary>The length in the largest unit that holds it, such as <c>3d</c> or <c>90m</c>.</summary>
    private static void WriteLength(SourceText output, TimeSpan length) {
        (long unit, string name) = length.Ticks switch {
            var ticks when ticks % TimeSpan.TicksPerDay == 0 => (TimeSpan.TicksPerDay, "d\n"),
            var ticks when ticks % TimeSpan.TicksPerHour == 0 => (TimeSpan.TicksPerHour, "h\n"),
            var ticks when ticks % TimeSpan.TicksPerMinute == 0 => (TimeSpan.TicksPerMinute, "m\n"),
            var ticks when ticks % TimeSpan.TicksPerSecond == 0 => (TimeSpan.TicksPerSecond, "s\n"),
            _ => (TimeSpan.TicksPerMillisecond, "ms\n"),
        };
        Span<char> digits = stackalloc char[20];
        _ = (length.Ticks / unit).TryFormat(digits, out int written, provider: CultureInfo.InvariantCulture);
        output.Write(digits[..written]);
        output.Write(name);
    }
}
