using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Says what changed between two versions of a diagram, or gives them as one drawing.</summary>
[Cmdlet(VerbsData.Compare, "Diagram", HelpUri = "https://x64.se/Diagramma/cmdlets/compare-diagram/")]
[OutputType(typeof(ChangedPart), typeof(ComparedDiagram))]
public sealed class CompareDiagramCommand : DiagramCommand {
    private SecurityProfile? _security;

    /// <summary>The older version: a diagram, Mermaid text, a builder or a file.</summary>
    [Parameter(Mandatory = true, Position = 0)]
    [AllowNull]
    public PSObject? ReferenceObject { get; set; }

    /// <summary>The newer version.</summary>
    [Parameter(Mandatory = true, Position = 1, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? DifferenceObject { get; set; }

    /// <summary>Outputs one object that the commands that draw take, in place of the changes.</summary>
    [Parameter]
    public SwitchParameter AsDiagram { get; set; }

    /// <summary>What a diagram may ask for: a profile's name, a hashtable over one (<c>Base</c>), or a SecurityProfile.</summary>
    [Parameter]
    [ValidateNotNull]
    [ArgumentCompleter(typeof(SecurityCompleter))]
    public object? Security { get; set; }

    /// <inheritdoc/>
    protected override void BeginProcessing() => Prepare(() => _security = Security is null ? null : SecurityArgument.Read(Security));

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Version(ReferenceObject) is not { } before || Version(DifferenceObject) is not { } after)
            return;
        ComparedDiagram? compared = null;
        try {
            compared = new(before, after, MermaidDiagram.Compare(before.Source, after.Source, _security), _security);
        }
        catch (MermaidException) {
            // It is about the first of the two with a mistake.
            if (Try(before, () => _ = MermaidDiagram.Compare(before.Source, before.Source, _security)))
                Try(after, () => _ = MermaidDiagram.Compare(after.Source, after.Source, _security));
        }
        catch (ArgumentException) {
            Fail("OtherType", ErrorCategory.InvalidType, $"These are a {before.Type} and a {after.Type}. Only two diagrams of one type can be compared.", after);
        }
        if (compared is null)
            return;
        if (AsDiagram)
            WriteObject(compared);
        else
            WriteObject(compared.Changes, enumerateCollection: true);
    }

    private Diagram? Version(PSObject? input) {
        if (input?.BaseObject is not FileInfo file)
            return Read(input);
        foreach (string path in Files(file.FullName, isLiteral: true)) {
            if (Open(path) is [var only])
                return only;
            if (Markdown.IsMarkdown(path))
                Fail("NotOneDiagram", ErrorCategory.InvalidArgument, $"'{Names.Clean(path)}' does not have one diagram. Read it with Import-Diagram, and give the two to compare.", file);
        }
        return null;
    }
}
