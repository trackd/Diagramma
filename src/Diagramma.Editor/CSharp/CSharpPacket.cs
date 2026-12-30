using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Packet;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A packet diagram as C#: its fields, each with its width.</summary>
internal sealed class CSharpPacket(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Packet}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            if (node.Kind == SyntaxKind.PacketField) {
                var field = node.As<PacketField>();
                Code.Call(CSharpNames.PacketField, Text(Plain(field.Label, hasEscapes: true)), CSharpText.Number(field.Bits));
            }
            else
                TryShared(node);
        }
    }
}
