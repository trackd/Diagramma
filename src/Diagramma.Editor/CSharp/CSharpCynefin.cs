using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A Cynefin diagram as C#: the items of its domains and the arrows between them.</summary>
internal sealed class CSharpCynefin(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Cynefin}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            if (node.Kind == SyntaxKind.CynefinDomain)
                Domain(node.As<CynefinDomain>());
            else if (node.Kind == SyntaxKind.CynefinTransition)
                Transition(node.As<CynefinTransition>());
            else
                TryShared(node);
        }
    }

    private void Domain(CynefinDomain domain) {
        if (!domain.IsEffective) {
            Code.Lost($"The first items of {domain.Name}: Mermaid draws only those of its last block.");
            return;
        }
        var arguments = new List<string?> { Of(domain.Kind) };
        foreach (CynefinItem item in domain.Items) {
            Comments(item.Node.Span.Start);
            arguments.Add(Text(Plain(item.Label, item.LabelForm, hasEscapes: true)));
        }
        if (arguments.Count > 1)
            Code.Call(CSharpNames.Items, arguments.ToArray());
    }

    private void Transition(CynefinTransition transition) {
        if (transition.From == transition.To)
            Code.Lost($"An arrow from {transition.From} to itself, which Mermaid does not draw.");
        else
            Code.Call(CSharpNames.CynefinTransition, Of(transition.From), Of(transition.To), transition.HasLabel ? Text(Plain(transition.Label, transition.LabelForm, hasEscapes: transition.LabelForm != TextForm.Plain)) : null);
    }
}
