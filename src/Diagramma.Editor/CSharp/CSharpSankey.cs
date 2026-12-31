using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Sankey;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A Sankey diagram as C#: its flows, which also add the nodes.</summary>
internal sealed class CSharpSankey(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Sankey}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            if (node.Kind == SyntaxKind.SankeyLink) {
                SankeyLink flow = node.As<SankeyLink>();
                Code.Call(CSharpNames.SankeyFlow, Text(Name(flow.FromSpan)), Text(Name(flow.ToSpan)), CSharpText.Number(flow.Value));
            }
            else {
                TryShared(node);
            }
        }
    }

    private string Name(SourceSpan span) => Plain(span.Of(Model.Document.Source).ToString().Replace("\"\"", "\"", StringComparison.Ordinal));
}
