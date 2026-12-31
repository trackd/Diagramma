namespace Diagramma.Editor;

/// <summary>A C# program that builds a diagram with Diagramma's builders.</summary>
public sealed class CSharpProgram {
    internal CSharpProgram(string code, IReadOnlyList<string> notes) {
        (Code, Notes) = (code, notes);
    }

    /// <summary>The whole program; empty when the source has mistakes.</summary>
    public string Code { get; }

    /// <summary>What the builders have no call for, or why there is no program, in English for people.</summary>
    public IReadOnlyList<string> Notes { get; }
}
