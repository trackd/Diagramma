using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A requirement diagram as C#: the requirements and elements, their relations, then colours.</summary>
internal sealed class CSharpRequirements(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory {
        get {
            string direction = "";
            foreach (SyntaxNode node in Model.Nodes) {
                if (node.Kind == SyntaxKind.RequirementDirection) {
                    direction = node.Text[^2..].ToString().ToUpperInvariant() switch {
                        "LR" => Of(DiagramDirection.LeftToRight),
                        "RL" => Of(DiagramDirection.RightToLeft),
                        "BT" => Of(DiagramDirection.BottomToTop),
                        _ => "",
                    };
                }
            }
            return $"{CSharpNames.Requirements}({direction})";
        }
    }

    protected override (string Before, string After) IdBetween => ("element ", " {");

    /// <summary>The names are the ids here, in quotes and as the builder escapes them.</summary>
    protected override string Declare(List<string> names, Func<int, string> label) {
        var lines = new StringBuilder();
        for (int i = 0; i < names.Count; i++)
            lines.Append(MermaidDiagram.Requirements().Element(names[i]).ToMermaid().Split('\n')[1]).Append(label(i)).Append('\n');
        return lines.ToString();
    }

    protected override string NameAt(SourceSpan span) => Name(span.Of(Model.Document.Source));

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.RequirementDefinition)
                Definition(node.As<RequirementDefinition>());
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.RequirementRelationship)
                continue;
            RequirementRelationship relation = node.As<RequirementRelationship>();
            Comments(node.Span.Start);
            Code.Call(CSharpNames.Relation, Text(Name(relation.From)), Text(Name(relation.To)), Of(relation.Kind));
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.RequirementDefinition && node.As<RequirementDefinition>() is { HasClass: true } box && RawClasses(box.Class) is { Length: > 0 } classes)
                Raw($"class {Id(Name(box.Name))} {classes}", RawNote);
            TryShared(node);
        }
    }

    protected override string? ClassOwner(SyntaxNode node, SourceSpan name) => node.Kind == SyntaxKind.RequirementDefinition ? Name(node.As<RequirementDefinition>().Name) : null;

    private static string Name(ReadOnlySpan<char> written) => Decode(written.Trim().Trim('"'));

    private void Definition(RequirementDefinition box) {
        string name = Name(box.Name);
        Comments(box.Node.Span.Start);
        if (IsKnown(name)) {
            if (box.IsEffective)
                Code.Lost($"There is a requirement and an element with the name {name}, which the builder tells apart by their names.");
            return;
        }
        AddName(name);
        string id = "", text = "", risk = "", verify = "", type = "", document = "";
        foreach (RequirementField field in box.Fields) {
            string value = field.Kind switch {
                RequirementFieldKind.Risk => Enum.TryParse(field.Value, ignoreCase: true, out RequirementRisk level) ? Of(level) : "",
                RequirementFieldKind.VerifyMethod => Enum.TryParse(field.Value, ignoreCase: true, out RequirementMethod method) ? Of(method) : "",
                _ => QuotedLabel(field.Value, field.ValueForm),
            };
            if (!field.IsEffective)
                continue; // the first of its kind counts
            switch (field.Kind) {
                case RequirementFieldKind.Id:
                    id = value;
                    break;
                case RequirementFieldKind.Text:
                    text = value;
                    break;
                case RequirementFieldKind.Risk:
                    risk = value;
                    break;
                case RequirementFieldKind.VerifyMethod:
                    verify = value;
                    break;
                case RequirementFieldKind.Type:
                    type = value;
                    break;
                default:
                    document = value;
                    break;
            }
        }
        if (box.IsElement) {
            if (type.Length == 0 && document.Length == 0)
                Code.Plain(CSharpNames.Element, CSharpNames.Elements, name);
            else
                Code.Call(CSharpNames.Element, Text(name), type, Named(CSharpNames.DocumentArgument, document));
            return;
        }
        Code.Call(CSharpNames.Requirement, Text(name), text, Named(CSharpNames.IdArgument, id), Named(CSharpNames.RiskArgument, risk), Named(CSharpNames.VerifyArgument, verify),
            box.Kind == RequirementKind.Requirement ? null : Named(CSharpNames.KindArgument, Of(box.Kind)));
    }
}
