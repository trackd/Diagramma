using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A C4 diagram as C#: the elements in their boundaries, the relations, then colours.</summary>
internal sealed class CSharpC4(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private const string NotDrawn = "A C4 diagram draws no sprites, tags and links, and no description of a relation. The builder has none of them.";
    private static readonly string[] s_plain = ["alias", "label", "descr", "sprite", "tags", "link"], s_technical = ["alias", "label", "techn", "descr", "sprite", "tags", "link"];
    private static readonly string[] s_boundary = ["alias", "label", "type", "tags", "link"], s_typed = ["alias", "label", "tags", "link"], s_node = ["alias", "label", "type", "descr", "", "tags", "link"];
    private static readonly string[] s_relation = ["from", "to", "label", "techn", "descr", "sprite", "tags", "link"], s_indexed = ["", .. s_relation];
    private static readonly string[] s_elementStyle = ["alias", "bgColor", "fontColor", "borderColor", "shadowing", "shape", "sprite", "techn", "legendText", "legendSprite"];
    private static readonly string[] s_relationStyle = ["from", "to", "textColor", "lineColor", "offsetX", "offsetY"];
    private readonly Dictionary<string, C4Element> _elements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<C4Boundary>> _boundaries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _renamed = new(StringComparer.Ordinal);

    protected override string Factory {
        get {
            var arguments = new List<string>();
            C4Diagram diagram = Model.Diagram.As<C4Diagram>();
            if (diagram.Kind != C4DiagramKind.Context)
                arguments.Add(Of(diagram.Kind));
            string direction = DirectionIn([Model.Diagram]);
            if (direction.Length > 0)
                arguments.Add($"{CSharpNames.DirectionArgument}: {direction}");
            int shapes = 0, boundaries = 0;
            foreach (SyntaxNode node in Model.Nodes) {
                if (node.Kind != SyntaxKind.C4Style || node.As<C4Style>().Kind != C4StyleKind.UpdateLayoutConfig)
                    continue;
                int at = 0;
                foreach (C4Argument argument in node.Children<C4Argument>()) {
                    int count = Number(argument.Value);
                    if (count > 0 && at == 0)
                        shapes = count;
                    else if (count > 0 && at == 1)
                        boundaries = count;
                    at++;
                }
            }
            if (shapes > 0)
                arguments.Add(string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.ShapesPerRowArgument}: {shapes}"));
            if (boundaries > 0)
                arguments.Add(string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.BoundariesPerRowArgument}: {boundaries}"));
            return $"{CSharpNames.C4}({string.Join(", ", arguments)})";
        }
    }

    protected override (string Before, string After) IdBetween => ("Person(", ", \"");

    protected override string Declare(List<string> names, Func<int, string> label) {
        C4Builder builder = MermaidDiagram.C4();
        for (int i = 0; i < names.Count; i++)
            builder.Person(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.C4Element) {
                _elements[node.As<C4Element>().Alias.ToString()] = node.As<C4Element>(); // the last one counts
            }
            else if (node.Kind == SyntaxKind.C4Boundary) {
                string alias = node.As<C4Boundary>().Alias.ToString();
                if (!_boundaries.TryGetValue(alias, out List<C4Boundary>? parts))
                    _boundaries[alias] = parts = [];
                parts.Add(node.As<C4Boundary>());
            }
        }
        foreach (string alias in _boundaries.Keys) {
            // Mermaid keeps elements and boundaries apart, so that one of each may have a name.
            string name = alias;
            for (int i = 2; _elements.ContainsKey(name) || (name != alias && _boundaries.ContainsKey(name)); i++)
                name = string.Create(CultureInfo.InvariantCulture, $"{alias} {i}");
            _renamed[alias] = name;
        }
        Items(Model.Diagram);
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.C4Relationship)
                Relation(node.As<C4Relationship>());
        }
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.C4Style)
                TryShared(node);
            else if (node.As<C4Style>().Kind != C4StyleKind.UpdateLayoutConfig)
                Style(node, node.As<C4Style>().Kind == C4StyleKind.UpdateRelStyle);
        }
    }

    private void Items(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind == SyntaxKind.C4Element) {
                Comments(node.Span.Start);
                Element(node.As<C4Element>().Alias.ToString());
            }
            else if (node.Kind == SyntaxKind.C4Boundary) {
                Comments(node.Span.Start);
                Boundary(node.As<C4Boundary>().Alias.ToString());
            }
        }
    }

    private void Element(string alias) {
        if (IsKnown(alias))
            return;
        AddName(alias);
        C4Element element = _elements[alias];
        string method = element.Kind switch {
            C4ElementKind.Person or C4ElementKind.PersonExt => CSharpNames.Person,
            C4ElementKind.System or C4ElementKind.SystemExt => CSharpNames.System,
            C4ElementKind.SystemDb or C4ElementKind.SystemDbExt => CSharpNames.SystemDatabase,
            C4ElementKind.SystemQueue or C4ElementKind.SystemQueueExt => CSharpNames.SystemQueue,
            C4ElementKind.Container or C4ElementKind.ContainerExt => CSharpNames.Container,
            C4ElementKind.ContainerDb or C4ElementKind.ContainerDbExt => CSharpNames.ContainerDatabase,
            C4ElementKind.ContainerQueue or C4ElementKind.ContainerQueueExt => CSharpNames.ContainerQueue,
            C4ElementKind.Component or C4ElementKind.ComponentExt => CSharpNames.Component,
            C4ElementKind.ComponentDb or C4ElementKind.ComponentDbExt => CSharpNames.ComponentDatabase,
            _ => CSharpNames.ComponentQueue,
        };
        bool isTechnical = element.Kind >= C4ElementKind.Container;
        Dictionary<string, C4Argument> given = Read(element.Node, isTechnical ? s_technical : s_plain);
        string label = Title(alias, given), technology = Argument(given, "techn"), description = Argument(given, "descr");
        bool inOrder = label.Length > 0;
        Code.Call(method, Text(alias), label, inOrder ? technology : Named(CSharpNames.TechnologyArgument, technology),
            inOrder && (technology.Length > 0 || !isTechnical) ? description : Named(CSharpNames.DescriptionArgument, description),
            element.IsExternal ? $"{CSharpNames.ExternalArgument}: true" : null);
        Tags($"UpdateElementStyle({Id(alias)}", given);
    }

    private void Boundary(string alias) {
        string name = _renamed[alias];
        if (IsKnown(name))
            return;
        AddName(name);
        List<C4Boundary> parts = _boundaries[alias];
        C4Boundary head = parts[^1];
        bool isNode = head.Kind >= C4BoundaryKind.DeploymentNode;
        Dictionary<string, C4Argument> given = Read(head.Node, isNode ? s_node : head.Kind == C4BoundaryKind.Boundary ? s_boundary : s_typed);
        string type = given.ContainsKey("type") ? Argument(given, "type") is { Length: > 0 } text ? text : "\"\"" : head.Kind switch {
            C4BoundaryKind.EnterpriseBoundary => "\"ENTERPRISE\"",
            C4BoundaryKind.SystemBoundary => "\"SYSTEM\"",
            C4BoundaryKind.ContainerBoundary => "\"CONTAINER\"",
            _ => "",
        };
        string direction = DirectionIn(parts.ConvertAll(part => part.Node)), description = Named(CSharpNames.DescriptionArgument, Argument(given, "descr")) ?? "", label = Title(alias, given);
        var rest = new List<string>();
        if (type.Length > 0)
            rest.Add($"{CSharpNames.TypeArgument}: {type}");
        if (description.Length > 0)
            rest.Add(description);
        if (direction.Length > 0)
            rest.Add($"{CSharpNames.DirectionArgument}: {direction}");
        if (label.Length == 0 && (rest.Count > 0 || name != alias))
            label = Text(alias);
        Code.Open(isNode ? CSharpNames.DeploymentNode : CSharpNames.Boundary, isNode ? "node" : "boundary", Text(name), label);
        foreach (C4Boundary part in parts)
            Items(part.Node);
        Code.Close(string.Join(", ", rest));
        Tags($"UpdateElementStyle({Id(name)}", given);
    }

    private void Relation(C4Relationship relation) {
        Comments(relation.Node.Span.Start);
        Dictionary<string, C4Argument> given = Read(relation.Node, relation.HasIndex ? s_indexed : s_relation);
        int written = 0;
        foreach (C4Argument _ in relation.Node.Children<C4Argument>())
            written++;
        if (written < (relation.HasIndex ? 4 : 3) || !given.TryGetValue("from", out C4Argument from) || !given.TryGetValue("to", out C4Argument to)) {
            Code.Remark("Mermaid does not draw a relation without a label: " + relation.Node.Text.ToString());
            return;
        }
        if (given.TryGetValue("descr", out C4Argument description) && !description.Value.Trim().IsEmpty)
            Code.Lost(NotDrawn);
        string label = Argument(given, "label"), technology = Argument(given, "techn");
        Code.Call(CSharpNames.Relation, Text(End(from)), Text(End(to)), label, label.Length > 0 ? technology : Named(CSharpNames.TechnologyArgument, technology),
            relation.Kind == C4RelationKind.OneWay ? null : $"{CSharpNames.KindArgument}: {Of(relation.Kind)}");
        Tags($"UpdateRelStyle({Id(End(from))}, {Id(End(to))}", given);
    }

    private void Style(SyntaxNode node, bool isRelation) {
        Dictionary<string, C4Argument> given = Read(node, isRelation ? s_relationStyle : s_elementStyle);
        var names = new List<C4Argument>();
        foreach (string slot in (string[])(isRelation ? ["from", "to"] : ["alias"])) {
            if (!given.Remove(slot, out C4Argument name))
                return;
            names.Add(name);
        }
        string fill = "", text = "", stroke = "";
        var rest = new List<string>();
        bool isPlain = true;
        foreach ((string slot, C4Argument argument) in given) {
            if (slot is "offsetX" or "offsetY") {
                int pixels = Number(argument.Value);
                if (pixels != 0)
                    rest.Add(string.Create(CultureInfo.InvariantCulture, $"{(slot == "offsetX" ? CSharpNames.MoveXArgument : CSharpNames.MoveYArgument)}: {pixels}"));
            }
            else if (slot is "bgColor" or "fontColor" or "borderColor" or "textColor" or "lineColor" && TryColor(argument.Value.Trim(), out int rgb, out byte alpha)) {
                string color = Ink(rgb, alpha);
                if (slot == "bgColor")
                    fill = color;
                else if (slot is "fontColor" or "textColor")
                    text = color;
                else
                    stroke = color;
            }
            else {
                isPlain = false;
            }
        }
        if (!isPlain) {
            Raw(Rewrite(node.Span, names.ConvertAll(name => name.ValueSpan).ToArray()), "The builder's styles have only colours: Raw has the other parts.");
            return;
        }
        string style = string.Join(", ", ((string[])[Part(CSharpNames.Fill, fill), Part(CSharpNames.Stroke, stroke), Part(CSharpNames.TextColor, text)]).Where(part => part.Length > 0));
        if (style.Length > 0)
            style = $"new {CSharpNames.StyleType} {{ {style} }}";
        if (style.Length + rest.Count == 0)
            return;
        if (isRelation)
            Code.Call(CSharpNames.RelationStyle, [Text(End(names[0])), Text(End(names[1])), style, .. rest]);
        else
            Code.Call(CSharpNames.Style, style, Text(End(names[0])));

        static string Part(string name, string value) {
            return value.Length == 0 ? "" : $"{name} = {value}";
        }
    }

    /// <summary>The builder's name of what a relation or a style is about.</summary>
    private string End(C4Argument argument) {
        string alias = argument.Value.Trim().ToString();
        return !_elements.ContainsKey(alias) && _renamed.TryGetValue(alias, out string? name) ? name : alias;
    }

    /// <summary>The arguments by the names of their places.</summary>
    private Dictionary<string, C4Argument> Read(SyntaxNode node, string[] slots) {
        var given = new Dictionary<string, C4Argument>(StringComparer.Ordinal);
        int at = 0;
        foreach (C4Argument argument in node.Children<C4Argument>()) {
            string name = argument.IsNamed ? argument.Name[1..].Trim().ToString() : at < slots.Length ? slots[at] : "";
            if (at++ >= slots.Length || name.Length == 0 || (argument.Value.Trim().IsEmpty && name is "sprite" or "tags" or "link"))
                continue;
            if (name is "sprite" or "tags" or "link")
                Code.Lost(NotDrawn);
            else if (name is "alias" or "parentBoundary" or "typeC4Shape" or "nodeType" && argument.IsNamed)
                Code.Lost("A named argument changes the name, the kind or the place of an element, which the builder takes where it is added.");
            else
                given[name] = argument;
        }
        return given;
    }

    private static string Title(string alias, Dictionary<string, C4Argument> given) {
        string label = Argument(given, "label");
        return label.Length == 0 ? "\"\"" : label == Text(alias) ? "" : label;
    }

    private static string Argument(Dictionary<string, C4Argument> given, string slot) {
        if (!given.TryGetValue(slot, out C4Argument argument) || argument.Value.Trim().IsEmpty)
            return "";
        return QuotedLabel(argument.Value.Trim(), argument.ValueForm);
    }

    /// <summary>The texts with tags, icons or formulas, set again as they are written.</summary>
    private void Tags(string statement, Dictionary<string, C4Argument> given) {
        string fields = "";
        foreach ((string slot, C4Argument argument) in given) {
            if (slot is "label" or "techn" or "descr" or "type" && IsMarkup(argument.Value))
                fields += $", ${slot}=\"{argument.Value.Trim()}\"";
        }
        if (fields.Length > 0)
            Raw($"{statement}{fields})", "A builder writes a label as text: Raw has those with tags, icons and formulas.");
    }

    private string DirectionIn(List<SyntaxNode> parts) {
        string direction = "";
        foreach (SyntaxNode part in parts) {
            foreach (SyntaxNode node in part.Children()) {
                if (node.Kind == SyntaxKind.Setting && node.As<Setting>() is { Name: "direction" } setting)
                    direction = setting.Value.ToString() switch { "LR" => Of(DiagramDirection.LeftToRight), "RL" => Of(DiagramDirection.RightToLeft), "BT" => Of(DiagramDirection.BottomToTop), _ => Of(DiagramDirection.TopToBottom) };
            }
        }
        return parts[0] == Model.Diagram && direction == Of(DiagramDirection.TopToBottom) ? "" : direction;
    }

    /// <summary>The whole number a text starts with, or 0.</summary>
    private static int Number(ReadOnlySpan<char> text) {
        text = text.Trim();
        int end = text is ['-' or '+', ..] ? 1 : 0;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
            end++;
        return int.TryParse(text[..end], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : 0;
    }
}
