using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>A gantt setting statement.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum GanttSettingKind : byte {
    /// <summary>Date format.</summary>
    DateFormat,
    /// <summary>Axis format.</summary>
    AxisFormat,
    /// <summary>Today marker.</summary>
    TodayMarker,
    /// <summary>Excludes.</summary>
    Excludes,
    // Parsed but not rendered:
    /// <summary>Includes.</summary>
    Includes,
    /// <summary>Tick interval.</summary>
    TickInterval,
    /// <summary>Weekday.</summary>
    Weekday,
    /// <summary>Weekend.</summary>
    Weekend,
    /// <summary>Inclusive end dates.</summary>
    InclusiveEndDates,
    /// <summary>Top axis.</summary>
    TopAxis,
    /// <summary>Display mode.</summary>
    DisplayMode,
    /// <summary>Never stored: <c>click</c> becomes a shared <see cref="Click"/> row.</summary>
    Click,
}

/// <summary>What one <c>excludes</c> item names: weekends, a weekday or a date.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum GanttExclusionKind : byte {

    /// <summary>Weekends.</summary>
    Weekends,

    /// <summary>Day.</summary>
    Day,

    /// <summary>Date.</summary>
    Date,

}

/// <summary>How a task's start is given: after the previous task, a date, or <c>after id …</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum GanttStartKind : byte {
    /// <summary>Previous.</summary>
    Previous,
    /// <summary>Date.</summary>
    Date,
    /// <summary>After.</summary>
    After,
    /// <summary>A start Mermaid's schedule rejects: not a date, or a task with more than three fields. The chart is not drawn.</summary>
    Invalid,
}

/// <summary>How a task's end is given: a date, a duration, or <c>until id …</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum GanttEndKind : byte {
    /// <summary>Date.</summary>
    Date,
    /// <summary>Duration.</summary>
    Duration,
    /// <summary>Until.</summary>
    Until,
}

/// <summary>A task's tags: <c>done</c>, <c>active</c>, <c>crit</c>, <c>milestone</c> and <c>vert</c>.</summary>
[Flags]
public enum GanttTags : byte {
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Done.</summary>
    Done = 1,
    /// <summary>Active.</summary>
    Active = 2,
    /// <summary>Critical.</summary>
    Critical = 4,
    /// <summary>Milestone.</summary>
    Milestone = 8,
    /// <summary>A vertical marker across the plot, at the authored start.</summary>
    Vertical = 16,
}

// ----- side-table rows (internal storage) -----

internal struct GanttDiagramData {
    public SourceSpan Keyword;
}

internal struct GanttTextData {
    public SourceSpan Text;
}

internal struct GanttSettingData {
    public SourceSpan Value;
    /// <summary>For calendar dateFormat: the .NET format; empty for Unix dates and null for other settings.</summary>
    public string? Format;
    public GanttDateEncoding DateEncoding;
    public GanttSettingKind Kind;
}

internal struct GanttExclusionData {
    /// <summary>The excluded date (unspecified kind), when <c>Kind</c> is <see cref="GanttExclusionKind.Date"/>.</summary>
    public DateTime Date;
    /// <summary>The excluded weekday, when <c>Kind</c> is <see cref="GanttExclusionKind.Day"/>.</summary>
    public DayOfWeek Day;
    public GanttExclusionKind Kind;
    /// <summary>Parts of <c>Date</c> its format did not read, taken from the chart's clock when it is drawn.</summary>
    internal GanttDateParts Missing;
}

internal struct GanttTaskData {
    public SourceSpan Label;
    public SourceSpan Id;
    public SourceSpan Start;
    public SourceSpan End;
    /// <summary>The start date (unspecified kind) when <see cref="StartKind"/> is <see cref="GanttStartKind.Date"/>.</summary>
    public DateTime StartDate;
    /// <summary>The end date (unspecified kind) when <see cref="EndKind"/> is <see cref="GanttEndKind.Date"/>.</summary>
    public DateTime EndDate;
    public long Duration;
    /// <summary>Calendar months of a <c>M</c> or <c>y</c> duration, added to the start as a calendar does.</summary>
    public int Months;
    public int Ordinal;
    /// <summary>The tags written before the id and dates.</summary>
    public GanttTags Tags;
    /// <summary>How the start is given: after the previous task, a date or <c>after id</c>.</summary>
    public GanttStartKind StartKind;
    /// <summary>How the end is given: a date, a duration or <c>until id …</c>.</summary>
    public GanttEndKind EndKind;
    /// <summary>Parts of <c>StartDate</c> and <c>EndDate</c> the format did not read (read on <see cref="GanttFormats.Reference"/>), taken from the chart's clock when it is drawn.</summary>
    internal GanttDateParts StartMissing, EndMissing;
}

// ----- public handles -----

/// <summary><c>gantt</c>. Children: titles, settings, tasks before the first section, and sections in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttDiagram : ISyntaxNode<GanttDiagram> {
    internal GanttDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<GanttDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The task with this explicit id.</summary>
    public bool TryFindTask(ReadOnlySpan<char> id, out GanttTask task) {
        int row = Node.Document.FindId(id);
        task = row < 0 ? default : new GanttTask(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<GanttDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttDiagram;
    static GanttDiagram ISyntaxNode<GanttDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>section name</c>. Its span runs to its last task, and its children are its tasks.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttSection : ISyntaxNode<GanttSection> {
    internal GanttSection(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The tasks in this section.</summary>
    public SyntaxChildren<GanttTask> Tasks => Node.Children<GanttTask>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<GanttTextData>().Text;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);

    static bool ISyntaxNode<GanttSection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttSection;
    static GanttSection ISyntaxNode<GanttSection>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>dateFormat</c>, <c>axisFormat</c>, <c>todayMarker</c>, <c>excludes</c> (children: <see cref="GanttExclusion"/>), or one of
/// the settings that are parsed but not rendered (<c>includes</c>, <c>tickInterval</c>, <c>weekday</c>, <c>weekend</c>,
/// <c>inclusiveEndDates</c>, <c>topAxis</c>, <c>displayMode</c>). <c>click</c> is a <see cref="Click"/>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttSetting : ISyntaxNode<GanttSetting> {
    internal GanttSetting(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Which <see cref="GanttSettingKind"/> this is.</summary>
    public GanttSettingKind Kind => Node.Data<GanttSettingData>().Kind;
    /// <summary>Everything after the keyword, trimmed; empty for <c>inclusiveEndDates</c> and <c>topAxis</c>.</summary>
    public SourceSpan ValueSpan => Node.Data<GanttSettingData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<GanttSetting>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttSetting;
    static GanttSetting ISyntaxNode<GanttSetting>.Create(SyntaxNode node) => new(node);
}

/// <summary>One entry of <c>excludes</c>: <c>weekends</c>, a day name, or a <c>yyyy-MM-dd</c> date.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttExclusion : ISyntaxNode<GanttExclusion> {
    internal GanttExclusion(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Which <see cref="GanttExclusionKind"/> this is.</summary>
    public GanttExclusionKind Kind => Node.Data<GanttExclusionData>().Kind;
    /// <summary>The excluded weekday, when <c>Kind</c> is <see cref="GanttExclusionKind.Day"/>.</summary>
    public DayOfWeek Day => Node.Data<GanttExclusionData>().Day;
    /// <summary>The excluded date (unspecified kind), when <c>Kind</c> is <see cref="GanttExclusionKind.Date"/>.</summary>
    public DateTime Date => Node.Data<GanttExclusionData>().Date;

    static bool ISyntaxNode<GanttExclusion>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttExclusion;
    static GanttExclusion ISyntaxNode<GanttExclusion>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>label : [tags,] [id,] [start,] end</c>. Tags (<c>done</c>, <c>active</c>, <c>crit</c>, <c>milestone</c>) may appear
/// anywhere in the list. Dates are parsed with the <c>dateFormat</c> in force; durations become ticks. Children: one
/// <see cref="GanttReference"/> per <c>after</c> or <c>until</c> id.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttTask : ISyntaxNode<GanttTask> {
    internal GanttTask(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GanttTaskData Data => ref Node.Data<GanttTaskData>();
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>The explicit id; empty when the task has none.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>True when the id was written.</summary>
    public bool HasId => !IdSpan.IsEmpty;
    /// <summary>The tags written before the id and dates.</summary>
    public GanttTags Tags => Data.Tags;
    /// <summary>How the start is given: after the previous task, a date or <c>after id</c>.</summary>
    public GanttStartKind StartKind => Data.StartKind;
    /// <summary>The start as written; empty for <see cref="GanttStartKind.Previous"/>.</summary>
    public SourceSpan StartSpan => Data.Start;
    /// <summary>The text of <see cref="StartSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Start => Node.Document.Text(StartSpan);
    /// <summary>The start date (unspecified kind) when <see cref="StartKind"/> is <see cref="GanttStartKind.Date"/>. A year, month or day the <c>dateFormat</c> does not have reads as 2000-01-01's; the chart takes them from <see cref="Diagramma.Layout.PixelLayoutOptions.Now"/>, as Mermaid takes them from now.</summary>
    public DateTime StartDate => Data.StartDate;
    /// <summary>How the end is given: a date, a duration or <c>until id</c>.</summary>
    public GanttEndKind EndKind => Data.EndKind;
    /// <summary>Where <see cref="End"/> is written in the source.</summary>
    public SourceSpan EndSpan => Data.End;
    /// <summary>The text of <see cref="EndSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> End => Node.Document.Text(EndSpan);
    /// <summary>The end date (unspecified kind) when <see cref="EndKind"/> is <see cref="GanttEndKind.Date"/>; read as <see cref="StartDate"/> is.</summary>
    public DateTime EndDate => Data.EndDate;
    /// <summary>The duration when <see cref="EndKind"/> is <see cref="GanttEndKind.Duration"/> and <see cref="DurationMonths"/> is 0: days and weeks are whole days, rounded half up as Mermaid rounds them. Zero for an end Mermaid cannot read; the written unit is in <c>EndSpan</c>.</summary>
    public TimeSpan Duration => new(Data.Duration);
    /// <summary>The calendar months of a <c>M</c> or <c>y</c> duration (a year is 12), added to the start as a calendar adds them; else 0.</summary>
    public int DurationMonths => Data.Months;

    static bool ISyntaxNode<GanttTask>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttTask;
    static GanttTask ISyntaxNode<GanttTask>.Create(SyntaxNode node) => new(node);
}

/// <summary>A task id named by <c>after</c> (a start dependency) or <c>until</c> (the end); its span is the id.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GanttReference : ISyntaxNode<GanttReference> {
    internal GanttReference(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Node.Span;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Text;
    /// <summary>True for <c>until</c>, false for <c>after</c>.</summary>
    public bool IsUntil => Node.Row.Flags != 0;

    static bool ISyntaxNode<GanttReference>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GanttReference;
    static GanttReference ISyntaxNode<GanttReference>.Create(SyntaxNode node) => new(node);
}
