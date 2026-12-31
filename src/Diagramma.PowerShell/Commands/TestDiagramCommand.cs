using Diagramma.Mermaid;


namespace Diagramma.PowerShell;

/// <summary>Says whether diagrams can be drawn, or what is wrong with them.</summary>
[Cmdlet(VerbsDiagnostic.Test, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/test-diagram/", DefaultParameterSetName = InputSet)]
[OutputType(typeof(bool), typeof(DiagramMistake))]
public sealed class TestDiagramCommand : DiagramCommand {
    private const string InputSet = "InputObject", PathSet = "Path", LiteralPathSet = "LiteralPath";
    private Drawer? _drawer;

    /// <summary>A diagram, Mermaid text, a builder or a file.</summary>
    [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true, ParameterSetName = InputSet)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>The files; wildcards are allowed.</summary>
    [Parameter(Mandatory = true, ParameterSetName = PathSet)]
    [ValidateNotNullOrEmpty]
    [SupportsWildcards]
    public string[] Path { get; set; } = [];

    /// <summary>The files, with every character as it is.</summary>
    [Parameter(Mandatory = true, ParameterSetName = LiteralPathSet)]
    [Alias("PSPath", "LP")]
    [ValidateNotNullOrEmpty]
    public string[] LiteralPath { get; set; } = [];

    /// <summary>Outputs what is wrong, one object each, in place of true or false.</summary>
    [Parameter]
    public SwitchParameter Detailed { get; set; }

    /// <summary>A diagram with warnings fails too.</summary>
    [Parameter]
    public SwitchParameter Strict { get; set; }

    /// <summary>What a diagram may ask for: a profile's name, a hashtable over one (<c>Base</c>), or a SecurityProfile.</summary>
    [Parameter]
    [ValidateNotNull]
    [ArgumentCompleter(typeof(SecurityCompleter))]
    public object? Security { get; set; }

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => _drawer = new Drawer(null, null, null, null, null, Security, WriteWarning));

    private protected override void Release() => _drawer?.Dispose();

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        switch (ParameterSetName) {
            case PathSet:
                foreach (string path in Path)
                    TestFiles(path, isLiteral: false);
                break;
            case LiteralPathSet:
                foreach (string path in LiteralPath)
                    TestFiles(path, isLiteral: true);
                break;
            default:
                if (InputObject?.BaseObject is FileInfo file) {
                    TestFiles(file.FullName, isLiteral: true);
                }
                else if (Read(InputObject) is { } diagram) {
                    if (InputObject?.BaseObject is string text && IsFile(text))
                        WriteWarning($"'{text}' is the name of a file, and was checked as Mermaid text. To check the file, use Test-Diagram -Path.");
                    Test(diagram);
                }
                break;
        }
    }

    private bool IsFile(string text) => text.Length is > 0 and < 260 && !text.AsSpan().ContainsAny('\r', '\n') && text.Contains('.', StringComparison.Ordinal)
        && File.Exists(System.IO.Path.Combine(SessionState.Path.CurrentFileSystemLocation.ProviderPath, text));

    private void TestFiles(string path, bool isLiteral) {
        foreach (string file in Files(path, isLiteral)) {
            foreach (Diagram diagram in Open(file))
                Test(diagram);
        }
    }

    private void Test(Diagram diagram) {
        Diagnostic[] found = [];
        string source = diagram.Source;
        // What stops the drawing itself, such as the deadline, is an answer too.
        Exception? stopped = null;
        try {
            (source, found) = _drawer!.Check(diagram, Stopped);
        }
        catch (OperationCanceledException) when (Stopping) {
            throw new PipelineStoppedException();
        }
        catch (MermaidException exception) {
            (stopped, found) = (exception, exception.Diagnostics.ToArray());
        }
        if (Detailed) {
            foreach (Diagnostic diagnostic in found)
                WriteObject(new DiagramMistake(diagram, source, diagnostic));
            if (stopped is not null && found.Length == 0)
                Try(diagram, () => throw stopped);
            return;
        }
        WriteObject(stopped is null && !Array.Exists(found, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error || (Strict && diagnostic.Severity == DiagnosticSeverity.Warning)));
    }
}
