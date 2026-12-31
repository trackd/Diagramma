namespace Diagramma.Editor;

/// <summary>A kind of element or link that a type of diagram offers.</summary>
public sealed class DiagramKind {
    internal DiagramKind(string id, string name) {
        (Id, Name) = (id, name);
    }

    /// <summary>
    /// What an edit names it by: for a link its operator as Mermaid writes it (<c>--></c>), for an element of a flowchart its shape's
    /// short name (<c>rect</c>), and a word such as <c>actor</c> or <c>choice</c> elsewhere.
    /// </summary>
    public string Id { get; }

    /// <summary>Its name for people, in English.</summary>
    public string Name { get; }
}
