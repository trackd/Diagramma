using System.Buffers;
using Diagramma.Mermaid.Diagrams.Mindmap;

namespace Diagramma.Mermaid;

/// <summary>Builds a mindmap: topics around one in the middle. Start with <see cref="MermaidDiagram.Mindmap"/>.</summary>
/// <remarks>
/// Nothing refers to a topic, so every call adds one, also when there is one with the same text. To go on with a topic later, keep
/// the builder that <see cref="InTopic"/> returns.
/// </remarks>
/// <example><code>
/// var map = MermaidDiagram.Mindmap("Product")
///     .Topic("Shop", shop =&gt; shop.Topics("Search", "Cart"))
///     .Topic("Stock");
/// Console.WriteLine(map.ToMermaid());
/// </code></example>
public sealed class MindmapBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, depth: 1, indentNests: true);
    private static readonly SearchValues<char> s_iconLetters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 -_:");
    private readonly MindmapBuilder _map;
    private readonly MermaidLabel _root;
    private readonly MindmapNodeShape _shape;
    private readonly string? _icon;
    private List<MindmapBuilder?>? _topics;

    internal MindmapBuilder(MermaidLabel root, MindmapNodeShape shape, string? icon) : base("mindmap\n", s_syntax) {
        Check(root, shape, icon);
        (_map, _root, _shape, _icon) = (this, root, shape, icon);
        Start();
    }

    private MindmapBuilder(MindmapBuilder map, int container) : base(map.Source) {
        _map = map;
        Container = container;
    }

    /// <summary>Adds a topic.</summary>
    /// <param name="text">What it shows.</param>
    /// <param name="shape">Its shape.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome: <c>fa fa-book</c>. None when left out.</param>
    public MindmapBuilder Topic(MermaidLabel text, MindmapNodeShape shape = MindmapNodeShape.Default, string? icon = null) {
        Check(text, shape, icon);
        Write(Source.Containers.Line(Container), text, shape);
        if (icon is not null)
            WriteIcon(Source.Containers.Line(Container), icon);
        return this;
    }

    /// <summary>Adds a topic with topics around it.</summary>
    /// <param name="text">What it shows.</param>
    /// <param name="topics">Adds the topics around it.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome: <c>fa fa-book</c>. None when left out.</param>
    public MindmapBuilder Topic(MermaidLabel text, Action<MindmapBuilder> topics, string? icon = null) => Topic(text, MindmapNodeShape.Default, topics, icon);

    /// <summary>Adds a topic of some shape with topics around it.</summary>
    /// <param name="text">What it shows.</param>
    /// <param name="shape">Its shape.</param>
    /// <param name="topics">Adds the topics around it.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome: <c>fa fa-book</c>. None when left out.</param>
    public MindmapBuilder Topic(MermaidLabel text, MindmapNodeShape shape, Action<MindmapBuilder> topics, string? icon = null) {
        ArgumentNullException.ThrowIfNull(topics);
        topics(InTopic(text, shape, icon));
        return this;
    }

    /// <summary>Adds a topic and returns its builder, for topics that are added around it in a loop or later.</summary>
    /// <param name="text">What it shows.</param>
    /// <param name="shape">Its shape.</param>
    /// <param name="icon">The classes of an icon from a font such as Font Awesome: <c>fa fa-book</c>. None when left out.</param>
    public MindmapBuilder InTopic(MermaidLabel text, MindmapNodeShape shape = MindmapNodeShape.Default, string? icon = null) {
        Check(text, shape, icon);
        int topic = Source.Containers.Add(Container, text.Text);
        Write(Source.Elements, text, shape);
        if (icon is not null)
            WriteIcon(Source.Containers.HeadLine(), icon);
        Source.Containers.EndHead();
        return BuilderParts.Open(ref _map._topics, _map, topic, static (map, part) => new MindmapBuilder(map, part));
    }

    /// <summary>Adds a topic for each text.</summary>
    /// <param name="texts">What they show.</param>
    public MindmapBuilder Topics(params ReadOnlySpan<string> texts) {
        foreach (string text in texts)
            Topic(text);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Topics(ReadOnlySpan{string})"/>
    public MindmapBuilder Topics(params string[] texts) {
        ArgumentNullException.ThrowIfNull(texts);
        return Topics(new ReadOnlySpan<string>(texts));
    }

    /// <summary>Adds a topic for each item, and for the items below it if there are any.</summary>
    /// <param name="items">The items.</param>
    /// <param name="text">What an item's topic shows.</param>
    /// <param name="children">The items around an item, or null for none.</param>
    public MindmapBuilder Topics<T>(IEnumerable<T> items, Func<T, string> text, Func<T, IEnumerable<T>?>? children = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        foreach (T item in items) {
            if (children?.Invoke(item) is { } below)
                InTopic(text(item)).Topics(below, text, children);
            else
                Topic(text(item));
        }
        return this;
    }

    private protected override void Start() {
        Write(Source.Elements, _root, _shape);
        if (_icon is not null)
            WriteIcon(Source.Elements, _icon);
    }

    private static void Check(MermaidLabel text, MindmapNodeShape shape, string? icon) {
        ArgumentNullException.ThrowIfNull(text.Text, nameof(text));
        _ = Brackets(shape);
        if (icon is null)
            return;
        ArgumentException.ThrowIfNullOrWhiteSpace(icon);
        if (icon.AsSpan().ContainsAnyExcept(s_iconLetters))
            throw new ArgumentException($"'{ControlText.Visible(icon)}' names no icon. Give its classes, such as 'fa fa-book'.", nameof(icon));
    }

    private static void Write(SourceText output, MermaidLabel label, MindmapNodeShape shape) {
        (string open, string close) = Brackets(shape);
        output.Write(open);
        if (shape != MindmapNodeShape.Default)
            SourceWriter.Quoted(output, label.Text!, label.IsMarkdown, TextPlace.Item);
        else // Mermaid has no quotes for a node without a shape; it reads markdown in one
            SourceWriter.Required(output, label.Text!, label.IsMarkdown ? TextPlace.MindmapMarkdown : TextPlace.Mindmap);
        output.Write(close);
        output.Write('\n');
    }

    private static void WriteIcon(SourceText output, string icon) {
        output.Write("::icon(");
        output.Write(icon);
        output.Write(")\n");
    }

    private static (string Open, string Close) Brackets(MindmapNodeShape shape) => shape switch {
        MindmapNodeShape.Default => ("", ""),
        MindmapNodeShape.Square => ("[", "]"),
        MindmapNodeShape.Rounded => ("(", ")"),
        MindmapNodeShape.Circle => ("((", "))"),
        MindmapNodeShape.Bang => ("))", "(("),
        MindmapNodeShape.Cloud => (")", "("),
        MindmapNodeShape.Hexagon => ("{{", "}}"),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };
}
