using System.Diagnostics.CodeAnalysis;

// Every diagram type's namespace is its singular Mermaid name (STRUCTURE.md). "Class" is a
// Visual Basic keyword, but C#, F# and PowerShell use it unescaped, and VB can write [Class].
[assembly: SuppressMessage("Naming", "CA1716:Identifiers should not match keywords",
    Scope = "namespace", Target = "~N:Diagramma.Mermaid.Diagrams.Class",
    Justification = "Diagram-type namespaces use the singular Mermaid name; VB callers can escape it.")]
