using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A Wardley map as C#: its components and pipelines, what depends on what, and what stands on the map.</summary>
internal sealed class CSharpWardley(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private int _annotations;

    protected override string Factory => $"{CSharpNames.Wardley}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        // Mermaid keeps the last component of a name, and one of a pipeline may have the name of another.
        var last = new Dictionary<string, SyntaxNode>(StringComparer.Ordinal);
        var pipelines = new Dictionary<string, SyntaxNode>(StringComparer.Ordinal);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.WardleyComponent)
                last[Name(node.As<WardleyComponent>().Name)] = node;
        }
        foreach ((string name, _) in last)
            AddName(name);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.WardleyPipeline && IsFree(node.As<WardleyPipeline>()))
                pipelines[Name(node.As<WardleyPipeline>().Name)] = node;
        }
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            Comments(node.Span.Start);
            switch (node.Kind) {
                case SyntaxKind.WardleyComponent: {
                    string name = Name(node.As<WardleyComponent>().Name);
                    if (written.Add(name))
                        Component(last[name].As<WardleyComponent>(), name); // in the place of the first one, as Mermaid has it
                    else
                        Code.Lost($"The first of two components {name}, of which Mermaid draws only the last one.");
                    break;
                }
                case SyntaxKind.WardleyPipeline: {
                    WardleyPipeline pipeline = node.As<WardleyPipeline>();
                    string name = Name(pipeline.Name);
                    if (pipelines.ContainsValue(node) && written.Contains(name))
                        Pipeline(pipeline, name);
                    else
                        Raw(node.Text, "A pipeline stands behind its component in the builder, once, and its components have names of their own: Raw has the others.");
                    break;
                }
                case SyntaxKind.WardleyLink:
                    Link(node.As<WardleyLink>());
                    break;
                case SyntaxKind.WardleyEvolve: {
                    WardleyEvolve evolve = node.As<WardleyEvolve>();
                    string name = Name(evolve.Name);
                    if (IsKnown(name))
                        Code.Call(CSharpNames.Evolve, Text(name), Share(evolve.Target));
                    else
                        Code.Lost($"The evolution of {name}, which is no component.");
                    break;
                }
                case SyntaxKind.WardleyMark:
                    Mark(node.As<WardleyMark>());
                    break;
                case SyntaxKind.WardleyEvolution:
                    Stages(node.As<WardleyEvolution>());
                    break;
                case SyntaxKind.WardleySize:
                    WardleySize size = node.As<WardleySize>();
                    if (size is { Width: > 0, Height: > 0 })
                        Code.Call(CSharpNames.Size, CSharpText.Number(size.Width), CSharpText.Number(size.Height));
                    else
                        Raw(node.Text, "A map has a size above zero in the builder: Raw has another one.");
                    break;
                default:
                    TryShared(node);
                    break;
            }
        }
    }

    /// <summary>Whether all components of a pipeline have names that nothing else has, which are then taken.</summary>
    private bool IsFree(WardleyPipeline pipeline) {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (WardleyComponent component in pipeline.Components) {
            string name = Name(component.Name);
            if (IsKnown(name) || !names.Add(name))
                return false;
        }
        foreach (string name in names)
            AddName(name);
        return true;
    }

    private void Component(WardleyComponent component, string name) {
        (string? up, string? right) = Place(component.Visibility, component.Evolution);
        if (component.Kind == WardleyComponentKind.Anchor) {
            Code.Call(CSharpNames.Anchor, Text(name), up, right);
        }
        else {
            Code.Call(CSharpNames.Component, Text(name), up, right, component.Strategy == WardleyStrategy.None ? null : Of(component.Strategy),
                component.HasInertia ? Named(CSharpNames.InertiaArgument, "true") : null, Offset(component));
        }
        _ = Plain(component.Name, component.NameForm); // says what a name loses
    }

    private void Pipeline(WardleyPipeline pipeline, string name) {
        Code.Open(CSharpNames.Pipeline, "pipeline", Text(name));
        foreach (WardleyComponent component in pipeline.Components) {
            Comments(component.Node.Span.Start);
            Code.Call(CSharpNames.Component, Text(Name(component.Name)), Share(component.Evolution), Offset(component));
        }
        Code.Close();
    }

    private static string? Offset(WardleyComponent component) =>
        component.LabelOffset is var (x, y) ? Named(CSharpNames.LabelOffsetArgument, string.Create(CultureInfo.InvariantCulture, $"({x}, {y})")) : null;

    private void Link(WardleyLink link) {
        string from = Name(link.From), to = Name(link.To);
        if (!IsKnown(from) || !IsKnown(to)) {
            Code.Lost($"The line from {from} to {to}, one of which is no component.");
            return;
        }
        string? label = link.HasLabel ? Plain(link.Label) : null;
        if (link.Flow != WardleyFlow.None && link.IsDashed)
            Raw(link.Node.Text, "A line with a flow is not dashed in the builder: Raw has those that are.");
        else if (link.Flow == WardleyFlow.None)
            Code.Call(CSharpNames.Depends, Text(from), Text(to), label is null ? null : Text(label), link.IsDashed ? Named(CSharpNames.DashedArgument, "true") : null);
        else
            Code.Call(CSharpNames.MapFlow, Text(from), Text(to), label is null ? null : Text(label), link.Flow == WardleyFlow.Forward ? null : Named(CSharpNames.FlowArgument, Of(link.Flow)));
    }

    private void Mark(WardleyMark mark) {
        (string? up, string? right) = Place(mark.Visibility, mark.Evolution);
        if (mark.Kind == WardleyMarkKind.Annotations) {
            Code.Call(CSharpNames.AnnotationList, up, right);
            return;
        }
        string text = Text(Plain(mark.Text, mark.TextForm, hasEscapes: true));
        if (mark.Kind == WardleyMarkKind.Annotation) {
            Code.Call(CSharpNames.MapAnnotation, text, up, right, mark.Number == _annotations + 1 ? null : Named(CSharpNames.NumberArgument, CSharpText.Number(mark.Number)));
            _annotations = mark.Number;
            return;
        }
        Code.Call(mark.Kind switch {
            WardleyMarkKind.Accelerator => CSharpNames.Accelerator,
            WardleyMarkKind.Deaccelerator => CSharpNames.Deaccelerator,
            _ => CSharpNames.MapNote,
        }, text, up, right);
    }

    private void Stages(WardleyEvolution evolution) {
        var names = new List<string>();
        var ends = new List<string>();
        double before = 0;
        bool isOrdered = true;
        foreach (WardleyStage stage in evolution.Stages) {
            names.Add(Text(Name(stage.Name) + (stage.HasSecondName ? " / " + Name(stage.SecondName) : "")));
            if (stage.Boundary is not { } end)
                continue;
            isOrdered &= end > before && end <= 1;
            before = end;
            ends.Add(CSharpText.Number(end));
        }
        if (!isOrdered || (ends.Count > 0 && ends.Count < names.Count))
            Raw(evolution.Node.Text, "Stages takes an end for each stage or none: Raw has others.");
        else if (ends.Count == 0)
            Code.Call(CSharpNames.Stages, names.ToArray());
        else
            Code.Call(CSharpNames.Stages, $"[{string.Join(", ", names)}]", $"[{string.Join(", ", ends)}]");
    }

    // Named, because one would expect x before y.
    private static (string? Visibility, string? Evolution) Place(double visibility, double evolution) =>
        (Named(CSharpNames.VisibilityArgument, Share(visibility)), Named(CSharpNames.EvolutionArgument, Share(evolution)));

    /// <summary>A part of the map, which the source's model has in percent.</summary>
    private static string Share(double percent) => CSharpText.Number(Math.Round(percent, 10) / 100);

    private static string Name(ReadOnlySpan<char> written) => Escaped(written);
}
