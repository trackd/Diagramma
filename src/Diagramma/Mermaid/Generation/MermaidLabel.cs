namespace Diagramma.Mermaid;

/// <summary>A label: literal text, which any string converts to, or markdown by choice (<see cref="Markdown"/>).</summary>
public readonly record struct MermaidLabel {
    private MermaidLabel(string? text, bool isMarkdown) {
        Text = text;
        IsMarkdown = isMarkdown;
    }

    /// <summary>The text as given; null in a default label.</summary>
    public string? Text { get; }

    /// <summary>Whether <see cref="Text"/> is markdown.</summary>
    public bool IsMarkdown { get; }

    /// <summary>A label whose <c>**bold**</c> and <c>*italic*</c> are drawn as such. Everything else in it stays literal.</summary>
    public static MermaidLabel Markdown(string text) {
        ArgumentNullException.ThrowIfNull(text);
        return new(text, true);
    }

    /// <summary>A literal label: <paramref name="text"/> is drawn as it is.</summary>
    public static MermaidLabel FromString(string? text) => new(text, false);

    /// <summary>A literal label: <paramref name="text"/> is drawn as it is.</summary>
    public static implicit operator MermaidLabel(string? text) {
        return FromString(text);
    }

    /// <summary>The text of the label; empty when it has none.</summary>
    public override string ToString() => Text ?? string.Empty;
}
