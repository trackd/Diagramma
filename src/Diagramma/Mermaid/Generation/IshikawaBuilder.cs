namespace Diagramma.Mermaid;

/// <summary>Builds a fishbone diagram: an effect and what causes it. Start with <see cref="MermaidDiagram.Ishikawa"/>.</summary>
/// <remarks>
/// Nothing refers to a cause, so every call adds one, also when there is one with the same text. To go on with a cause later, keep
/// the builder that <see cref="InCause"/> returns.
/// </remarks>
/// <example><code>
/// var causes = MermaidDiagram.Ishikawa("Blurry photo")
///     .Cause("User", user =&gt; user.Causes("Shaky hands", "In a hurry"))
///     .Cause("Too dark");
/// Console.WriteLine(causes.ToMermaid());
/// </code></example>
public sealed class IshikawaBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, depth: 1, indentNests: true);
    private readonly IshikawaBuilder _diagram;
    private readonly string _effect = "";
    private List<IshikawaBuilder?>? _causes;

    internal IshikawaBuilder(string effect) : base("ishikawa-beta\n", s_syntax) {
        ArgumentNullException.ThrowIfNull(effect);
        (_diagram, _effect) = (this, effect);
        Start();
    }

    private IshikawaBuilder(IshikawaBuilder diagram, int container) : base(diagram.Source) {
        _diagram = diagram;
        Container = container;
    }

    /// <summary>Adds a cause.</summary>
    /// <param name="text">What it shows.</param>
    public IshikawaBuilder Cause(string text) {
        ArgumentNullException.ThrowIfNull(text);
        Write(Source.Containers.Line(Container), text);
        return this;
    }

    /// <summary>Adds a cause that has causes itself.</summary>
    /// <param name="text">What it shows.</param>
    /// <param name="causes">Adds what causes it.</param>
    public IshikawaBuilder Cause(string text, Action<IshikawaBuilder> causes) {
        ArgumentNullException.ThrowIfNull(causes);
        causes(InCause(text));
        return this;
    }

    /// <summary>Adds a cause for each text.</summary>
    /// <param name="texts">What they show.</param>
    public IshikawaBuilder Causes(params ReadOnlySpan<string> texts) {
        foreach (string text in texts)
            Cause(text);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Causes(ReadOnlySpan{string})"/>
    public IshikawaBuilder Causes(params string[] texts) {
        ArgumentNullException.ThrowIfNull(texts);
        return Causes(new ReadOnlySpan<string>(texts));
    }

    /// <summary>Adds a cause for each item, and for the items below it if there are any.</summary>
    /// <param name="items">The items.</param>
    /// <param name="text">What an item's cause shows.</param>
    /// <param name="children">The items that cause an item, or null for none.</param>
    public IshikawaBuilder Causes<T>(IEnumerable<T> items, Func<T, string> text, Func<T, IEnumerable<T>?>? children = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        foreach (T item in items) {
            if (children?.Invoke(item) is { } below)
                InCause(text(item)).Causes(below, text, children);
            else
                Cause(text(item));
        }
        return this;
    }

    /// <summary>Adds a cause and returns its builder, for causes that are added to it in a loop or later.</summary>
    /// <param name="text">What it shows.</param>
    public IshikawaBuilder InCause(string text) {
        ArgumentNullException.ThrowIfNull(text);
        int cause = Source.Containers.Add(Container, text);
        Write(Source.Elements, text);
        Source.Containers.EndHead();
        return BuilderParts.Open(ref _diagram._causes, _diagram, cause, static (diagram, part) => new IshikawaBuilder(diagram, part));
    }

    private protected override void Start() => Write(Source.Elements, _effect);

    private static void Write(SourceText output, string text) {
        SourceWriter.Required(output, text, TextPlace.Ishikawa);
        output.Write('\n');
    }
}
