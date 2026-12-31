using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A radar chart as C#: its axes, its curves with the values in the order of the axes, and its scale.</summary>
internal sealed class CSharpRadar(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Radar}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        var axes = new List<string>();
        RadarOption? min = null, max = null, ticks = null, shape = null, legend = null;
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.RadarAxis)
                axes.Add(node.As<RadarAxis>().Id.ToString());
        }
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            switch (node.Kind) {
                case SyntaxKind.RadarAxis:
                    Axis(node.As<RadarAxis>());
                    break;
                case SyntaxKind.RadarCurve:
                    Curve(node.As<RadarCurve>(), axes);
                    break;
                case SyntaxKind.RadarOption:
                    RadarOption option = node.As<RadarOption>();
                    _ = option.Kind switch {
                        RadarOptionKind.Min => min = option,
                        RadarOptionKind.Max => max = option,
                        RadarOptionKind.Ticks => ticks = option,
                        RadarOptionKind.Graticule => shape = option,
                        _ => legend = option,
                    };
                    break;
                default:
                    TryShared(node);
                    break;
            }
        }
        Scale(min, max);
        Grid(shape, ticks);
        if (legend is { IsLegendShown: false })
            Code.Call(CSharpNames.HideLegend);
    }

    private void Axis(RadarAxis axis) {
        string id = axis.Id.ToString(), name = id, label = axis.HasLabel ? Plain(axis.Label, hasEscapes: true) : id;
        for (int i = 2; IsKnown(name); i++)
            name = $"{id} {CSharpText.Number(i)}";
        AddName(name);
        if (label == name)
            Code.Plain(CSharpNames.Axis, CSharpNames.Axes, name);
        else
            Code.Call(CSharpNames.Axis, Text(name), Text(label));
    }

    private void Curve(RadarCurve curve, List<string> axes) {
        var arguments = new List<string?> { Text(curve.HasLabel ? Plain(curve.Label, hasEscapes: true) : curve.Id.ToString()) };
        var keyed = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (RadarValue value in curve.Values) {
            if (value.IsKeyed)
                keyed.TryAdd(value.Key.ToString(), value.Value);
            else
                arguments.Add(CSharpText.Number(value.Value));
        }
        foreach (string axis in axes) {
            if (keyed.TryGetValue(axis, out double value))
                arguments.Add(CSharpText.Number(value));
        }
        Code.Call(CSharpNames.RadarCurve, arguments.ToArray());
    }

    private void Scale(RadarOption? min, RadarOption? max) {
        if (min is null && max is null)
            return;
        double low = min?.Number ?? 0;
        if (low < 0 || max?.Number <= low) {
            foreach (RadarOption? option in (ReadOnlySpan<RadarOption?>)[min, max]) {
                if (option is { } written)
                    Raw(written.Node.Text, "Range takes a highest value above the lowest one: Raw has these as they are.");
            }
            return;
        }
        string? high = max is { } most ? CSharpText.Number(most.Number) : null;
        Code.Call(CSharpNames.Range, min is null ? null : CSharpText.Number(low), min is null ? Named(CSharpNames.MaxArgument, high) : high);
    }

    private void Grid(RadarOption? shape, RadarOption? ticks) {
        string? rings = null;
        if (ticks is { } given) {
            if (given.Number >= 1 && given.Number == Math.Floor(given.Number) && given.Number <= int.MaxValue)
                rings = Named(CSharpNames.TicksArgument, CSharpText.Number(given.Number));
            else
                Raw(given.Node.Text, "A grid has a whole number of rings in the builder: Raw has another one.");
        }
        string? form = shape is { Graticule: RadarGraticule.Polygon } ? Of(RadarGraticule.Polygon) : null;
        if (form is not null || rings is not null)
            Code.Call(CSharpNames.Graticule, form, rings);
    }
}
