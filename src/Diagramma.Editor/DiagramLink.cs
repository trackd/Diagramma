using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A link, message, relation or transition.</summary>
public sealed class DiagramLink {
    internal DiagramLink(in Link link) =>
        (Index, From, To, Label, Kind, Span, LabelSpan) = (link.Index, link.From, link.To, link.Label, link.Kind, link.Span, link.LabelSpan);

    /// <summary>What edits name it by: its place among the links, in the order of the source. An edit can change it.</summary>
    public int Index { get; }

    /// <summary>The <see cref="DiagramElement.Id"/> it starts at.</summary>
    public string From { get; }

    /// <summary>The <see cref="DiagramElement.Id"/> it ends at.</summary>
    public string To { get; }

    /// <summary>The text on it, decoded; empty when it has none.</summary>
    public string Label { get; }

    /// <summary>Its operator, in the form a <see cref="DiagramKind.Id"/> has when the kinds of this type have it.</summary>
    public string Kind { get; }

    /// <summary>Where it is written. Links that are written together (<c>a &amp; b --> c</c>) can share it.</summary>
    public SourceSpan Span { get; }

    /// <summary>Where its label is written; empty when it has none.</summary>
    public SourceSpan LabelSpan { get; }
}
