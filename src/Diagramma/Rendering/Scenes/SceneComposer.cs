using System.Buffers;
using System.Net;
using System.Text;
using static Diagramma.Rendering.Scenes.SceneComposer;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Rendering.Palette;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Rendering.Scenes;

internal static class SceneComposer {
    /// <summary>The drawing with its caption above it. <paramref name="longText"/> allows the size of a sequence or ZenUML drawing (<see cref="Mermaid.Diagrams.MermaidLimits.FitsLongText"/>).</summary>
    internal static bool Caption(TextScene original, string? caption, int width, out TextScene? scene, bool longText = false) {
        scene = original;
        if (string.IsNullOrEmpty(caption))
            return true;
        if (!Titled(original, original.SourceMemory, caption, width, out scene, longText))
            return false;
        scene!.Titled = true;
        return true;
    }

    /// <summary>
    /// What text output draws of a diagram with nothing in it: its <paramref name="title"/> alone, as Mermaid 13's text does. Without
    /// one, and for a pixel scene drawn from cells, the diagram is refused with <see cref="DiagnosticCode.EmptyDiagram"/> at
    /// <paramref name="span"/>.
    /// </summary>
    internal static bool TitleAlone(MermaidDocument document, string? title, SourceSpan span, int width, out TextScene? scene) {
        scene = null;
        if (!LabelWarnings.t_text || string.IsNullOrWhiteSpace(title))
            return document.FailOnce(span, DiagnosticCode.EmptyDiagram);
        return Titled(null, document.SourceMemory, title, width, out scene) || document.FailOnce(span, DiagnosticCode.LayoutFailed);
    }

    private static bool Titled(TextScene? original, ReadOnlyMemory<char> source, string caption, int width, out TextScene? scene, bool longText = false) {
        scene = original;
        var lines = new List<string>();
        width = Mermaid.Diagrams.MermaidLimits.TextColumns(width);
        if (!Wrap(caption, width, lines))
            return false;
        if (lines.Count == 0)
            throw Folds.NoElements();
        int widest = TerminalCells.Measure(lines[0]);
        for (int i = 1; i < lines.Count; i++)
            widest = Math.Max(widest, TerminalCells.Measure(lines[i]));
        int canvasWidth = Math.Max(original?.Width ?? 0, widest);
        int height = original is null ? lines.Count : original.Height + lines.Count + 1;
        if (!(longText ? Mermaid.Diagrams.MermaidLimits.FitsLongText(canvasWidth, height) : Mermaid.Diagrams.MermaidLimits.FitsText(canvasWidth, height)))
            return false;
        var canvas = new Canvas(canvasWidth, height);
        for (int i = 0; i < lines.Count; i++)
            canvas.Label(0, i, lines[i], new() { Decoration = LabelDecoration.Bold });
        if (original is not null)
            canvas.Include(original, 0, lines.Count + 1);
        if (!canvas.TryBuild(out string text))
            return false;
        scene = canvas.Scene(source, text);
        return true;
    }
}
