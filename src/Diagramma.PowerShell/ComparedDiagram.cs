using Diagramma.Layout;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Two versions of a diagram, to draw with what changed marked in the newer one.</summary>
public sealed class ComparedDiagram {
    internal ComparedDiagram(Diagram before, Diagram after, DiagramComparison comparison, SecurityProfile? security) {
        (Before, After, Comparison, Security) = (before, after, comparison, security);
        Changes = [.. comparison.Changes.Select(change => new ChangedPart(this, change))];
    }

    /// <summary>The older version.</summary>
    public Diagram Before { get; }

    /// <summary>The newer version.</summary>
    public Diagram After { get; }

    /// <summary>What changed; empty if nothing did.</summary>
    public IReadOnlyList<ChangedPart> Changes { get; }

    /// <summary>Whether the drawing has the removed parts in it. Some types, such as pie charts, can't show them.</summary>
    public bool ShowsRemovedParts => Comparison.ShowsRemovedParts;

    internal DiagramComparison Comparison { get; }

    /// <summary>What it was compared with, which holds for the drawing too.</summary>
    internal SecurityProfile? Security { get; }

    /// <summary>How many changes there are.</summary>
    public override string ToString() => Changes.Count == 1 ? "1 change" : $"{Changes.Count} changes";
}

/// <summary>Something that changed between two versions of a diagram, and where.</summary>
public sealed class ChangedPart {
    internal ChangedPart(ComparedDiagram compared, DiagramChange change) {
        (Kind, Part, Name) = (change.Kind, change.Part, change.Name);
        // What is gone has its place in the older version.
        Diagram diagram = change.After is null ? compared.Before : compared.After;
        (int line, int column) = new Shared.Output.SourceText("", diagram.Source).Place((change.After ?? change.Before)!.Value.Start);
        (Line, Column, Path) = (diagram.Line + line - 1, column, diagram.Path);
    }

    /// <summary>What happened to it.</summary>
    public DiagramChangeKind Kind { get; }

    /// <summary>What it is, such as an element or a link.</summary>
    public DiagramPartKind Part { get; }

    /// <summary>What it is called; for a change, with what changed.</summary>
    public string Name { get; }

    /// <summary>The line, from 1: in the file if there is one, else in the text. For a removed part it is that in the older version.</summary>
    public int Line { get; }

    /// <summary>The character in the line, from 1.</summary>
    public int Column { get; }

    /// <summary>The file.</summary>
    public string? Path { get; }

    /// <summary>What happened to what.</summary>
    public override string ToString() => $"{Kind} {Part} {Name}";
}
