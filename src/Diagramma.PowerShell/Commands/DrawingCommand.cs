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

    /// <summary>The colour behind the drawing.</summary>
    [Parameter]
    [ValidateNotNullOrEmpty]
    public string? Background { get; set; }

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
    /// <summary>Whether a picture goes without its Mermaid text, whatever <see cref="Option"/> says.</summary>
    private protected virtual bool LeavesOutSource => false;

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => _drawer = new Drawer(Theme, Given(nameof(Width), Width), Given(nameof(Scale), Scale), Background, Option, Security, WriteWarning, LeavesOutSource));

    private int? Given(string name, int value) => MyInvocation.BoundParameters.ContainsKey(name) ? value : null;

    /// <summary>A string, or for PNG a byte array; null after an error.</summary>
    private protected object? Draw(object drawable, DiagramFormat format, CellCharset? charset = null, int? width = null) {
        if (drawable is ChartModel && format is DiagramFormat.Text or DiagramFormat.Mermaid or DiagramFormat.CSharp && drawable is not Diagram) {
            Fail("ChartNotSupported", ErrorCategory.InvalidType, $"A chart is a picture and cannot be {(format == DiagramFormat.CSharp ? "C#" : format.ToString())}. Export-Diagram writes it as SVG or PNG.", drawable);
            return null;
        }
        object? drawn = null;
        Try(drawable, () => drawn = format switch {
            DiagramFormat.Mermaid => ((Diagram)drawable).Source,
            DiagramFormat.Text => Drawer.Text((Diagram)drawable, width, charset, Stopped),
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
