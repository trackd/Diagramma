using System.Management.Automation.Host;
using Diagramma.Charts;

namespace Diagramma.PowerShell;

/// <summary>Draws diagrams in the terminal.</summary>
[Cmdlet(VerbsCommon.Show, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/show-diagram/")]
[OutputType(typeof(string))]
public sealed class ShowDiagramCommand : DrawingCommand {
    private DiagramFormat _format;
    private int? _columns;

    /// <summary>A diagram, Mermaid text, a builder or a chart.</summary>
    [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>How to draw: characters, or a picture in the protocol that the terminal knows.</summary>
    [Parameter]
    public DiagramTerminalFormat As { get; set; }

    /// <summary>The characters of a text drawing.</summary>
    [Parameter]
    public CellCharset Charset { get; set; }

    /// <inheritdoc/>
    protected override void BeginProcessing() {
        base.BeginProcessing();
        _format = As switch {
            DiagramTerminalFormat.Text => DiagramFormat.Text,
            DiagramTerminalFormat.Sixel => DiagramFormat.Sixel,
            DiagramTerminalFormat.Kitty => DiagramFormat.Kitty,
            DiagramTerminalFormat.ITerm2 => DiagramFormat.ITerm2,
            _ => DiagramFormat.Text,
        };
        try {
            // The last column stays free, or some terminals start a new line.
            _columns = Host.UI?.RawUI?.BufferSize.Width is > 20 and var width ? width - 1 : null;
        }
        catch (Exception exception) when (exception is HostException or NotImplementedException or IOException or PlatformNotSupportedException or InvalidOperationException) {
            // A host without a window: the drawing has the width of the settings.
        }
        if (As == DiagramTerminalFormat.Auto)
            _format = Detect();
    }

    /// <inheritdoc/>
    protected override void EndProcessing() {
        base.EndProcessing();
        if (As == DiagramTerminalFormat.Auto)
            Terminal.TakeLateAnswer();
    }

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Drawable(InputObject) is not { } drawable)
            return;
        if (drawable is ChartModel && _format == DiagramFormat.Text) {
            Fail("ChartNotSupported", ErrorCategory.InvalidType, "A chart cannot be drawn as text. Choose a picture that your terminal shows, for example -As Sixel, or write a file with Export-Diagram.", drawable);
            return;
        }
        if (Draw(drawable, _format, MyInvocation.BoundParameters.ContainsKey(nameof(Charset)) ? Charset : null, _columns) is { } drawn)
            WriteObject(drawn);
    }

    /// <summary>What the terminal shows. Only PowerShell's own console has it for itself while a command runs: a job in the same process has not, and gets text.</summary>
    private DiagramFormat Detect() {
        if (Host.Name != "ConsoleHost" || Terminal.Picture() is not { } picture)
            return DiagramFormat.Text;
        Drawer.Fit(picture, _columns);
        return picture.Protocol switch {
            ImageProtocol.Sixel => DiagramFormat.Sixel,
            ImageProtocol.Kitty => DiagramFormat.Kitty,
            _ => DiagramFormat.ITerm2,
        };
    }
}
