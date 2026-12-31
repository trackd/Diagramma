using System.Globalization;
using Diagramma.Charts;
using Diagramma.Editor;
using Diagramma.Rendering;

namespace Diagramma.PowerShell;

/// <summary>What the commands that draw share: how it looks and what is allowed.</summary>
public abstract class DrawingCommand : DiagramCommand {
    private Drawer? _drawer;
    private DiagramEditor? _editor;

    private protected DrawingCommand() { }

    /// <summary>A theme's name, a hashtable of Mermaid's theme variables over one (<c>Base</c>), or a DiagramTheme.</summary>
    [Parameter]
    [ValidateNotNull]
    [ArgumentCompleter(typeof(ThemeCompleter))]
    public object? Theme { get; set; }

    /// <summary>The width to fit into: pixels for a picture, columns for text.</summary>
    [Parameter]
    [ValidateRange(1, 100_000)]
    public int Width { get; set; }

    /// <summary>How many times larger the pixels of a picture are.</summary>
    [Parameter]
    [ValidateRange(1, 8)]
    public int Scale { get; set; }

    /// <summary>The longest side that a picture may have, in pixels: a wide one is made narrower, and a PNG is enlarged as long as it fits.</summary>
    [Parameter]
    [ValidateRange(1, 16384)]
    public int Size { get; set; }

    /// <summary>The colour behind the drawing.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Background { get; set; }

    /// <summary>Mermaid's configuration for what a diagram does not say itself: a hashtable, or the path of a JSON file.</summary>
    [Parameter]
    [ValidateNotNull]
    public object? Config { get; set; }

    /// <summary>More of the library's settings, by name.</summary>
    [Parameter]
    [ValidateNotNull]
    public object? Option { get; set; }

    /// <summary>What a diagram may ask for: a profile's name, a hashtable over one (<c>Base</c>), or a SecurityProfile.</summary>
    [Parameter]
    [ValidateNotNull]
    [ArgumentCompleter(typeof(SecurityCompleter))]
    public object? Security { get; set; }

    private protected Drawer Drawer => _drawer!;
    /// <summary>Whether the pictures have to be the same on every day.</summary>
    private protected virtual bool DrawsForDocuments => false;

    /// <summary>Whether a picture goes without its Mermaid text, whatever <see cref="Option"/> says.</summary>
    private protected virtual bool LeavesOutSource => false;

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => _drawer = new Drawer(Theme, Given(nameof(Width), Width), Given(nameof(Scale), Scale), Background, Option, Security, WriteWarning, LeavesOutSource,
        Given(nameof(Size), Size), Config is null ? null : ConfigArgument.Read(Config, path => SessionState.Path.GetUnresolvedProviderPathFromPSPath(path)), DrawsForDocuments));

    private int? Given(string name, int value) => MyInvocation.BoundParameters.ContainsKey(name) ? value : null;

    /// <summary>A string, or for PNG a byte array; null after an error.</summary>
    private protected object? Draw(object drawable, DiagramFormat format, CellCharset? charset = null, int? width = null) {
        if (drawable is ChartModel && format is DiagramFormat.Text or DiagramFormat.Mermaid or DiagramFormat.CSharp && drawable is not Diagram) {
            Fail("ChartNotSupported", ErrorCategory.InvalidType, $"A chart is a picture and cannot be {(format == DiagramFormat.CSharp ? "C#" : format.ToString())}. Export-Diagram writes it as SVG or PNG.", drawable);
            return null;
        }
        if (drawable is ComparedDiagram && format is DiagramFormat.Mermaid or DiagramFormat.CSharp && drawable is not Diagram and not ChartModel) {
            Fail("ComparisonNotSupported", ErrorCategory.InvalidType, $"What changed between two diagrams is a drawing and cannot be {(format == DiagramFormat.CSharp ? "C#" : "Mermaid text")}. Its After is the newer diagram.", drawable);
            return null;
        }
        object? drawn = null;
        Try(drawable, () => drawn = format switch {
            DiagramFormat.Mermaid => ((Diagram)drawable).Source,
            DiagramFormat.Text => Drawer.Text(drawable, width, charset, Stopped),
            DiagramFormat.CSharp => Program((Diagram)drawable),
            _ => Drawer.Picture(drawable, format, Stopped),
        });
        return drawn;
    }

    private string? Program(Diagram diagram) {
        CSharpProgram program = (_editor ??= new()).WriteCSharp(diagram.Source);
        if (program.Code.Length == 0) {
            Fail("NoProgram", ErrorCategory.InvalidData, string.Join(" ", program.Notes), diagram);
            return null;
        }
        foreach (string note in program.Notes)
            WriteWarning(note);
        return program.Code;
    }

    private protected override void Release() {
        _editor?.Dispose();
        _drawer?.Dispose();
    }
}
