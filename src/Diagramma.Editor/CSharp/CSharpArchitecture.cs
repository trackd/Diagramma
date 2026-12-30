using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>An architecture diagram as C#: the services in their groups, the edges, then the rows and columns.</summary>
internal sealed class CSharpArchitecture(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly Dictionary<string, List<SyntaxNode>> _in = new(StringComparer.Ordinal);

    protected override string Factory => $"{CSharpNames.Architecture}()";

    protected override (string Before, string After) IdBetween => ("service ", "[\"");

    protected override string Declare(List<string> names, Func<int, string> label) {
        ArchitectureBuilder builder = MermaidDiagram.Architecture();
        for (int i = 0; i < names.Count; i++)
            builder.Service(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            string? parent = node.Kind switch {
                SyntaxKind.ArchitectureService => node.As<ArchitectureService>().Parent.ToString(),
                SyntaxKind.ArchitectureGroup => node.As<ArchitectureGroup>().Parent.ToString(),
                SyntaxKind.ArchitectureJunction => node.As<ArchitectureJunction>().Parent.ToString(),
                _ => null,
            };
            if (parent is null)
                continue;
            if (!_in.TryGetValue(parent, out List<SyntaxNode>? items))
                _in[parent] = items = [];
            items.Add(node);
        }
        Items("");
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.ArchitectureEdge)
                Edge(node.As<ArchitectureEdge>());
            else if (node.Kind == SyntaxKind.Setting && node.As<Setting>() is { Name: "align" } align)
                Align(align.Value.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            else
                TryShared(node);
        }
    }

    private void Items(string parent) {
        foreach (SyntaxNode node in _in.GetValueOrDefault(parent) ?? []) {
            Comments(node.Span.Start);
            switch (node.Kind) {
                case SyntaxKind.ArchitectureService:
                    Service(node.As<ArchitectureService>());
                    break;
                case SyntaxKind.ArchitectureJunction:
                    string junction = node.As<ArchitectureJunction>().Id.ToString();
                    AddName(junction);
                    Code.Call(CSharpNames.Junction, Text(junction));
                    break;
                default:
                    Group(node.As<ArchitectureGroup>());
                    break;
            }
        }
    }

    private void Service(ArchitectureService service) {
        string id = service.Id.ToString(), label = Title(id, service.HasTitle, service.Title, service.TitleForm), icon = "", argument = CSharpNames.IconArgument;
        AddName(id);
        if (service.HasIconText)
            (argument, icon) = (CSharpNames.IconTextArgument, Label(service.Icon, service.IconForm));
        else if (service.HasIcon)
            icon = Text(service.Icon.ToString());
        if (label.Length == 0 && icon.Length == 0)
            Code.Plain(CSharpNames.Service, CSharpNames.Services, id);
        else
            Code.Call(CSharpNames.Service, Text(id), label, label.Length == 0 || service.HasIconText ? Named(argument, icon) : icon);
    }

    private void Group(ArchitectureGroup group) {
        string id = group.Id.ToString(), label = Title(id, group.HasTitle, group.Title, group.TitleForm), icon = group.HasIcon ? Text(group.Icon.ToString()) : "";
        AddName(id);
        Code.Open(CSharpNames.Group, "group", Text(id), label.Length == 0 && icon.Length > 0 ? Text(id) : label, icon);
        Items(id);
        Code.Close();
    }

    /// <summary>A title as an argument: empty when it is the name.</summary>
    private string Title(string id, bool has, ReadOnlySpan<char> title, TextForm form) {
        if (!has)
            return "\"\"";
        if (IsMarkup(title))
            Code.Lost("A title has tags, an icon or a formula, which the builder writes as text.");
        string label = Label(title, form);
        return label == Text(id) ? "" : label;
    }

    private void Edge(ArchitectureEdge edge) {
        Comments(edge.Node.Span.Start);
        ArchitectureArrows arrows = (edge.FromEnd == FlowchartArrowHead.None ? 0 : ArchitectureArrows.Start) | (edge.ToEnd == FlowchartArrowHead.None ? 0 : ArchitectureArrows.End);
        if (IsMarkup(edge.Title))
            Code.Lost("A title has tags, an icon or a formula, which the builder writes as text.");
        string label = edge.TitleSpan.IsEmpty ? "" : Label(edge.Title, edge.TitleForm);
        bool isSideways = edge.FromPort == ArchitecturePort.Right && edge.ToPort == ArchitecturePort.Left; // as the builder draws it unasked
        bool isNamed = isSideways || label.Length == 0;
        string? from = isSideways ? null : Of(edge.FromPort), to = isSideways ? null : Of(edge.ToPort), ends = arrows == 0 ? null : Of(arrows);
        Code.Call(CSharpNames.Edge, Text(edge.From.ToString()), Text(edge.To.ToString()), label,
            isNamed ? Named(CSharpNames.FromPortArgument, from) : from, isNamed ? Named(CSharpNames.ToPortArgument, to) : to, isNamed ? Named(CSharpNames.ArrowsArgument, ends) : ends,
            edge.IsFromGroup && IsGrouped(edge.From) ? $"{CSharpNames.FromGroupArgument}: true" : null, edge.IsToGroup && IsGrouped(edge.To) ? $"{CSharpNames.ToGroupArgument}: true" : null);
    }

    /// <summary>Whether something stands in a group; Mermaid ignores <c>{group}</c> otherwise.</summary>
    private bool IsGrouped(ReadOnlySpan<char> id) => Model.Diagram.As<ArchitectureDiagram>().TryFindItem(id, out SyntaxNode item)
        && !(item.Kind == SyntaxKind.ArchitectureService ? item.As<ArchitectureService>().ParentSpan : item.As<ArchitectureJunction>().ParentSpan).IsEmpty;

    private void Align(string[] words) {
        if (words.Length > 1)
            Code.Call(words[0] == "row" ? CSharpNames.AlignRow : CSharpNames.AlignColumn, words[1..].Select(Text).ToArray());
    }
}
