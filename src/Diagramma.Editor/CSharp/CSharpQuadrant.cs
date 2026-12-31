using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Quadrant;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A quadrant chart as C#: its axes, its quarters and its points, each point with the looks of its class.</summary>
internal sealed class CSharpQuadrant(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    /// <summary>What a point says of its looks, or its class.</summary>
    private struct Look {
        public string Fill, Stroke, Radius, Width;
    }

    private readonly Dictionary<string, SyntaxNode> _classes = new(StringComparer.Ordinal);

    protected override string Factory => $"{CSharpNames.Quadrant}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        string?[] quarters = new string?[4];
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.QuadrantLabel && node.As<QuadrantLabel>() is { Index: >= 1 and <= 4 } quarter) {
                quarters[quarter.Index - 1] = Text(Words(quarter.Text));
            }
            else if (node.Kind == SyntaxKind.StyleClassDefinition) {
                foreach (SourceSpan name in node.As<StyleClassDefinition>().Names)
                    _classes[name.Of(Model.Document.Source).ToString()] = node;
            }
            else if (node.Kind == SyntaxKind.QuadrantPoint) {
                used.Add(node.As<QuadrantPoint>().Class.ToString());
            }
        }
        bool hasQuarters = false;
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            switch (node.Kind) {
                case SyntaxKind.QuadrantAxis:
                    QuadrantAxis axis = node.As<QuadrantAxis>();
                    Code.Call(axis.Axis == QuadrantAxisKind.X ? CSharpNames.QuadrantXAxis : CSharpNames.QuadrantYAxis, Text(Words(axis.Low)), axis.HasHigh ? Text(Words(axis.High)) : null);
                    break;
                case SyntaxKind.QuadrantLabel when !hasQuarters:
                    hasQuarters = true;
                    Code.Call(CSharpNames.Quadrants, Named(CSharpNames.TopRight, quarters[0]), Named(CSharpNames.TopLeft, quarters[1]), Named(CSharpNames.BottomLeft, quarters[2]), Named(CSharpNames.BottomRight, quarters[3]));
                    break;
                case SyntaxKind.QuadrantPoint:
                    Point(node.As<QuadrantPoint>());
                    break;
                case SyntaxKind.StyleClassDefinition:
                    foreach (SourceSpan name in node.As<StyleClassDefinition>().Names) {
                        if (!used.Contains(name.Of(Model.Document.Source).ToString()))
                            Code.Lost($"The class {name.Of(Model.Document.Source)}, which no point has.");
                    }
                    break;
                case SyntaxKind.QuadrantLabel:
                    break;
                default:
                    TryShared(node);
                    break;
            }
        }
    }

    private void Point(QuadrantPoint point) {
        var look = new Look { Fill = "", Stroke = "", Radius = "", Width = "" };
        string name = Words(point.Name);
        if (point.HasClass && _classes.TryGetValue(point.Class.ToString(), out SyntaxNode definition))
            Apply(definition, name, ref look);
        Apply(point.Node, name, ref look);
        Code.Call(CSharpNames.Point, Text(name), CSharpText.Number(point.X), CSharpText.Number(point.Y), Named(CSharpNames.RadiusArgument, look.Radius), Named(CSharpNames.StyleArgument, Style(look.Fill, look.Stroke, "", look.Width)));
    }

    private void Apply(SyntaxNode owner, string name, ref Look look) {
        foreach (SyntaxNode child in owner.Children()) {
            if (child.Kind != SyntaxKind.StyleDeclaration)
                continue;
            StyleDeclaration declaration = child.As<StyleDeclaration>();
            ReadOnlySpan<char> value = declaration.Value.Trim();
            bool isNumber = int.TryParse(value.EndsWith("px") ? value[..^2] : value, NumberStyles.None, CultureInfo.InvariantCulture, out int number);
            switch (declaration.Property) {
                case "color" or "stroke-color" when TryColor(value.StartsWith("#") ? value : $"#{value}", out int rgb, out byte alpha) && alpha == 255:
                    if (declaration.Property is "color")
                        look.Fill = CSharpText.Color(rgb);
                    else
                        look.Stroke = CSharpText.Color(rgb);
                    break;
                case "radius" when isNumber:
                    look.Radius = CSharpText.Number(number);
                    break;
                case "stroke-width" when isNumber && number <= 100:
                    look.Width = number == 0 ? "" : CSharpText.Number(number);
                    break;
                default:
                    Code.Lost($"The style {declaration.Property}: {declaration.Value} of {name}.");
                    break;
            }
        }
    }

    /// <summary>A text whose words may stand in quotes, or some of them.</summary>
    private string Words(ReadOnlySpan<char> written) {
        written = written.Trim();
        if (written.StartsWith("\"`") && written.EndsWith("`\""))
            return Plain(written[2..^2], TextForm.Markdown);
        return Plain(written.Contains('"') ? written.ToString().Replace("\"", "", StringComparison.Ordinal) : written);
    }
}
