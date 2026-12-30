using System.Linq;
using System.Runtime.CompilerServices;

namespace Diagramma.Mermaid;

/// <summary>Builds a timeline: periods in order, each with what happened in it. Start with <see cref="MermaidDiagram.Timeline"/>.</summary>
/// <remarks>
/// Each section has a builder of its own. Periods that are added to the timeline itself stand before all sections, because Mermaid
/// has no end of a section.
/// </remarks>
/// <example><code>
/// var history = MermaidDiagram.Timeline()
///     .Period("2004", "Facebook", "Google")
///     .Period("2005", "YouTube");
/// Console.WriteLine(history.ToMermaid());
/// </code></example>
public sealed class TimelineBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, ownFirst: true);
    private readonly TimelineBuilder _timeline;
    private List<TimelineBuilder?>? _sections;

    internal TimelineBuilder(DiagramDirection direction) : base(direction switch {
        DiagramDirection.LeftToRight => "timeline\n",
        DiagramDirection.TopToBottom => "timeline TD\n",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "A timeline runs from left to right or from top to bottom."),
    }, s_syntax) => _timeline = this;

    private TimelineBuilder(TimelineBuilder timeline, int container) : base(timeline.Source) {
        _timeline = timeline;
        Container = container;
    }

    /// <summary>Adds a period.</summary>
    /// <param name="name">What it is called, such as a year. Another period may have the same name.</param>
    /// <param name="events">What happened in it, in order.</param>
    [OverloadResolutionPriority(1)] // for a period without events
    public TimelineBuilder Period(MermaidLabel name, params ReadOnlySpan<string> events) {
        ArgumentNullException.ThrowIfNull(name.Text, nameof(name));
        foreach (string text in events)
            ArgumentNullException.ThrowIfNull(text, nameof(events));
        SourceText output = Begin(name);
        foreach (string text in events)
            Event(output, text);
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Period(MermaidLabel, ReadOnlySpan{string})"/>
    public TimelineBuilder Period(MermaidLabel name, params string[] events) {
        ArgumentNullException.ThrowIfNull(events);
        return Period(name, new ReadOnlySpan<string>(events));
    }

    /// <summary>Adds a period where markdown stands in an event.</summary>
    /// <param name="name">What it is called, such as a year. Another period may have the same name.</param>
    /// <param name="events">What happened in it, in order: texts or <see cref="MermaidLabel.Markdown"/>.</param>
    public TimelineBuilder Period(MermaidLabel name, params ReadOnlySpan<MermaidLabel> events) {
        ArgumentNullException.ThrowIfNull(name.Text, nameof(name));
        foreach (MermaidLabel text in events)
            ArgumentNullException.ThrowIfNull(text.Text, nameof(events));
        SourceText output = Begin(name);
        foreach (MermaidLabel text in events)
            Event(output, text);
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Period(MermaidLabel, ReadOnlySpan{MermaidLabel})"/>
    public TimelineBuilder Period(MermaidLabel name, params MermaidLabel[] events) {
        ArgumentNullException.ThrowIfNull(events);
        return Period(name, new ReadOnlySpan<MermaidLabel>(events));
    }

    /// <summary>Adds a period for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">What an item's period is called.</param>
    /// <param name="events">What happened in it, in order.</param>
    public TimelineBuilder Periods<T>(IEnumerable<T> items, Func<T, string> name, Func<T, IEnumerable<string>> events) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(events);
        foreach (T item in items)
            Period(name(item), events(item).ToArray()); // the caller's code may add to the diagram while it is enumerated
        return this;
    }

    /// <summary>Adds a section, or goes on with the one that has this title.</summary>
    /// <param name="title">Its title.</param>
    /// <param name="content">Adds its periods.</param>
    public TimelineBuilder Section(string title, Action<TimelineBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InSection(title));
        return this;
    }

    /// <summary>Adds a section for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="title">The title of an item's section.</param>
    /// <param name="content">Adds the periods of an item's section.</param>
    public TimelineBuilder Sections<T>(IEnumerable<T> items, Func<T, string> title, Action<TimelineBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InSection(title(item)), item);
        return this;
    }

    /// <summary>The builder of a section, which is added if there is none with this title. What is added there stands in it.</summary>
    /// <param name="title">Its title.</param>
    /// <exception cref="InvalidOperationException">This is a section itself.</exception>
    public TimelineBuilder InSection(string title) {
        ArgumentNullException.ThrowIfNull(title);
        int section = Source.Section(Container, title, title, TextPlace.Timeline);
        return BuilderParts.Open(ref _timeline._sections, _timeline, section, static (timeline, part) => new TimelineBuilder(timeline, part));
    }

    private SourceText Begin(MermaidLabel name) {
        SourceText output = Source.Containers.Line(Container);
        SourceWriter.Label(output, name, TextPlace.Timeline);
        return output;
    }

    private static void Event(SourceText output, MermaidLabel text) {
        output.Write(" : ");
        SourceWriter.Label(output, text, TextPlace.TimelineEvent);
    }
}
