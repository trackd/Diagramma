using System.Globalization;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell;

/// <summary>Something wrong with a diagram, and where.</summary>
public sealed class DiagramMistake {
    internal DiagramMistake(Diagram diagram, string source, Diagnostic diagnostic) {
        (int line, int column) = DiagnosticFormatter.GetPosition(source, diagnostic);
        Code = string.Create(CultureInfo.InvariantCulture, $"MD{(int)diagnostic.Code}");
        Severity = diagnostic.Severity;
        Message = diagnostic.Message;
        Line = diagram.Line + line - 1;
        Column = column;
        Name = diagram.Name;
        Path = diagram.Path;
        MermaidCode = diagnostic.MermaidCode;
    }

    /// <summary>Diagramma's code for it, such as <c>MD102</c>.</summary>
    public string Code { get; }

    /// <summary>How bad it is: a diagram with an error is not drawn.</summary>
    public DiagnosticSeverity Severity { get; }

    /// <summary>What is wrong.</summary>
    public string Message { get; }

    /// <summary>The line, from 1: in the file if there is one, else in the text.</summary>
    public int Line { get; }

    /// <summary>The character in the line, from 1.</summary>
    public int Column { get; }

    /// <summary>The diagram's name.</summary>
    public string? Name { get; }

    /// <summary>The file.</summary>
    public string? Path { get; }

    /// <summary>Mermaid's own code for it, if it has one.</summary>
    public string? MermaidCode { get; }

    /// <summary>The place and the message on one line.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Path ?? Name}({Line},{Column}): {Severity} {Code}: {Message}");
}
