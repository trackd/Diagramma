namespace Diagramma.PowerShell;

/// <summary>Reads diagrams from files: a Mermaid file, every mermaid block of a Markdown file, or the text in a picture.</summary>
[Cmdlet(VerbsData.Import, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/import-diagram/", DefaultParameterSetName = PathSet)]
[OutputType(typeof(Diagram))]
public sealed class ImportDiagramCommand : DiagramCommand {
    private const string PathSet = "Path", LiteralPathSet = "LiteralPath";
    private SecurityProfile? _security;

    /// <summary>The files; wildcards are allowed.</summary>
    [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ParameterSetName = PathSet)]
    [ValidateNotNullOrEmpty]
    [SupportsWildcards]
    public string[] Path { get; set; } = [];

    /// <summary>The files, with every character as it is.</summary>
    [Parameter(Mandatory = true, ValueFromPipelineByPropertyName = true, ParameterSetName = LiteralPathSet)]
    [Alias("PSPath", "LP")]
    [ValidateNotNullOrEmpty]
    public string[] LiteralPath { get; set; } = [];

    /// <summary>What a diagram may be: a profile's name, a hashtable over one (<c>Base</c>), or a SecurityProfile.</summary>
    [Parameter]
    [ValidateNotNull]
    [ArgumentCompleter(typeof(SecurityCompleter))]
    public object? Security { get; set; }

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => _security = Security is null ? null : SecurityArgument.Read(Security));

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        bool isLiteral = ParameterSetName == LiteralPathSet;
        foreach (string path in isLiteral ? LiteralPath : Path) {
            foreach (string file in Files(path, isLiteral)) {
                Stopped.ThrowIfCancellationRequested();
                IReadOnlyList<Diagram> diagrams = Open(file);
                if (diagrams.Count == 0)
                    WriteVerbose($"'{file}' has no mermaid block.");
                foreach (Diagram diagram in diagrams) {
                    if (_security is null || Try(diagram, () => DiagramFile.Check(diagram, _security)))
                        WriteObject(diagram);
                }
            }
        }
    }
}
