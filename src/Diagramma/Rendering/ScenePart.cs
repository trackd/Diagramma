using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Mermaid;

namespace Diagramma.Rendering;

/// <summary>What a <see cref="ScenePart"/> is.</summary>
public enum ScenePartKind : byte {
    /// <summary>A node, state, class, entity, participant, task, card, commit, field or the like.</summary>
    Node,
    /// <summary>What others are in: a subgraph, namespace, section, column, branch or frame.</summary>
    Group,
    /// <summary>A line between two parts: an edge, relation, transition or message.</summary>
    Edge,
    /// <summary>A note.</summary>
    Note,
}

/// <summary>
/// A declarative link retained as written for a host. SVG export checks its URL without changing this value.
/// </summary>
/// <remarks>
/// <see cref="Url"/> comes from the diagram text unchecked and can be <c>javascript:…</c>. A host that puts it in HTML, an OSC 8
/// terminal hyperlink (<see cref="Text.TextStyle.WithHyperlink"/>) or a click handler must take <see cref="TryGetSafeUrl"/>
/// instead, which applies the checks of the SVG export.
/// </remarks>
public sealed record SceneLink {
    internal SceneLink(string url, string? target = null) => (Url, Target) = (url, target);

    /// <summary>The URL as written in the diagram.</summary>
    public string Url { get; }
    /// <summary>The requested window name, or null when omitted.</summary>
    public string? Target { get; }
    /// <summary>The originating interaction statement or link-bearing metadata value's range in the Mermaid source.</summary>
    public SourceSpan? SourceSpan { get; internal init; }

    /// <summary>
    /// The URL as the SVG export writes it, or false when that drops it: Mermaid 13's link checks (core svg/url.ts) allow http,
    /// https, mailto and relative URLs only, after HTML entities, percent escapes and Mermaid's <c>#…;</c> codes are decoded and
    /// controls and invisible characters removed; they refuse <c>//host</c>, <c>\\host</c>, <c>&lt;</c> and <c>&gt;</c>. Unicode format
    /// characters (BiDi overrides and the like) are percent-encoded, which a browser reads as the same URL.
    /// </summary>
    /// <param name="relativeOnly">Allow relative URLs only, as <see cref="Imaging.SvgOptions.RelativeLinksOnly"/> (Mermaid's <c>stricter</c>).</param>
    /// <param name="url">The URL to use, or null.</param>
    public bool TryGetSafeUrl(bool relativeOnly, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? url) {
        url = Imaging.SvgLinks.Check(Url, relativeOnly);
        return url is not null;
    }
}

/// <summary>
/// A link written in a label (Mermaid 13's core/src/text/link-label.ts): <paramref name="Url"/> as the link checks keep it, one of
/// the four link targets, and the title a browser shows over it.
/// </summary>
internal sealed record LabelLink(string Url, string Target, string? Title);

/// <summary>A declarative callback for a host to dispatch. Rendering never invokes it.</summary>
public sealed class SceneCallback {
    internal SceneCallback(string name, string? arguments = null) => (Name, Arguments) = (name, arguments);

    /// <summary>The callback name.</summary>
    public string Name { get; }
    /// <summary>The raw nonempty argument text, or null when omitted or empty.</summary>
    public string? Arguments { get; }
    /// <summary>The originating interaction statement's range in the Mermaid source.</summary>
    public SourceSpan? SourceSpan { get; internal init; }
}

/// <summary>
/// A part's <c>data-ast</c> name: the id's prefix, null for a part without an id, the name as written, what follows it, and up
/// to two numbers with <paramref name="Join"/> between them, below 0 for none.
/// </summary>
internal sealed record AstName(string? Prefix, string Name = "", string Suffix = "", int Number = -1, int Sub = -1, char Join = '.') {
    /// <summary>A <see cref="Number"/> that is the part's place among those named alike.</summary>
    internal const int Counted = -2;

    /// <summary>For one of several marks of one statement, such as the bars of a plot or an assigned call's result: the id of an earlier part.</summary>
    internal static AstName SameAs(int part) => new(null, Number: part);
    /// <summary>For a part Mermaid 13 draws without an id.</summary>
    internal static readonly AstName None = new((string?)null);
}

/// <summary>
/// The <c>data-ast</c> names of the drawing being arranged, which only <see cref="Layout.PixelLayoutOptions.DataAst"/> asks for. What
/// is named keeps a number, in room it had, so that a drawing without them allocates nothing for them; what would make a name
/// first asks whether they are <see cref="On"/>.
/// </summary>
internal sealed class AstNames {
    [ThreadStatic]
    private static AstNames? t_names;

    private readonly List<AstName> _names = [];
    private readonly Dictionary<object, object> _facts = [];

    /// <summary>Whether the drawing being arranged on this thread is to have names.</summary>
    internal static bool On => t_names is not null;

    /// <summary>Starts a drawing, with names or without; returns what <see cref="End"/> goes back to.</summary>
    internal static AstNames? Begin(bool names) {
        AstNames? outer = t_names;
        t_names = names ? new() : null;
        return outer;
    }

    internal static void End(AstNames? outer) => t_names = outer;

    /// <summary>Keeps a name and returns its number, 0 for none.</summary>
    internal static int Keep(AstName? name) {
        if (name is null || t_names is not { } names)
            return 0;
        names._names.Add(name);
        return names._names.Count;
    }

    /// <summary>The name of a number.</summary>
    internal static AstName? Of(int number) => number > 0 && t_names is { } names ? names._names[number - 1] : null;

    /// <summary>Keeps what the name of <paramref name="item"/> needs until its part is made, such as how it is written.</summary>
    internal static void Tell<T>(T item, object fact) where T : notnull {
        if (t_names is { } names)
            names._facts[item] = fact;
    }

    /// <summary>What <see cref="Tell"/> was told of <paramref name="item"/>, or null.</summary>
    internal static object? Told<T>(T item) where T : notnull => t_names?._facts.GetValueOrDefault(item);

    /// <summary>How <paramref name="item"/> is written, where <see cref="Tell"/> was told that.</summary>
    internal static string? Written<T>(T item) where T : notnull => Told(item) as string;

    /// <summary>Counts one more for <paramref name="owner"/>, from 1.</summary>
    internal static int Next(object owner) {
        int count = (Told(owner) as int? ?? 0) + 1;
        Tell(owner, count);
        return count;
    }
}

/// <summary>Something of a diagram that can be pointed at, found by <see cref="PixelScene.HitTest"/>.</summary>
public sealed record ScenePart {
    internal ScenePart(ScenePartKind kind, string id, string text) => (Kind, Id, Text) = (kind, id, text);

    /// <summary>What it is.</summary>
    public ScenePartKind Kind { get; }
    /// <summary>Its id in the source, or empty for one that has none.</summary>
    public string Id { get; }
    /// <summary>What is written on it.</summary>
    public string Text { get; internal init; }
    /// <summary>
    /// The originating syntax node's UTF-16 range in the Mermaid source, or null for generated parts and parts whose
    /// lowering does not yet provide a mapping. The range is relative to the source used to arrange this scene.
    /// </summary>
    public SourceSpan? SourceSpan { get; internal init; }
    /// <summary>An edge's start, a note's subject or a detail field's owning part, as an index of <see cref="PixelScene.Parts"/>; or -1.</summary>
    public int From { get; internal init; } = -1;
    /// <summary>An edge's end, as an index of <see cref="PixelScene.Parts"/>, or -1.</summary>
    public int To { get; internal init; } = -1;
    /// <summary>Whether an edge points from <see cref="From"/> to <see cref="To"/>, rather than only joining them.</summary>
    public bool Directed { get; internal init; }
    /// <summary>The effective link, when the lowering provides one; the host decides how to handle it.</summary>
    public SceneLink? Link { get; internal init; }
    /// <summary>Callback declarations for this visible part, in source order. The host decides whether to dispatch them.</summary>
    public IReadOnlyList<SceneCallback> Callbacks { get; internal init; } = Array.Empty<SceneCallback>();
    /// <summary>The last explicit tooltip, as literal text, or null when none was declared.</summary>
    public string? Tooltip { get; internal init; }
    /// <summary>The tooltip value's range, excluding quotes, in the Mermaid source.</summary>
    public SourceSpan? TooltipSourceSpan { get; internal init; }

    /// <summary>What Mermaid 13's <c>data-ast</c> calls it, where the type's scheme does not say so from the part itself (<see cref="Imaging.SvgAstIds"/>).</summary>
    internal AstName? Ast { get => AstNames.Of(_ast); init => _ast = AstNames.Keep(value); }
    private readonly int _ast;
    /// <summary>Whether an edge's statement names <see cref="To"/> before <see cref="From"/>, as <c>A &lt;|-- B</c> does.</summary>
    internal bool AstReversed { get; init; }

    /// <summary>One line for what is at an edge's end.</summary>
    internal string Name => Text.Length == 0 || (Id.Length > 0 && Text.Contains('\n', StringComparison.Ordinal)) ? Id : Text.ReplaceLineEndings(" ");
}

/// <summary>
/// A place a part is at: the rectangle, the polygon in it, or a line. Those of one part need not touch. A line along a
/// Bézier chain the scene draws keeps that chain, a view of the scene's own points, and gives its points along it when
/// asked (<see cref="CurveLine"/>), so a crowded drawing does not hold every edge twice. A shape's outline is kept as the
/// shape (<see cref="ShapeOutline"/>) until its points are asked for.
/// </summary>
internal readonly record struct SceneArea {
    // The polygon or line as points, or an AreaOutline.
    private readonly object? _points;
    private readonly ReadOnlyMemory<Vector2> _curve;
    private readonly Vector2 _min, _max;

    internal SceneArea(int part, Vector2 min, Vector2 max, Vector2[]? points, bool line) =>
        (Part, _min, _max, _points, Line) = (part, min, max, points, line);

    private SceneArea(int part, Vector2 min, Vector2 max, ReadOnlyMemory<Vector2> curve) =>
        (Part, _min, _max, _curve, Line) = (part, min, max, curve, true);

    /// <summary>The polygon of <paramref name="outline"/>, its points and bounds worked out when first asked for.</summary>
    internal SceneArea(int part, AreaOutline outline) => (Part, _points) = (part, outline);

    /// <summary>A line along the Bézier chain <paramref name="curve"/>, with the corners of the points along it.</summary>
    internal static SceneArea Curve(int part, Vector2 min, Vector2 max, ReadOnlyMemory<Vector2> curve) => new(part, min, max, curve);

    internal int Part { get; }
    internal Vector2 Min => _points is AreaOutline outline ? outline.Min : _min;
    internal Vector2 Max => _points is AreaOutline outline ? outline.Max : _max;
    internal bool Line { get; }

    /// <summary>The polygon or line; for a line along a chain, its points worked out into a new array.</summary>
    internal Vector2[]? Points => _points switch {
        Vector2[] points => points,
        AreaOutline outline => outline.Points,
        _ => _curve.IsEmpty ? null : CurveLine.Points(_curve.Span),
    };

    /// <summary>The chain a line runs along, or empty when <see cref="Points"/> are kept as they are.</summary>
    internal ReadOnlySpan<Vector2> Chain => _curve.Span;

    internal bool Contains(Vector2 point) {
        if (Vector2.Clamp(point, Min, Max) != point)
            return false;
        Vector2[]? points = Points;
        if (points is null)
            return true;
        bool inside = false;
        Vector2 b = points[^1];
        foreach (Vector2 a in points) {
            if (a.Y > point.Y != b.Y > point.Y && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
                inside = !inside;
            b = a;
        }
        return inside;
    }

    /// <summary>The square of the distance from a line, or infinity when it is more than a reach away.</summary>
    internal float Distance(Vector2 point, float reach) {
        float nearest = float.PositiveInfinity;
        if (Vector2.Clamp(point, Min - new Vector2(reach), Max + new Vector2(reach)) != point)
            return nearest;
        if (_points is null) {
            var along = new CurveLine(_curve.Span);
            if (along.MoveNext()) {
                Vector2 a = along.Current;
                while (along.MoveNext()) {
                    nearest = MathF.Min(nearest, Nearest(point, a, along.Current));
                    a = along.Current;
                }
            }
        }
        else {
            Vector2[] points = Points!;
            for (int i = 1; i < points.Length; i++)
                nearest = MathF.Min(nearest, Nearest(point, points[i - 1], points[i]));
        }
        return nearest <= reach * reach ? nearest : float.PositiveInfinity;
    }

    private static float Nearest(Vector2 point, Vector2 a, Vector2 b) {
        Vector2 along = b - a;
        float length = along.LengthSquared(), t = length == 0 ? 0 : Math.Clamp(Vector2.Dot(point - a, along) / length, 0, 1);
        return Vector2.DistanceSquared(point, a + (along * t));
    }
}

/// <summary>
/// The points along a Bézier chain (a start, then three points per piece) that its hit area is: the start, then eight
/// points per curved piece and its end for a straight one.
/// </summary>
internal ref struct CurveLine(ReadOnlySpan<Vector2> curve) {
    private readonly ReadOnlySpan<Vector2> _curve = curve;
    private int _i = -2, _step, _steps;

    internal Vector2 Current { get; private set; }

    internal bool MoveNext() {
        if (_curve.IsEmpty)
            return false;
        if (_i == -2) {
            (_i, Current) = (1, _curve[0]);
            if (_i + 2 < _curve.Length)
                (_step, _steps) = (0, Steps(_curve, _i));
            return true;
        }
        if (_i + 2 >= _curve.Length)
            return false;
        if (_step == _steps) {
            _i += 3;
            if (_i + 2 >= _curve.Length)
                return false;
            (_step, _steps) = (0, Steps(_curve, _i));
        }
        _step++;
        Current = At(_curve, _i, _step, _steps);
        return true;
    }

    /// <summary>How many points <paramref name="curve"/> gives.</summary>
    internal static int Count(ReadOnlySpan<Vector2> curve) {
        int count = 1;
        for (int i = 1; i + 2 < curve.Length; i += 3)
            count += Steps(curve, i);
        return count;
    }

    /// <summary>The points along <paramref name="curve"/>, in a new array.</summary>
    internal static Vector2[] Points(ReadOnlySpan<Vector2> curve) {
        var points = new Vector2[Count(curve)];
        Write(curve, points);
        return points;
    }

    /// <summary>Writes the points along <paramref name="curve"/> to the start of <paramref name="points"/>; returns how many.</summary>
    internal static int Write(ReadOnlySpan<Vector2> curve, Span<Vector2> points) {
        int at = 0;
        var along = new CurveLine(curve);
        while (along.MoveNext())
            points[at++] = along.Current;
        return at;
    }

    private static Vector2 At(ReadOnlySpan<Vector2> curve, int i, int step, int steps) =>
        Between.Cubic(curve[i - 1], curve[i], curve[i + 1], curve[i + 2], step / (float)steps);

    // Straight pieces need no points inside.
    private static int Steps(ReadOnlySpan<Vector2> curve, int i) {
        Vector2 along = curve[i + 2] - curve[i - 1], first = curve[i] - curve[i - 1], second = curve[i + 1] - curve[i - 1];
        return MathF.Abs((along.X * first.Y) - (along.Y * first.X)) + MathF.Abs((along.X * second.Y) - (along.Y * second.X)) < along.Length() * 0.2f ? 1 : 8;
    }
}

internal sealed partial class PixelSceneBuilder {
    private readonly List<ScenePart> _parts = [];
    // The parts of a scene drawn once, until something asks for one: most such drawings have no link or tooltip, and need none.
    private readonly RecordBuffer<PartFacts> _facts = new(once);
    private readonly RecordBuffer<SceneArea> _areas = new(once);
    // Lines along a chain this builder draws: the area's index, and where the chain's points are among this builder's.
    private readonly RecordBuffer<(int Area, int First, int Count)> _curves = new(once);

    private readonly record struct PartFacts(ScenePartKind Kind, bool Directed, int From, int To, string Id, string Text, SourceSpan? SourceSpan);

    internal int PartCount => _parts.Count + _facts.Count;
    internal List<ScenePart> SceneParts {
        get {
            if (_facts.Count > 0) {
                _parts.EnsureCapacity(_facts.Count);
                foreach (ref readonly PartFacts part in _facts)
                    _parts.Add(new(part.Kind, part.Id, part.Text) { From = part.From, To = part.To, Directed = part.Directed, SourceSpan = part.SourceSpan });
                _facts.Release();
            }
            return _parts;
        }
    }
    /// <summary>Whether nothing asked for the parts of a scene drawn once.</summary>
    internal bool Unnamed => _facts.Count > 0;
    internal RecordBuffer<SceneArea> SceneAreas => _areas;
    internal RecordBuffer<(int Area, int First, int Count)> CurveAreas => _curves;
    internal SourceSpan? SourceSpanOf(int part) => _facts.Count > 0 ? _facts[part].SourceSpan : _parts[part].SourceSpan;

    /// <summary>Names a part. Generated dollar-prefixed ids are hidden unless the lowering identifies them as authored.</summary>
    internal int Part(ScenePartKind kind, string id, string text, int from = -1, int to = -1, bool directed = false, SourceSpan? sourceSpan = null, bool authoredId = false,
        AstName? ast = null, bool astReversed = false) {
        if (!authoredId && id.StartsWith('$'))
            id = string.Empty;
        if (once && _parts.Count == 0 && !AstNames.On) {
            _facts.Add(new(kind, directed, from, to, id, text, sourceSpan));
            return _facts.Count - 1;
        }
        List<ScenePart> parts = SceneParts;
        parts.Add(new(kind, id, text) { From = from, To = to, Directed = directed, SourceSpan = sourceSpan, Ast = ast, AstReversed = astReversed });
        return parts.Count - 1;
    }

    internal void Name(int part, AstName ast) => SceneParts[part] = SceneParts[part] with { Ast = ast };

    internal void Interactions(int part, SceneLink? link, IReadOnlyList<SceneCallback> callbacks, string? tooltip, SourceSpan? tooltipSpan) =>
        SceneParts[part] = SceneParts[part] with { Link = link, Callbacks = callbacks, Tooltip = tooltip, TooltipSourceSpan = tooltipSpan };

    // Areas come in drawing order: the last one at a point is the one that is seen there.

    /// <summary>False on a scratch builder whose drawing is only measured: no hit areas are recorded.</summary>
    internal bool RecordsAreas { get; init; } = true;

    /// <summary>Empties the builder, parts and areas too, keeping its storage for the next drawing.</summary>
    internal void Reset() {
        Clear();
        _parts.Clear();
        _facts.Clear();
        _areas.Clear();
        _curves.Clear();
    }

    internal void Area(int part, Vector2 min, Vector2 max) {
        if (RecordsAreas)
            _areas.Add(new(part, min, max, null, false));
    }

    /// <summary>Lets go of the parts and areas of a scene nothing will ask for them.</summary>
    internal void ReleaseParts() {
        _facts.Release();
        _areas.Release();
        _curves.Release();
    }

    /// <summary>Room for <paramref name="additional"/> more parts without growing.</summary>
    internal void ReserveParts(int additional) {
        if (once) {
            _facts.Reserve(additional);
            return;
        }
        int count = checked(_parts.Count + additional);
        if (_parts.Capacity < count)
            _parts.Capacity = count;
    }

    internal void ReserveAreas(int additional) {
        if (_areas.Capacity - _areas.Count < additional)
            _areas.Reserve(additional);
    }

    internal void Area(int part, Vector2[] outline) => AddArea(part, outline, false);

    /// <summary>The polygon of <paramref name="outline"/>, which keeps its points unworked until they are asked for.</summary>
    internal void Area(int part, AreaOutline outline) {
        if (RecordsAreas)
            _areas.Add(new(part, outline));
    }

    internal void Line(int part, params Vector2[] points) => AddArea(part, points, true);

    /// <summary>
    /// A line along a Bézier chain. When the chain is what was just drawn, the area keeps a view of those points rather
    /// than the points along them.
    /// </summary>
    internal void Curve(int part, ReadOnlySpan<Vector2> curve) {
        if (curve.IsEmpty || !RecordsAreas)
            return;
        var along = new CurveLine(curve);
        along.MoveNext();
        Vector2 min = along.Current, max = min;
        do
            (min, max) = (Vector2.Min(min, along.Current), Vector2.Max(max, along.Current));
        while (along.MoveNext());
        if (_commands.Count > 0 && _commands[^1] is { Kind: PixelCommandKind.StrokeBezier } drawn && drawn.Count == curve.Length
            && MemoryMarshal.AsBytes(_points.Span.Slice(drawn.First, drawn.Count)).SequenceEqual(MemoryMarshal.AsBytes(curve))) {
            _curves.Add((_areas.Count, drawn.First, drawn.Count));
            _areas.Add(new(part, min, max, null, true));
            return;
        }
        _areas.Add(new(part, min, max, CurveLine.Points(curve), true));
    }

    /// <summary>Gives the lines along chains their own points, before the points they view are cleared.</summary>
    private void KeepCurves() {
        if (_curves.Count == 0)
            return;
        Span<SceneArea> areas = _areas.Change();
        foreach ((int area, int first, int count) in _curves) {
            SceneArea line = areas[area];
            areas[area] = new(line.Part, line.Min, line.Max, CurveLine.Points(_points.Span.Slice(first, count)), true);
        }
        _curves.Clear();
    }

    private void AddArea(int part, Vector2[] points, bool line) {
        if (points.Length == 0 || !RecordsAreas)
            return;
        Vector2 min = points[0], max = min;
        foreach (Vector2 point in points)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        _areas.Add(new(part, min, max, points, line));
    }

    /// <summary>
    /// Adds the parts of <paramref name="inner"/>, drawn at <paramref name="offset"/>, after those there are; <paramref name="span"/>
    /// takes their source spans to this scene's source.
    /// </summary>
    internal void IncludeParts(PixelSceneBuilder inner, Vector2 offset, Func<SourceSpan, SourceSpan> span) {
        static SceneCallback[] Moved(IReadOnlyList<SceneCallback> callbacks, Func<SourceSpan, SourceSpan> span) {
            var moved = new SceneCallback[callbacks.Count];
            for (int i = 0; i < moved.Length; i++)
                moved[i] = callbacks[i].SourceSpan is { } call ? new(callbacks[i].Name, callbacks[i].Arguments) { SourceSpan = span(call) } : callbacks[i];
            return moved;
        }

        List<ScenePart> parts = SceneParts;
        int first = parts.Count;
        foreach (ScenePart part in inner.SceneParts) {
            parts.Add(part with {
                From = part.From < 0 ? -1 : part.From + first,
                To = part.To < 0 ? -1 : part.To + first,
                SourceSpan = part.SourceSpan is { } at ? span(at) : null,
                TooltipSourceSpan = part.TooltipSourceSpan is { } tip ? span(tip) : null,
                Link = part.Link is { SourceSpan: { } link } ? part.Link with { SourceSpan = span(link) } : part.Link,
                Callbacks = part.Callbacks.Count == 0 ? part.Callbacks : Moved(part.Callbacks, span),
            });
        }
        int curve = 0;
        for (int index = 0; index < inner._areas.Count; index++) {
            SceneArea area = inner._areas[index];
            Vector2[]? points = area.Points;
            if (curve < inner._curves.Count && inner._curves[curve].Area == index) {
                (_, int from, int count) = inner._curves[curve++];
                points = CurveLine.Points(inner._points.Span.Slice(from, count));
            }
            if (points is not null) {
                points = (Vector2[])points.Clone();
                for (int i = 0; i < points.Length; i++)
                    points[i] += offset;
            }
            _areas.Add(new(area.Part + first, area.Min + offset, area.Max + offset, points, area.Line));
        }
    }

    /// <summary>Marks come here: over the geometry so far, and under what follows.</summary>
    internal void MarkHere() => MarksAt = Count;
}

public sealed partial class PixelScene {
    private ScenePart[] _parts = [];
    private SceneArea[] _areas = [];
    private int _areaCount;
    private PixelSceneBuilder? _partMarks;
    // The points along a chain being marked, kept for the next.
    private Vector2[] _markedLine = [];
    internal ReadOnlySpan<SceneArea> PartAreas => _areas.AsSpan(0, _areaCount);

    /// <summary>
    /// Takes the parts and areas of <paramref name="builder"/>, whose drawing this scene has: a line along a chain views
    /// this scene's copy of the chain's points.
    /// </summary>
    internal void SetParts(PixelSceneBuilder builder) {
        if (builder.Unnamed) {
            // Nothing can be asked of a scene drawn once whose parts have no link and no name to write.
            builder.ReleaseParts();
            return;
        }
        (_parts, _areaCount) = ([.. builder.SceneParts], builder.SceneAreas.Count);
        _areas = builder.SceneAreas.LendExact(out _pooledAreas);
        foreach ((int area, int first, int count) in builder.CurveAreas.Settle()) {
            SceneArea line = _areas[area];
            _areas[area] = SceneArea.Curve(line.Part, line.Min, line.Max, new ReadOnlyMemory<Vector2>(_points, first, count));
        }
    }

    /// <summary>Replaces each part with what <paramref name="map"/> makes of it (a security profile's filter).</summary>
    internal void MapParts(Func<ScenePart, ScenePart> map) {
        for (int i = 0; i < _parts.Length; i++)
            _parts[i] = map(_parts[i]);
    }

    /// <summary>Gives each label with a link the one <paramref name="map"/> keeps for it. The array may be another scene's too, so it is copied first, unless the pool lent it to this one.</summary>
    internal void MapLabelLinks<TState>(TState state, Func<PixelScene, TState, GeometryLabel, LabelLink?> map) {
        bool copied = _pooledLabels;
        for (int i = 0; i < _labelCount; i++) {
            if (_labels[i].Link is not { } link || map(this, state, _labels[i]) is var kept && kept == link)
                continue;
            if (!copied) {
                _labels = _labels.AsSpan(0, _labelCount).ToArray();
                copied = true;
            }
            _labels[i] = _labels[i] with { Link = kept };
        }
        if (_labelImages is null || !Array.Exists(_labelImages, static image => image.Link is not null))
            return;
        // An image in a label is asked for as the label that covers it.
        foreach (ref readonly PixelCommand command in _commands.AsSpan(0, _count)) {
            if (command.Kind != PixelCommandKind.LabelImage || _labelImages[command.First] is not { Link: { } link } image)
                continue;
            var label = new GeometryLabel { X = command.A.X, Y = (command.A.Y + command.B.Y) / 2, Width = command.B.X - command.A.X, Value = string.Empty, Link = link };
            if (map(this, state, label) is var kept && kept != link)
                _labelImages[command.First] = image with { Link = kept };
        }
    }

    /// <summary>
    /// Takes out each label link inside a part that is a link itself: anchors do not nest, so Mermaid 13 draws its text plain and warns
    /// (core/src/svg/writer.ts <c>onNestedLink</c>).
    /// </summary>
    internal void FlattenNestedLinks(Mermaid.Syntax.MermaidDocument document) {
        if (!Array.Exists(_parts, static part => part.Link is not null))
            return;
        MapLabelLinks(document, static (scene, document, label) => {
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            if (hit < 0 || scene._parts[hit] is not { Link: { } outer } part || part.Kind == ScenePartKind.Group || !outer.TryGetSafeUrl(relativeOnly: false, out _))
                return label.Link;
            document.WarnOnce(part.SourceSpan ?? default, Mermaid.Syntax.DiagnosticCode.NestedLink);
            return null;
        });
    }

    /// <summary>The <see cref="Layout.PixelLayoutOptions.IdPrefix"/> it was laid out with.</summary>
    internal string? IdPrefix { get; set; }

    /// <summary>The profile this was laid out under; what writes it applies its output limits too.</summary>
    internal SecurityProfile? Security {
        get;
        set {
            field = value;
            if (Cells is { } cells)
                cells.Security = value;
        }
    }

    /// <summary>
    /// What of the diagram can be pointed at. Empty for a cell scene, and for charts, whose points <see cref="Chart"/> finds.
    /// <see cref="DescribeAt"/> and <see cref="MarkAt"/> are for both.
    /// </summary>
    public IReadOnlyList<ScenePart> Parts => _parts;

    /// <summary>The part that is marked, or -1.</summary>
    public int MarkedPart { get; private set; } = -1;

    /// <summary>
    /// The part at a point of the drawing (pixels at scale 1), as an index of <see cref="Parts"/>, or -1. Lines are found
    /// within <paramref name="reach"/> pixels. Allocates nothing.
    /// </summary>
    public int HitTest(Vector2 position, float reach = 6) {
        int line = -1;
        float nearest = float.PositiveInfinity;
        for (int i = _areaCount - 1; i >= 0; i--) {
            ref readonly SceneArea area = ref _areas[i];
            if (area.Line) {
                float distance = area.Distance(position, reach);
                if (distance < nearest)
                    (line, nearest) = (area.Part, distance);
            }
            else if (area.Contains(position)) {
                // A line over it was drawn later.
                return line >= 0 ? line : area.Part;
            }
        }
        return line;
    }

    /// <summary>The part in a terminal cell of the drawing; see <see cref="HitTest"/>.</summary>
    public int HitTestCell(int column, int row, RasterOptions? options = null) {
        RasterSettings cells = options;
        return HitTest(Charts.ChartView.OfCell(column, row, cells), MathF.Max(6, MathF.Max(cells.CellWidth, cells.CellHeight) / 2));
    }

    /// <summary>The corners of all the places a part is at, as for a tooltip beside it or for scrolling it into view.</summary>
    public (Vector2 Min, Vector2 Max) PartBounds(int part) {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)part, (uint)_parts.Length, nameof(part));
        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (ref readonly SceneArea area in PartAreas) {
            if (area.Part == part)
                (min, max) = (Vector2.Min(min, area.Min), Vector2.Max(max, area.Max));
        }
        return min.X <= max.X ? (min, max) : default;
    }

    /// <summary>
    /// Outlines a part, or with -1 none, without arranging anything. Returns false when that is how it was. Must not run while
    /// another thread uses the scene.
    /// </summary>
    public bool MarkPart(int part = -1) {
        if (part < -1 || part >= _parts.Length)
            throw new ArgumentOutOfRangeException(nameof(part));
        if (part == MarkedPart)
            return false;
        MarkedPart = part;
        _partMarks ??= new PixelSceneBuilder();
        _partMarks.Clear();
        if (_changes is not null)
            OutlineChanges(_changes);
        foreach (ref readonly SceneArea area in PartAreas) {
            if (part < 0 || area.Part != part)
                continue;
            if (area.Line)
                // A halo: a wider line alone would look like a thick edge, and hide what it runs over.
                _partMarks.StrokePolyline(area.Chain.IsEmpty ? area.Points : MarkedLine(area.Chain), new RgbaColor(Foreground, 90), 9, false);
            else if (area.Points is null && _parts[part].Kind != ScenePartKind.Edge)
                _partMarks.StrokeRectangle(area.Min, area.Max, 0, Foreground, 2.4f);
            else if (area.Points is not null)
                _partMarks.StrokePolygon(area.Points, new RgbaColor(Foreground), 2.4f);
        }
        SetMarks(_partMarks.Commands, _partMarks.Points, _partMarks.Dashes);
        return true;
    }

    private DiagramChangeKind?[]? _changes;

    /// <summary>Outlines the parts that changed, by the index of each, for as long as the scene is there; <see cref="MarkPart"/> marks over them.</summary>
    internal void MarkChanges(DiagramChangeKind?[] changes) {
        (_changes, MarkedPart) = (changes, -2);
        MarkPart(-1);
    }

    private void OutlineChanges(DiagramChangeKind?[] changes) {
        bool dark = Look is { DarkPage: true };
        var gone = new StrokePattern(7, 4);
        var other = new StrokePattern(2, 3);
        ReadOnlySpan<SceneArea> areas = PartAreas;
        for (int i = 0; i < areas.Length; i++) {
            ref readonly SceneArea area = ref areas[i];
            if ((uint)area.Part >= (uint)changes.Length || changes[area.Part] is not { } kind)
                continue;
            (int rgb, float width, StrokePattern? pattern) = kind switch {
                DiagramChangeKind.Added => (dark ? 0x3fb950 : 0x1a7f37, 3f, default(StrokePattern?)),
                DiagramChangeKind.Removed => (dark ? 0xf85149 : 0xcf222e, 2.4f, gone),
                _ => (dark ? 0xd29922 : 0x9a6700, 2.8f, other),
            };
            // A text cuts its line in two, of which only the last one has the arrowhead.
            bool headed = _parts[area.Part].Directed && (i + 1 == areas.Length || !areas[i + 1].Line || areas[i + 1].Part != area.Part);
            // What is under a broken line would show in its gaps, so the page's colour goes under it.
            Stroke(area, headed, PixelScene.Backdrop, width + 1, null);
            Stroke(area, headed, rgb, width, pattern);
        }

        void Stroke(in SceneArea area, bool headed, int rgb, float width, StrokePattern? pattern) {
            var ink = new RgbaColor(rgb);
            if (area.Line)
                _partMarks!.StrokePolyline(BeforeHead(area.Chain.IsEmpty ? area.Points : MarkedLine(area.Chain), headed), ink, width, pattern is not null, pattern);
            else if (area.Points is { } points)
                _partMarks!.StrokePolygon(points, ink, width, pattern);
            else if (_parts[area.Part].Kind != ScenePartKind.Edge)
                _partMarks!.StrokeRectangle(area.Min, area.Max, 0, ink, width, pattern);
        }
    }

    /// <summary>The line up to its arrowhead, which a thicker line would hide.</summary>
    private ReadOnlySpan<Vector2> BeforeHead(ReadOnlySpan<Vector2> line, bool headed) {
        float left = 9;
        if (!headed)
            return line;
        for (int last = line.Length - 1; last > 0; last--) {
            float length = Vector2.Distance(line[last - 1], line[last]);
            if (length > left) {
                Vector2 end = Vector2.Lerp(line[last], line[last - 1], left / length);
                if (_markedLine.Length <= last)
                    _markedLine = new Vector2[last + 1];
                line[..last].CopyTo(_markedLine);
                _markedLine[last] = end;
                return _markedLine.AsSpan(0, last + 1);
            }
            left -= length;
        }
        return line;
    }

    private ReadOnlySpan<Vector2> MarkedLine(ReadOnlySpan<Vector2> chain) {
        int count = CurveLine.Count(chain);
        if (_markedLine.Length < count)
            _markedLine = new Vector2[count];
        return _markedLine.AsSpan(0, CurveLine.Write(chain, _markedLine));
    }

    /// <summary>
    /// Marks what is at a point, be it a part of a diagram or a point of a chart, or nothing. Returns false when nothing
    /// changed, so a host can skip drawing. Must not run while another thread uses the scene.
    /// </summary>
    public bool MarkAt(Vector2? position) => Chart is { } chart
        ? chart.Mark(position is { } at ? chart.HitTest(at) : null)
        : MarkPart(position is { } point ? HitTest(point) : -1);

    /// <summary>What a tooltip would say about a point, be it of a diagram or a chart; null when nothing is there.</summary>
    public string? DescribeAt(Vector2 position) {
        if (Chart is { } chart)
            return chart.HitTest(position) is { } hit ? chart.Describe(hit) : null;
        int part = HitTest(position);
        return part < 0 ? null : _parts[part].Tooltip ?? Describe(part);
    }

    /// <summary>A part in words: its text, and for an edge what it joins.</summary>
    public string Describe(int part) {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)part, (uint)_parts.Length, nameof(part));
        ScenePart it = _parts[part];
        if (it.Kind != ScenePartKind.Edge || it.From < 0 || it.To < 0)
            return it.Text.Length > 0 ? it.Text : it.Id;
        string ends = _parts[it.From].Name + (it.Directed ? " → " : " – ") + _parts[it.To].Name;
        return it.Text.Length == 0 ? ends : ends + ": " + it.Text.ReplaceLineEndings(" ");
    }
}
