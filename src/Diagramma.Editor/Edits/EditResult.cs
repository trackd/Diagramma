using System.Diagnostics.CodeAnalysis;
using Diagramma.Mermaid;

namespace Diagramma.Editor;

/// <summary>What an edit gave.</summary>
public sealed class EditResult {
    internal EditResult(string source, SourceSpan selection) {
        (Source, Selection) = (source, selection);
    }

    internal EditResult(string source, string error) {
        (Source, Error) = (source, error);
    }

    /// <summary>Whether the edit was made.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsApplied => Error is null;

    /// <summary>The new source, or the one that was given when the edit could not be made.</summary>
    public string Source { get; }

    /// <summary>What to select in the new source: what the edit wrote. It can be empty.</summary>
    public SourceSpan Selection { get; }

    /// <summary>The names of the settings that <see cref="DiagramEditor.MergeSettings"/> did not take over; empty for every other edit.</summary>
    public IReadOnlyList<string> LeftOut { get; internal init; } = [];

    /// <summary>Why the edit could not be made, in English for people; null when it was.</summary>
    public string? Error { get; }
}
