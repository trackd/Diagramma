namespace Diagramma.PowerShell;

/// <summary>Turns diagrams into SVG, PNG, text, terminal pictures, Mermaid text or C#.</summary>
[Cmdlet(VerbsData.Convert, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/convert-diagram/")]
[OutputType(typeof(string), typeof(byte[]))]
public sealed class ConvertDiagramCommand : DrawingCommand {
    /// <summary>A diagram, Mermaid text, a builder or a chart.</summary>
    [Parameter(Mandatory = true, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>What to make.</summary>
    [Parameter(Mandatory = true, Position = 0)]
    public DiagramFormat To { get; set; }

    /// <summary>The characters of a text drawing.</summary>
    [Parameter]
    public CellCharset Charset { get; set; }

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Drawable(InputObject) is { } drawable && Draw(drawable, To, MyInvocation.BoundParameters.ContainsKey(nameof(Charset)) ? Charset : null) is { } drawn)
            // The bytes of a picture are one thing.
            WriteObject(drawn, enumerateCollection: false);
    }
}
