using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell;

/// <summary>Reads the diagrams of a file.</summary>
internal static class DiagramFile {
    /// <summary>More than any diagram's source; a file named by mistake is not read into memory.</summary>
    private const long MaxLength = 64 * 1024 * 1024;

    internal static IReadOnlyList<Diagram> Read(string path) {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxLength)
            throw new IOException($"'{Names.Clean(path)}' is larger than {MaxLength / 1024 / 1024} MB, which no diagram is.");
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string text = reader.ReadToEnd(), name = Path.GetFileNameWithoutExtension(path);
        return Path.GetExtension(path).ToUpperInvariant() is ".MD" or ".MARKDOWN" or ".MDOWN" or ".MKD"
            ? [.. Markdown.Diagrams(text).Select(block => new Diagram(block.Source, name, path, block.Line))]
            : [new Diagram(text, name, path)];
    }

    /// <summary>Throws what the profile has against a diagram: its length or its type.</summary>
    internal static void Check(Diagram diagram, SecurityProfile security) {
        if (security.AllowedTypes is null && (security.MaxSourceLength <= 0 || diagram.Source.Length <= security.MaxSourceLength))
            return;
        try {
            _ = MermaidDiagram.Arrange(diagram.Source, new PixelLayoutOptions { Security = security });
        }
        catch (MermaidException exception) when (!Array.Exists(exception.Diagnostics.ToArray(), said => said.Code is DiagnosticCode.SourceOverSecurityLimit or DiagnosticCode.DiagramTypeNotAllowed)) {
            // Its other mistakes are for the commands that draw it.
        }
    }
}
