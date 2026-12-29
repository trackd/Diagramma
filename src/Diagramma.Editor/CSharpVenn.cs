using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A Venn diagram as C#: its sets and what they have in common, each with its texts and its style.</summary>
internal sealed class CSharpVenn(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly Dictionary<string, List<VennText>> _texts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<StyleDeclaration>> _styles = new(StringComparer.Ordinal);
    private readonly HashSet<string> _areas = new(StringComparer.Ordinal);

    protected override string Factory => $"{CSharpNames.Venn}()";

    protected override (string Before, string After) IdBetween => ("set ", "[");

    protected override string Declare(List<string> names, Func<int, string> label) {
        VennBuilder builder = MermaidDiagram.Venn();
        for (int i = 0; i < names.Count; i++)
            builder.Set(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.VennText) {
                var text = node.As<VennText>();
                string area = Key(text.TryGetArea(out VennArea owner) ? owner.Members : text.Members);
                if (!_texts.TryGetValue(area, out List<VennText>? texts))
                    _texts.Add(area, texts = []);
                texts.Add(text);
            }
            else if (node.Kind == SyntaxKind.VennStyle) {
                var style = node.As<VennStyle>();
                string area = Key(style.Members);
                if (!_styles.TryGetValue(area, out List<StyleDeclaration>? styles))
                    _styles.Add(area, styles = []);
                foreach (StyleDeclaration declaration in style.Declarations)
                    styles.Add(declaration);
            }
        }
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            if (node.Kind == SyntaxKind.VennArea)
                Area(node.As<VennArea>());
            else if (node.Kind is not (SyntaxKind.VennText or SyntaxKind.VennStyle))
                TryShared(node);
        }
        foreach ((string area, _) in _texts)
            Code.Lost($"The texts of {area.Replace('\n', ',')}, which is no part of the diagram.");
    }

    private void Area(VennArea area) {
        const double Smallest = 0;
        var names = new List<string>();
        foreach (VennMember member in area.Members)
            names.Add(member.Name.ToString());
        string key = Key(area.Members);
        // The builder has each part once, and no set without a size.
        if (!_areas.Add(key) || (area.IsUnion ? key.Split('\n').Length != names.Count || names.Count < 2 : area.Size <= Smallest)) {
            Again(area);
            return;
        }
        if (!area.IsUnion)
            AddName(names[0]);
        string who = area.IsUnion ? $"[{string.Join(", ", names.ConvertAll(Text))}]" : Text(names[0]);
        string label = area.HasLabel ? Plain(area.Label, area.LabelForm) : "";
        if (!area.IsUnion && label == names[0])
            label = "";
        string? size = area.Size is { } given ? Named(CSharpNames.SizeArgument, CSharpText.Number(given)) : null;
        string? style = Named(CSharpNames.StyleArgument, Look(key, names, area.IsUnion));
        string call = area.IsUnion ? CSharpNames.Union : CSharpNames.Set, shown = label.Length > 0 ? Text(label) : "";
        if (!_texts.Remove(key, out List<VennText>? texts)) {
            Code.Call(call, who, shown, size, style);
            return;
        }
        Code.Open(call, area.IsUnion ? "both" : "set", who, shown);
        foreach (VennText text in texts) {
            string words = text.HasLabel ? Plain(text.Label, text.LabelForm) : Plain(text.Id, text.IdForm);
            string? color = null;
            if (_styles.Remove(text.Id.ToString(), out List<StyleDeclaration>? looks)) {
                foreach (StyleDeclaration look in looks) {
                    if (look.Property is "color" && Color(look) is { } ink)
                        color = ink;
                    else
                        Code.Lost($"The style {look.Property}: {look.Value} of the text {words}.");
                }
            }
            if (color is null)
                Code.Plain(CSharpNames.VennText, CSharpNames.VennTexts, words);
            else
                Code.Call(CSharpNames.VennText, Text(words), color);
        }
        string rest = string.Join(", ", new List<string?> { size, style }.FindAll(argument => argument is not null));
        Code.Close(rest, lambdaName: shown.Length == 0 && rest.Length > 0 ? CSharpNames.ContentArgument : "");
    }

    /// <summary>The style of a part, as far as the builder has one; Raw gets the rest.</summary>
    private string Look(string area, List<string> names, bool isUnion) {
        if (!_styles.Remove(area, out List<StyleDeclaration>? declarations))
            return "";
        string fill = "", stroke = "", text = "", width = "";
        var others = new List<string>();
        foreach (StyleDeclaration declaration in declarations) {
            ReadOnlySpan<char> value = declaration.Value.Trim().Trim('"');
            switch (declaration.Property) {
                case "fill" when Color(declaration) is { } color:
                    fill = color;
                    break;
                case "color" when Color(declaration) is { } color:
                    text = color;
                    break;
                case "stroke" when !isUnion && Color(declaration) is { } color:
                    stroke = color;
                    break;
                case "stroke-width" when !isUnion && int.TryParse(value.EndsWith("px") ? value[..^2] : value, NumberStyles.None, CultureInfo.InvariantCulture, out int pixels) && pixels is > 0 and <= 100:
                    width = CSharpText.Number(pixels);
                    break;
                default:
                    others.Add($"{declaration.Property}:{declaration.Value}");
                    break;
            }
        }
        if (others.Count > 0)
            Raw($"style {string.Join(',', names.ConvertAll(Id))} {string.Join(',', others)}", "A set has only fill, stroke, colour and width in the builder, and a union only fill and colour: Raw has the other styles.");
        return Style(fill, stroke, text, width);
    }

    private static string? Color(StyleDeclaration declaration) =>
        TryColor(declaration.Value.Trim().Trim('"'), out int rgb, out byte alpha) && alpha == 255 ? CSharpText.Color(rgb) : null;

    private void Again(VennArea area) {
        var names = new List<SourceSpan>();
        foreach (VennMember member in area.Members) {
            AddName(member.Name.ToString());
            names.Add(member.NameSpan);
        }
        Raw(Rewrite(area.Node.Span, names.ToArray()), "The builder has each set and union once, and gives a set a size above zero: Raw has the others.");
    }

    /// <summary>What names a part: its sets, whatever their order.</summary>
    private static string Key(SyntaxChildren<VennMember> members) {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (VennMember member in members)
            names.Add(member.Name.ToString());
        return string.Join('\n', names);
    }
}
