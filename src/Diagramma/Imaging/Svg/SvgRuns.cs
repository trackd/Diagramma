using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Imaging.Svg;

/// <summary>What an element is painted with, as far as SVG inherits it: the attributes a <c>&lt;g&gt;</c> can say once for a run of elements.</summary>
internal interface ISvgPaint<T> where T : struct {
    /// <summary>What an element outside every group inherits; what must always be said has a value no element asks for.</summary>
    static abstract T Root { get; }
    /// <summary>About how many characters say <paramref name="need"/> where <paramref name="has"/> is inherited, without what an element always says itself.</summary>
    static abstract int Cost(in T need, in T has);
    /// <summary>What a group says for <paramref name="need"/>: what the element does not care about, or says itself, stays as <paramref name="has"/> has it.</summary>
    static abstract T Settle(in T need, in T has);
}

/// <summary>What the writer does before the next element.</summary>
internal enum SvgRunStep : byte { Stay, Close, Open, CloseAndOpen }

/// <summary>
/// Which attributes a drawing's groups say, decided as the elements come, with no look ahead and no copy. The part's own group
/// says the plain part of what its first element is painted with. Inside it one more group can be open. An element whose paint differs says
/// the difference itself; it is also remembered, and once the elements since then would have been shorter by more than a group
/// costs, had they inherited its paint, a group with that paint opens. So a drawing is never much longer than without groups.
/// </summary>
internal struct SvgRuns<T> where T : struct, ISvgPaint<T> {
    /// <summary>The characters of <c>&lt;g&gt;</c> and <c>&lt;/g&gt;</c> and their line breaks.</summary>
    private const int GroupCost = 9;
    /// <summary>What the open inner group must have cost more than none before it is closed for nothing else.</summary>
    private const int CloseCost = 20;
    private T _outer, _current, _candidate;
    private int _regret, _closeRegret;
    private bool _nested, _hasCandidate;

    /// <summary>What the next element inherits.</summary>
    [UnscopedRef]
    internal readonly ref readonly T Current => ref _current;
    /// <summary>What the inner group inherits.</summary>
    [UnscopedRef]
    internal readonly ref readonly T Outer => ref _outer;

    /// <summary>A part's group opens and says <paramref name="outer"/>.</summary>
    internal void Start(in T outer) {
        _outer = outer;
        Return();
    }

    private void Return() {
        _current = _outer;
        _nested = _hasCandidate = false;
        _regret = _closeRegret = 0;
    }

    /// <summary>Leaves the inner group; whether one was open, whose end the writer then writes.</summary>
    internal bool Leave() {
        bool open = _nested;
        Return();
        return open;
    }

    /// <summary>What to do before an element painted with <paramref name="need"/>; <see cref="Current"/> is then what it inherits.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SvgRunStep Next(in T need) {
        int cost = T.Cost(need, _current);
        return cost == 0 && !_nested && !_hasCandidate ? SvgRunStep.Stay : Decide(need, cost);
    }

    private SvgRunStep Decide(in T need, int cost) {
        int outerCost = 0;
        if (_nested) {
            outerCost = T.Cost(need, _outer);
            _closeRegret = Math.Max(0, _closeRegret + cost - outerCost);
        }
        int candidateCost = 0;
        if (_hasCandidate) {
            candidateCost = T.Cost(need, _candidate);
            _regret += cost - candidateCost;
            if (_regret <= 0)
                _hasCandidate = false;
        }
        if (cost == 0)
            return SvgRunStep.Stay;
        if (!_hasCandidate) {
            _candidate = T.Settle(need, _outer);
            _hasCandidate = true;
            _regret = candidateCost = 0;
        }
        if (_nested && _closeRegret >= CloseCost && outerCost <= candidateCost) {
            Return();
            return SvgRunStep.Close;
        }
        if (candidateCost >= cost || _regret < GroupCost + T.Cost(_candidate, _outer))
            return SvgRunStep.Stay;
        SvgRunStep step = _nested ? SvgRunStep.CloseAndOpen : SvgRunStep.Open;
        _current = _candidate;
        _nested = true;
        _hasCandidate = false;
        _regret = _closeRegret = 0;
        return step;
    }
}

/// <summary>The fill and stroke of a shape.</summary>
internal struct SvgShapePaint : ISvgPaint<SvgShapePaint> {
    /// <summary>Colors that are none: <c>none</c>, the drawing's outline gradient, one the element says itself, one it does not show, and one no element asks for.</summary>
    internal const int None = -1, Outline = -2, Own = -3, Any = -4, Unsaid = -5;
    /// <summary>A <see cref="DashOn"/> for a solid line, and for dashes the element says itself.</summary>
    internal const float Solid = -1, OwnDashes = -2;

    internal int Fill, Stroke;
    internal float Width, DashOn, DashOff, DashOffset;
    internal byte FillAlpha, StrokeAlpha;
    internal StrokeJoin Join;
    internal StrokeCap Cap;

    public static SvgShapePaint Root => new() {
        Fill = Unsaid,
        FillAlpha = 255,
        Stroke = None,
        StrokeAlpha = 255,
        Width = -1,
        Join = StrokeJoin.Miter,
        Cap = StrokeCap.Round,
        DashOn = Solid,
    };

    public static int Cost(in SvgShapePaint need, in SvgShapePaint has) {
        int cost = 0;
        if (need.Fill != has.Fill && need.Fill is not (Own or Any))
            cost = 15;
        if (need.FillAlpha != has.FillAlpha && need.Fill is not (None or Any))
            cost += 20;
        if (need.Stroke != has.Stroke)
            cost += 17;
        if (need.Stroke == None)
            return cost;
        if (need.Width != has.Width)
            cost += 17;
        if (need.StrokeAlpha != has.StrokeAlpha)
            cost += 22;
        if (need.Join != has.Join)
            cost += 24;
        if (need.DashOn == OwnDashes)
            return cost;
        if (need.Cap != has.Cap)
            cost += 22;
        if (need.DashOn != has.DashOn || need.DashOff != has.DashOff)
            cost += 23;
        if (need.DashOffset != has.DashOffset && need.DashOn != Solid)
            cost += 22;
        return cost;
    }

    public static SvgShapePaint Settle(in SvgShapePaint need, in SvgShapePaint has) {
        SvgShapePaint said = need;
        if (need.Fill is None or Any)
            said.FillAlpha = has.FillAlpha;
        if (need.Fill is Own or Any)
            said.Fill = has.Fill;
        if (need.Stroke == None) {
            (said.Width, said.StrokeAlpha, said.Join) = (has.Width, has.StrokeAlpha, has.Join);
            (said.Cap, said.DashOn, said.DashOff, said.DashOffset) = (has.Cap, has.DashOn, has.DashOff, has.DashOffset);
        }
        else if (need.DashOn == OwnDashes) {
            (said.Cap, said.DashOn, said.DashOff, said.DashOffset) = (has.Cap, has.DashOn, has.DashOff, has.DashOffset);
        }
        else if (need.DashOn == Solid) {
            said.DashOffset = has.DashOffset;
        }

        return said;
    }

    /// <summary>What a part's group says for its first element: its colors and width. Dashes, joins and opacity are seldom the next ones' too, and would have to be taken back.</summary>
    internal static SvgShapePaint First(in SvgShapePaint need, SvgShapePaint around) {
        SvgShapePaint said = Settle(need, around);
        // A see-through color stays with its opacity, and a width with its color.
        if (said.FillAlpha == around.FillAlpha)
            around.Fill = said.Fill;
        if (said.StrokeAlpha == around.StrokeAlpha)
            (around.Stroke, around.Width) = (said.Stroke, said.Width);
        return around;
    }
}

/// <summary>The font, anchor and color of a label.</summary>
internal struct SvgTextPaint : ISvgPaint<SvgTextPaint> {
    /// <summary>A <see cref="Weight"/> for <c>bold</c>; 0 is regular and any other the author's number.</summary>
    internal const ushort Bold = 1;

    internal string? Family;
    internal float Size, Spacing;
    internal int Fill;
    internal ushort Weight;
    internal byte Alpha;
    internal GeometryAnchor Anchor;
    internal bool Italic;

    public static SvgTextPaint Root => new() { Size = -1, Fill = SvgShapePaint.Unsaid, Alpha = 255, Anchor = GeometryAnchor.Start };

    public static int Cost(in SvgTextPaint need, in SvgTextPaint has) {
        int cost = 0;
        if ((object?)need.Family != has.Family && need.Family != has.Family)
            cost = 16 + need.Family!.Length;
        if (need.Size != has.Size)
            cost += 15;
        if (need.Fill != has.Fill)
            cost += 15;
        if (need.Alpha != has.Alpha)
            cost += 20;
        if (need.Anchor != has.Anchor)
            cost += 21;
        if (need.Weight != has.Weight)
            cost += 19;
        if (need.Spacing != has.Spacing)
            cost += 20;
        if (need.Italic != has.Italic)
            cost += 20;
        return cost;
    }

    /// <summary>What to write <paramref name="need"/> against for it to be said whole: also what <paramref name="has"/> says already, except what is SVG's own.</summary>
    internal static SvgTextPaint Whole(in SvgTextPaint need, in SvgTextPaint has) {
        SvgTextPaint root = Root;
        if (need.Alpha != has.Alpha)
            root.Alpha = has.Alpha;
        if (need.Anchor != has.Anchor)
            root.Anchor = has.Anchor;
        if (need.Weight != has.Weight)
            root.Weight = has.Weight;
        if (need.Spacing != has.Spacing)
            root.Spacing = has.Spacing;
        if (need.Italic != has.Italic)
            root.Italic = has.Italic;
        return root;
    }

    public static SvgTextPaint Settle(in SvgTextPaint need, in SvgTextPaint has) => need;

    /// <summary>What the label group says for its first label: its font, size, color and anchor, not that it is a bold title.</summary>
    internal static SvgTextPaint First(in SvgTextPaint need) => Root with { Family = need.Family, Size = need.Size, Fill = need.Fill, Anchor = need.Anchor };
}
