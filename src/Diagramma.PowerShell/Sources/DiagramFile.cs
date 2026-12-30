using System.Text;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell.Sources;

/// <summary>Reads the diagrams of a file: its text, its Markdown blocks, or the text that a picture holds.</summary>
internal static class DiagramFile {
    /// <summary>More than any diagram's source; a file named by mistake is not read into memory.</summary>
    private const long MaxLength = 64 * 1024 * 1024;

    internal static IReadOnlyList<Diagram> Read(string path) {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxLength)
            throw new IOException($"'{Names.Clean(path)}' is larger than {MaxLength / 1024 / 1024} MB, which no diagram is.");
        string name = Path.GetFileNameWithoutExtension(path);
        if (Path.GetExtension(path).ToUpperInvariant() is ".SVG" or ".PNG")
            return [new Diagram(SourceIn(stream, path), name, path)];
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string text = reader.ReadToEnd();
        return Markdown.IsMarkdown(path)
            ? [.. Markdown.Diagrams(text).Select(block => new Diagram(block.Source, name, path, block.Line + 2))]
            : [new Diagram(text, name, path)];
    }

    private static string SourceIn(FileStream picture, string path) {
        byte[] bytes = new byte[picture.Length];
        int length = picture.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        return MermaidDiagram.TryReadSource(bytes.AsSpan(0, length), out string? source) ? source
            : throw new SettingException("NoSourceInPicture", $"'{Names.Clean(path)}' has no Mermaid text in it. The pictures of Diagramma have it, unless they were made with -NoSource, or another program or website took it out.", path);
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
