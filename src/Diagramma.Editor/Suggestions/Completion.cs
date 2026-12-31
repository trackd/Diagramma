using Diagramma.Mermaid;

namespace Diagramma.Editor;

/// <summary>What a <see cref="Completion"/> is, for its sign in a list.</summary>
public enum CompletionKind {
    /// <summary>The word that starts a diagram: <c>flowchart</c>.</summary>
    Type,
    /// <summary>A word that a line starts with: <c>subgraph</c>.</summary>
    Keyword,
    /// <summary>A name in the settings, or in <c>@{ … }</c>.</summary>
    Setting,
    /// <summary>One of the few values that a setting or a keyword takes: <c>LR</c>.</summary>
    Value,
    /// <summary>A shape of a flowchart.</summary>
    Shape,
    /// <summary>An arrow or line: <c>--></c>.</summary>
    Link,
    /// <summary>Something that is in the diagram already, by its id.</summary>
    Element,
    /// <summary>An icon.</summary>
    Icon,
}

/// <summary>A suggestion of <see cref="DiagramEditor.Complete"/>.</summary>
public sealed class Completion {
    internal Completion(CompletionKind kind, string text, string name = "", string? insert = null) {
        (Kind, Text, Name, Insert) = (kind, text, name, insert ?? text);
    }

    /// <summary>What it is.</summary>
    public CompletionKind Kind { get; }

    /// <summary>The word as Mermaid writes it, to show.</summary>
    public string Text { get; }

    /// <summary>What people call it, where that says more than the word: <c>Decision</c> for the shape <c>diam</c>. Or empty.</summary>
    public string Name { get; }

    /// <summary>What to write in place of <see cref="CompletionList.Span"/>: the word, and for a setting also its colon.</summary>
    public string Insert { get; }
}

/// <summary>The suggestions for one place in a source, the likeliest first.</summary>
public sealed class CompletionList {
    internal static CompletionList None { get; } = new(default, [], false);

    internal CompletionList(SourceSpan span, IReadOnlyList<Completion> items, bool isChoice) {
        (Span, Items, IsChoice) = (span, items, isChoice);
    }

    /// <summary>What a suggestion replaces: the word before the caret, or nothing at the caret.</summary>
    public SourceSpan Span { get; }

    /// <summary>The suggestions; none where there is nothing to say.</summary>
    public IReadOnlyList<Completion> Items { get; }

    /// <summary>Whether only one of a few can stand here, so that the list helps before a letter is typed. Otherwise show it once there is one, or when asked.</summary>
    public bool IsChoice { get; }
}

/// <summary>An id in a source with all its uses (<see cref="DiagramEditor.FindId"/>).</summary>
public sealed class DiagramId {
    internal DiagramId(string id, SourceSpan span, IReadOnlyList<SourceSpan> uses) {
        (Id, Span, Uses) = (id, span, uses);
    }

    /// <summary>The id.</summary>
    public string Id { get; }

    /// <summary>The use at the place that was asked for.</summary>
    public SourceSpan Span { get; }

    /// <summary>Every use, in the order of the source.</summary>
    public IReadOnlyList<SourceSpan> Uses { get; }
}
