using System.Globalization;
using System.Numerics;
using Diagramma.Editor;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Editor.Web;

/// <summary>
/// Where the values of a drawing can be dragged. For each part it gives the edge that moves and, by the name of the value, how much a pixel is
/// worth in each direction, read off the drawing itself: the page has one drag for every type.
/// </summary>
internal sealed class Grips {
    private const double Day = 86400;
    private readonly record struct Sample(double Number, float X, float Y);
    private readonly record struct Pull(string Name, double X, double Y);

    private readonly PixelScene _scene;
    private readonly MermaidDocument _document;
    private readonly DiagramModel _model;
    private readonly SyntaxNode _diagram;
    private readonly Dictionary<int, DiagramElement> _elements = [];
    private readonly Dictionary<int, string?> _groups = [];
    private readonly List<(DiagramElement Element, Vector2 Min, Vector2 Max)> _placed = [];
    private readonly double _x, _y; // values per pixel, where one scale holds for the whole drawing
    private readonly Vector2 _centre;
    private readonly float _radius;
    // The circle of a pie is every slice's.
    private string? _centreX, _centreY, _radiusText;
    private readonly bool _isHorizontal, _isOff;

    private Grips(PixelScene scene, MermaidDocument document) {
        (_scene, _document, _model) = (scene, document, DiagramModel.From(document));
        foreach (SyntaxNode node in document.Root.Children()) {
            if (node.Kind is SyntaxKind.CartesianDiagram or SyntaxKind.RadarDiagram)
                _diagram = node;
        }
        foreach (DiagramElement element in _model.Elements) {
            _groups[element.Span.Start] = element.Group;
            if (element.Values.Count > 0)
                _elements[element.Span.Start] = element;
        }
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (Of(i) is { } element) {
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                _placed.Add((element, min, max));
            }
        }
        switch (document.Type) {
            case DiagramType.Gantt:
                _x = Gantt();
                break;
            case DiagramType.XyChart:
                _isHorizontal = _diagram.As<CartesianDiagram>().IsHorizontal;
                double slope = Slope(_placed.ConvertAll(part => new Sample(part.Element.Values[0].Number, IsPoint(part.Min, part.Max) ? (part.Min.X + part.Max.X) / 2 : part.Max.X, IsPoint(part.Min, part.Max) ? (part.Min.Y + part.Max.Y) / 2 : part.Min.Y)), _isHorizontal);
                (_x, _y) = _isHorizontal ? (slope, 0d) : (0d, slope);
                break;
            case DiagramType.Quadrant: {
                Vector2 min = new(float.MaxValue), max = new(float.MinValue);
                for (int i = 0; i < scene.Parts.Count; i++) {
                    if (scene.Parts[i].Kind == ScenePartKind.Group)
                        (min, max) = (Vector2.Min(min, scene.PartBounds(i).Min), Vector2.Max(max, scene.PartBounds(i).Max));
                }
                (_x, _y) = (1 / (max.X - min.X), -1 / (max.Y - min.Y));
                break;
            }
            case DiagramType.Wardley: {
                // Their labels make the parts of components wider on one side, so the middle one of all pairs says the scale.
                _x = Slope(_placed.FindAll(part => part.Element.Values.Count == 2).ConvertAll(part => new Sample(part.Element.Values[0].Number / part.Element.Values[0].Maximum, part.Min.X, 0)), true);
                _y = Slope(_placed.FindAll(part => part.Element.Values.Count == 2).ConvertAll(part => new Sample(part.Element.Values[1].Number / part.Element.Values[1].Maximum, 0, part.Max.Y)), false);
                (int width, int height) = scene.GetSize();
                if (!(_x > 0.5 / width && _x < 2.0 / width))
                    _x = 1 / (width - 96d);
                if (!(-_y > 0.5 / height && -_y < 2.0 / height))
                    _y = -1 / (height - 96d);
                break;
            }
            case DiagramType.Journey:
                _y = -1 / 30d; // a point is 30 pixels
                break;
            case DiagramType.Packet:
                foreach ((DiagramElement element, Vector2 min, Vector2 max) in _placed)
                    _x = Math.Max(_x, (max.X - min.X) / element.Values[0].Number);
                _x = _x > 0 ? 1 / _x : 0;
                break;
            case DiagramType.Radar:
                _isOff = !TryRadar(out _centre);
                break;
            case DiagramType.PieChart:
                // The first slice begins at the top, and all of them are the circle.
                float top = float.MaxValue, bottom = 0, left = float.MaxValue;
                foreach ((_, Vector2 min, Vector2 max) in _placed)
                    (top, bottom, left) = (Math.Min(top, min.Y), Math.Max(bottom, max.Y), Math.Min(left, min.X));
                _radius = (bottom - top) / 2;
                _centre = new(left + _radius, top + _radius);
                _isOff = _placed.Count is < 2 or > 12; // a longer legend is higher than the circle
                break;
            case DiagramType.Sankey:
                _y = Sankey();
                break;
        }
    }

    /// <summary>The grips of a drawing; null for a type that has no values.</summary>
    public static Grips? Read(PixelScene scene, MermaidDocument document) =>
        document.Type is DiagramType.Gantt or DiagramType.XyChart or DiagramType.Quadrant or DiagramType.Wardley or DiagramType.Journey or DiagramType.Packet or DiagramType.Radar or DiagramType.PieChart
            or DiagramType.Sankey or DiagramType.Treemap or DiagramType.Venn ? new Grips(scene, document) : null;

    private DiagramElement? Of(int part) => _scene.Parts[part].SourceSpan is { Length: > 0 } span && _elements.TryGetValue(span.Start, out DiagramElement? element) ? element : null;

    private static bool IsPoint(Vector2 min, Vector2 max) => max.X - min.X == max.Y - min.Y && max.X - min.X < 13;

    /// <summary>Writes the grips of a part, if it has any.</summary>
    public void Write(JsonOutput json, int part) {
        if (_isOff || Of(part) is not { } element)
            return;
        (Vector2 min, Vector2 max) = _scene.PartBounds(part);
        double value = element.Values[0].Number;
        json.StartArray("grips");
        switch (_document.Type) {
            case DiagramType.Gantt:
                Task(json, element);
                break;
            case DiagramType.XyChart when _x != 0 || _y != 0:
                Line(json, IsPoint(min, max) ? "" : _isHorizontal ? "right" : "top", Step(_x + _y), new Pull("Value", _x, _y));
                break;
            case DiagramType.Quadrant:
                Line(json, "", Step(_x), new Pull("Across", _x, 0), new Pull("Up", 0, _y));
                break;
            case DiagramType.Wardley when element.Values.Count == 2:
                Line(json, "", Step(_x) * Math.Max(element.Values[0].Maximum, element.Values[1].Maximum), new Pull("Evolution", _x * element.Values[0].Maximum, 0), new Pull("Visibility", 0, _y * element.Values[1].Maximum));
                break;
            case DiagramType.Journey:
                Line(json, "", 1, new Pull("Score", 0, _y));
                break;
            case DiagramType.Packet when _x > 0:
                Line(json, "right", 1, new Pull("Bits", _x, 0));
                break;
            case DiagramType.Sankey when _y > 0:
                Line(json, "band", Step(_y), new Pull("Value", 0, _y));
                break;
            case DiagramType.Treemap when value > 0: {
                string edge = MovingEdge(element, min, max);
                bool isAcross = edge is "left" or "right";
                double worth = value / (isAcross ? max.X - min.X : max.Y - min.Y) * (edge is "left" or "top" ? -1 : 1);
                Line(json, edge, Step(worth), new Pull("Value", isAcross ? worth : 0, isAcross ? 0 : worth));
                break;
            }
            case DiagramType.Venn when value > 0 && !IsUnion(element):
                Start(json, "right", "square", Step(2 * value / ((max.X - min.X) / 2)));
                Number(json, "radius", (max.X - min.X) / 2);
                End(json, new Pull("Size", 1, 0));
                break;
            case DiagramType.Radar: {
                Vector2 spoke = ((min + max) / 2) - _centre;
                double length = spoke.Length(), low = RadarLow();
                if (length > 1 && value > low) {
                    double worth = (value - low) / (length * length);
                    Line(json, "", Step((value - low) / length), new Pull("Value", spoke.X * worth, spoke.Y * worth));
                }
                break;
            }
            case DiagramType.PieChart: {
                double sum = 0, before = 0;
                foreach (DiagramElement slice in _model.Elements) {
                    if (slice.Id == element.Id)
                        before = sum;
                    sum += slice.Values.Count > 0 ? slice.Values[0].Number : 0;
                }
                bool isLast = before + value >= sum;
                if (sum <= value)
                    break;
                Start(json, "", "angle", Step(sum / (2 * Math.PI * Math.Max(1, _radius))));
                json.Text("cx", _centreX ??= Text(_centre.X));
                json.Text("cy", _centreY ??= Text(_centre.Y));
                json.Text("radius", _radiusText ??= Text(_radius));
                Number(json, "before", before);
                Number(json, "others", sum - value);
                Number(json, "turn", (isLast ? before : before + value) / sum); // the edge that moves
                json.Boolean("last", isLast);
                End(json, new Pull("Value", 0, 0));
                break;
            }
        }
        json.EndArray();
    }

    private void Task(JsonOutput json, DiagramElement element) {
        if (_x <= 0)
            return;
        double step = TimeStep();
        bool hasStart = false, hasEnd = false, hasLength = false;
        foreach (DiagramValue value in element.Values) {
            hasStart |= value.Name == "Start";
            hasEnd |= value.Name == "End";
            hasLength |= value.Name == "Length" && double.IsFinite(value.Number);
        }
        bool isPoint = hasLength && element.Values[^1].Number == 0;
        if (hasStart && hasEnd)
            Line(json, "", step, new Pull("Start", _x, 0), new Pull("End", _x, 0));
        else if (hasStart)
            Line(json, "", step, new Pull("Start", _x, 0));
        if (isPoint)
            return;
        if (hasStart && hasEnd)
            Line(json, "left", step, new Pull("Start", _x, 0));
        else if (hasStart && hasLength)
            Line(json, "left", step, new Pull("Start", _x, 0), new Pull("Length", -_x, 0));
        if (hasEnd || hasLength)
            Line(json, "right", step, new Pull(hasEnd ? "End" : "Length", _x, 0));
    }

    /// <summary>A day, unless a date or a length of the chart has a time.</summary>
    private double TimeStep() {
        foreach (DiagramElement element in _model.Elements) {
            foreach (DiagramValue value in element.Values) {
                if (double.IsFinite(value.Number) && value.Number % Day != 0)
                    return Array.Find([1d, 5, 15, 30, 60, 300, 900, 1800, 3600, 10800, 21600], step => step >= _x) is > 0 and var fine ? fine : Day;
            }
        }
        return Day;
    }

    private double Gantt() {
        var starts = new List<Sample>();
        double own = 0;
        foreach ((DiagramElement element, Vector2 min, Vector2 max) in _placed) {
            IReadOnlyList<DiagramValue> values = element.Values;
            if (values[^1].Number == 0 || values[^1].Name == "Start")
                continue; // a milestone stands around its time
            if (values[0].Name == "Start")
                starts.Add(new(values[0].Number, min.X, 0));
            double length = values.Count == 2 && values[1].Name == "End" ? values[1].Number - values[0].Number : values[^1].Name == "Length" ? values[^1].Number : 0;
            if (length > 0 && max.X > min.X)
                own = length / (max.X - min.X);
        }
        return Slope(starts, true) is > 0 and var slope ? slope : own;
    }

    private double Sankey() {
        foreach ((DiagramElement element, _, _) in _placed) {
            // The bar where a link begins is as high as all that goes through it.
            foreach (DiagramLink link in _model.Links) {
                if (link.Span.Start != element.Span.Start)
                    continue;
                double going = 0, coming = 0;
                foreach (DiagramLink other in _model.Links) {
                    double value = double.TryParse(other.Label, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : 0;
                    going += other.From == link.From ? value : 0;
                    coming += other.To == link.From ? value : 0;
                }
                DiagramElement? node = _model.FindElement(link.From);
                for (int i = 0; node is not null && i < _scene.Parts.Count; i++) {
                    if (_scene.Parts[i].Kind == ScenePartKind.Node && _scene.Parts[i].SourceSpan is { } span && span.Start == node.Span.Start && _scene.PartBounds(i) is var bounds && bounds.Max.Y > bounds.Min.Y)
                        return Math.Max(going, coming) / (bounds.Max.Y - bounds.Min.Y);
                }
            }
        }
        return 0;
    }

    private double RadarLow() {
        foreach (SyntaxNode node in _diagram.Children()) {
            if (node.Kind == SyntaxKind.RadarOption && node.As<RadarOption>() is { Kind: RadarOptionKind.Min } low)
                return low.Number;
        }
        return 0;
    }

    /// <summary>The centre: the first axis goes straight up, and one beside it says how long a unit is.</summary>
    private bool TryRadar(out Vector2 centre) {
        centre = default;
        int axes = 0;
        foreach (SyntaxNode node in _diagram.Children())
            axes += node.Kind == SyntaxKind.RadarAxis ? 1 : 0;
        double low = RadarLow();
        for (int i = 0; i + 1 < _placed.Count && axes > 2; i++) {
            (DiagramElement first, Vector2 min, Vector2 max) = _placed[i];
            (DiagramElement second, Vector2 nextMin, Vector2 nextMax) = _placed[i + 1];
            if (first.Group != second.Group || (i > 0 && _placed[i - 1].Element.Group == first.Group) || first.Values[0].Number <= low || second.Values[0].Number <= low)
                continue;
            double turn = 2 * Math.PI / axes, unit = (((nextMin.X + nextMax.X) / 2) - ((min.X + max.X) / 2)) / (Math.Sin(turn) * (second.Values[0].Number - low));
            centre = new((min.X + max.X) / 2, ((min.Y + max.Y) / 2) + (float)(unit * (first.Values[0].Number - low)));
            return unit > 0;
        }
        return false;
    }

    /// <summary>The side of a tile that another of its group is at: that one moves with its value, the others are held by the group.</summary>
    private string MovingEdge(DiagramElement element, Vector2 min, Vector2 max) {
        bool isRight = false, isBottom = false, isLeft = false, isTop = false;
        for (int i = 0; i < _scene.Parts.Count; i++) {
            if (_scene.Parts[i].SourceSpan is not { Length: > 0 } span || span.Start == element.Span.Start || !_groups.TryGetValue(span.Start, out string? group) || group != element.Group)
                continue;
            (Vector2 otherMin, Vector2 otherMax) = _scene.PartBounds(i);
            bool isLevel = otherMin.Y < max.Y - 1 && otherMax.Y > min.Y + 1, isAbove = otherMin.X < max.X - 1 && otherMax.X > min.X + 1;
            isRight |= isLevel && otherMin.X >= max.X - 1;
            isLeft |= isLevel && otherMax.X <= min.X + 1;
            isBottom |= isAbove && otherMin.Y >= max.Y - 1;
            isTop |= isAbove && otherMax.Y <= min.Y + 1;
        }
        return isRight ? "right" : isBottom ? "bottom" : isLeft ? "left" : isTop ? "top" : "right";
    }

    private static bool IsUnion(DiagramElement element) => element.Kind == "union";

    /// <summary>Values per pixel: the middle one of what the pairs of samples say; 0 without two different ones.</summary>
    private static double Slope(List<Sample> samples, bool isAcross) {
        var slopes = new List<double>();
        for (int i = 1; i < samples.Count && slopes.Count < 200; i++) {
            for (int j = 0; j < i; j++) {
                double way = isAcross ? samples[i].X - samples[j].X : samples[i].Y - samples[j].Y;
                if (Math.Abs(way) > 0.5 && samples[i].Number != samples[j].Number)
                    slopes.Add((samples[i].Number - samples[j].Number) / way);
            }
        }
        slopes.Sort();
        return slopes.Count == 0 ? 0 : slopes[slopes.Count / 2];
    }

    /// <summary>The power of ten a drag goes by: about a pixel, but whole where every value of the drawing is.</summary>
    private double Step(double perPixel) {
        double step = Math.Pow(10, Math.Ceiling(Math.Log10(Math.Abs(perPixel)) - 0.3));
        if (step >= 1)
            return step;
        foreach (DiagramElement element in _elements.Values) {
            foreach (DiagramValue value in element.Values) {
                if (value.Text.Contains('.', StringComparison.Ordinal) || value.Maximum <= 1)
                    return step;
            }
        }
        return 1;
    }

    private static void Line(JsonOutput json, string edge, double step, params ReadOnlySpan<Pull> pulls) {
        Start(json, edge, "line", step);
        End(json, pulls);
    }

    private static void Start(JsonOutput json, string edge, string form, double step) {
        json.StartObject();
        json.Text("edge", edge);
        json.Text("form", form);
        Number(json, "step", step);
    }

    private static void End(JsonOutput json, params ReadOnlySpan<Pull> pulls) {
        json.StartArray("values");
        foreach (Pull pull in pulls) {
            json.StartObject();
            json.Text("name", pull.Name);
            Number(json, "x", pull.X);
            Number(json, "y", pull.Y);
            json.EndObject();
        }
        json.EndArray();
        json.EndObject();
    }

    // As a text: a value per pixel can be a millionth, and JsonOutput has two decimals.
    private static void Number(JsonOutput json, string name, double value) {
        // Most are whole; the shortest digits of a double are looked for at length.
        if (Math.Abs(value) < 1e15 && (long)value is var whole && whole == value && (whole != 0 || !double.IsNegative(value))) {
            Span<char> digits = stackalloc char[20];
            whole.TryFormat(digits, out int written, default, CultureInfo.InvariantCulture);
            json.Text(name, digits[..written]);
        }
        else
            json.Text(name, Text(value));
    }

    private static string Text(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
