using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>What a <see cref="DiagramValue"/> is.</summary>
public enum DiagramValueKind {
    /// <summary>A number.</summary>
    Number,
    /// <summary>A date, or a time.</summary>
    Date,
    /// <summary>How long something takes.</summary>
    Duration,
    /// <summary>A text, such as the tag of a commit. An empty one takes it out.</summary>
    Text,
}

/// <summary>A number, a date, a duration or a tag that an element of a diagram has, such as the size of a slice or the start of a task.</summary>
public sealed class DiagramValue {
    internal DiagramValue(in ItemValue value, string source) =>
        (Name, Kind, Text, Number, Minimum, Maximum, Span) = (value.Name, value.Kind, value.Span.Of(source).ToString(), value.Number, value.Minimum, value.Maximum, value.Span);

    /// <summary>What <see cref="DiagramEdit.SetValues"/> and a reader know it by, such as <c>Start</c>. An element has each name once.</summary>
    public string Name { get; }

    /// <summary>What it is.</summary>
    public DiagramValueKind Kind { get; }

    /// <summary>The value as it is written; empty when the source leaves it out.</summary>
    public string Text { get; }

    /// <summary>The value as a number: of a date the seconds since the start of 1970, of a duration its seconds; not a number for a text.</summary>
    public double Number { get; }

    /// <summary>The smallest number that Mermaid reads here, or negative infinity.</summary>
    public double Minimum { get; }

    /// <summary>The largest number that Mermaid reads here, or infinity.</summary>
    public double Maximum { get; }

    /// <summary>Where it is written.</summary>
    public SourceSpan Span { get; }
}
