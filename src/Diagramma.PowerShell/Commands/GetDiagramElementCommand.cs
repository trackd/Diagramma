using Diagramma.Editor;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell;

/// <summary>Lists what is in a diagram: its elements and groups, or its links.</summary>
[Cmdlet(VerbsCommon.Get, "DiagramElement", HelpUri = "https://x64.se/Diagramma/cmdlets/get-diagramelement/", DefaultParameterSetName = ElementSet)]
[OutputType(typeof(DiagramElement), ParameterSetName = [ElementSet])]
[OutputType(typeof(DiagramLink), ParameterSetName = [LinkSet])]
public sealed class GetDiagramElementCommand : DiagramCommand {
    private const string ElementSet = "Element", LinkSet = "Link";

    /// <summary>A diagram, Mermaid text or a builder.</summary>
    [Parameter(Mandatory = true, ValueFromPipeline = true)]
    [AllowNull]
    public PSObject? InputObject { get; set; }

    /// <summary>The names of the elements in the Mermaid text; wildcards are allowed.</summary>
    [Parameter(Position = 0, ParameterSetName = ElementSet)]
    [SupportsWildcards]
    [ValidateNotNullOrEmpty]
    public string[] Id { get; set; } = ["*"];

    /// <summary>The group they are in; an empty text for those in none.</summary>
    [Parameter(ParameterSetName = ElementSet)]
    [SupportsWildcards]
    [AllowEmptyString]
    [ValidateNotNull]
    public string? Group { get; set; }

    /// <summary>Lists the links.</summary>
    [Parameter(Mandatory = true, ParameterSetName = LinkSet)]
    public SwitchParameter Link { get; set; }

    /// <summary>The element that a link starts at.</summary>
    [Parameter(ParameterSetName = LinkSet)]
    [SupportsWildcards]
    [ValidateNotNullOrEmpty]
    public string From { get; set; } = "*";

    /// <summary>The element that a link ends at.</summary>
    [Parameter(ParameterSetName = LinkSet)]
    [SupportsWildcards]
    [ValidateNotNullOrEmpty]
    public string To { get; set; } = "*";

    /// <summary>The kind, such as a shape or an arrow, as the diagram's model names it.</summary>
    [Parameter]
    [SupportsWildcards]
    [ValidateNotNullOrEmpty]
    public string Kind { get; set; } = "*";

    /// <inheritdoc/>
    protected override void ProcessRecord() {
        if (Read(InputObject) is not { } diagram)
            return;
        DiagramModel? model = null;
        if (!Try(diagram, () => {
            foreach (Diagnostic diagnostic in diagram.Syntax.Diagnostics) {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                    _ = MermaidDiagram.Arrange(diagram.Source); // throws it
            }
            model = diagram.Model;
        })) {
            return;
        }

        if (!model!.IsEditable) {
            Fail("NoElements", ErrorCategory.NotImplemented, $"The parts of a diagram of the type {diagram.Type?.ToString() ?? "that this text names"} cannot be listed.", diagram);
            return;
        }
        WildcardPattern kind = Pattern(Kind);
        if (Link) {
            WildcardPattern from = Pattern(From), to = Pattern(To);
            foreach (DiagramLink link in model.Links) {
                if (from.IsMatch(link.From) && to.IsMatch(link.To) && kind.IsMatch(link.Kind))
                    WriteObject(link);
            }
            return;
        }
        WildcardPattern[] ids = Array.ConvertAll(Id, Pattern);
        WildcardPattern? group = Group is { Length: > 0 } ? Pattern(Group) : null;
        foreach (DiagramElement element in model.Elements.Concat(model.Groups)) {
            if (Array.Exists(ids, id => id.IsMatch(element.Id)) && kind.IsMatch(element.Kind)
                && (Group is null || (group is null ? string.IsNullOrEmpty(element.Group) : element.Group is { Length: > 0 } own && group.IsMatch(own)))) {
                WriteObject(element);
            }
        }
    }

    // As PowerShell compares names: without their case.
    private static WildcardPattern Pattern(string text) => WildcardPattern.Get(text, WildcardOptions.IgnoreCase | WildcardOptions.CultureInvariant);
}
