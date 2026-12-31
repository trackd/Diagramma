using Diagramma.Editor;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell;

/// <summary>A diagram on its way through the pipeline: its Mermaid text, and where that came from. It never changes.</summary>
public sealed class Diagram {
    private readonly Lazy<MermaidDocument> _syntax;
    private readonly Lazy<DiagramModel> _model;

    internal Diagram(string source, string? name = null, string? path = null, int line = 1, string? original = null) {
        Source = source;
        Original = original ?? source;
        Name = name;
        Path = path;
        Line = line;
        // A parser of its own: the document stays as it is for as long as the diagram.
        _syntax = new(() => new MermaidParserContext().Parse(source));
        _model = new(() => DiagramModel.From(_syntax.Value));
    }

    /// <summary>The Mermaid text.</summary>
    public string Source { get; }

    /// <summary>The type of diagram; null if the text names none.</summary>
    public DiagramType? Type => _syntax.Value.Type;

    /// <summary>What to call it, for example as a file; null if nothing says.</summary>
    public string? Name { get; }

    /// <summary>The file that it was read from; null if it was not.</summary>
    public string? Path { get; }

    /// <summary>The line of the file on which the text starts, from 1.</summary>
    public int Line { get; }

    /// <summary>The text as it was read, before any change: it tells whether the file still has it there.</summary>
    internal string Original { get; }

    /// <summary>What is in it: elements, groups and links, its direction and its theme.</summary>
    public DiagramModel Model => _model.Value;

    /// <summary>The syntax tree.</summary>
    [System.Diagnostics.CodeAnalysis.Experimental("DIAGRAMMA001")]
    public MermaidDocument Syntax => _syntax.Value;

    /// <summary>The same place with another text.</summary>
    internal Diagram With(string source) => new(source, Name, Path, Line, Original);

    /// <summary>The Mermaid text.</summary>
    public override string ToString() => Source;
}
