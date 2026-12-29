using System.Management.Automation.Host;
using Diagramma.Charts;
using Diagramma.Rendering;

namespace Diagramma.PowerShell;

/// <summary>Draws diagrams in the terminal.</summary>
[Cmdlet(VerbsCommon.Show, "Diagram")]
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
            _ => Detect(),
        };
        try {
            // The last column stays free, or some terminals start a new line.
            _columns = Host.UI?.RawUI?.BufferSize.Width is > 20 and var width ? width - 1 : null;
        }
        catch (Exception exception) when (exception is HostException or NotImplementedException or IOException or PlatformNotSupportedException or InvalidOperationException) {
            // A host without a window: the drawing has the width of the settings.
        }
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

    /// <summary>The picture protocol that the environment names. Nothing is asked of the terminal, and one that is not known gets text.</summary>
    private static DiagramFormat Detect() {
        if (Console.IsOutputRedirected)
            return DiagramFormat.Text;
        string? term = Environment.GetEnvironmentVariable("TERM"), program = Environment.GetEnvironmentVariable("TERM_PROGRAM");
        // tmux and screen keep pictures to themselves.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TMUX")) || term?.StartsWith("screen", StringComparison.Ordinal) == true)
            return DiagramFormat.Text;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("KITTY_WINDOW_ID")) || term is "xterm-kitty" or "xterm-ghostty" || program is "ghostty")
            return DiagramFormat.Kitty;
        return program is "iTerm.app" or "WezTerm" ? DiagramFormat.ITerm2 : DiagramFormat.Text;
    }
}
