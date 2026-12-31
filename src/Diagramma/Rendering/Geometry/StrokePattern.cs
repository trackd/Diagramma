namespace Diagramma.Rendering;

/// <summary>
/// A stroke's dash pattern, as CSS <c>stroke-dasharray</c> and <c>stroke-dashoffset</c> give it: lengths in pixels along
/// the stroke, a dash first and then a gap, alternately, repeated for the whole stroke. An odd number of lengths is
/// repeated once to make an even one (<c>5 3 2</c> is <c>5 3 2 5 3 2</c>), and lengths that add up to nothing are a solid
/// line (<see cref="IsSolid"/>). <see cref="Offset"/> is how far into the pattern the stroke starts.
/// </summary>
/// <remarks>
/// A pattern of one dash and one gap holds no array; a longer one holds its lengths in one. A pattern read from a
/// <see cref="PixelScene"/> while it draws shares the scene's lengths, and is valid only during that call.
/// </remarks>
public readonly struct StrokePattern : IEquatable<StrokePattern> {
    // A pair is _first and _second. A list is _count lengths of _lengths from _start, each times _first.
    private readonly float[]? _lengths;
    private readonly int _start, _count;
    private readonly float _first, _second;

    /// <summary>A dash of <paramref name="dash"/> pixels, then a gap of <paramref name="gap"/> pixels.</summary>
    public StrokePattern(float dash, float gap, float offset = 0) {
        (_first, _second, Offset) = (dash, gap, offset);
    }

    /// <summary>
    /// The pattern of these lengths, dash first, alternately; an odd number of lengths is repeated once. They are copied.
    /// No lengths is a solid line.
    /// </summary>
    public StrokePattern(ReadOnlySpan<float> lengths, float offset = 0) {
        Offset = offset;
        if (lengths.IsEmpty)
            return;
        if (lengths.Length <= 2) {
            (_first, _second) = (lengths[0], lengths[^1]);
            return;
        }
        int count = lengths.Length % 2 == 0 ? lengths.Length : lengths.Length * 2;
        _lengths = new float[count];
        lengths.CopyTo(_lengths);
        if (count > lengths.Length)
            lengths.CopyTo(_lengths.AsSpan(lengths.Length));
        (_count, _first) = (count, 1);
    }

    /// <summary>A view of <paramref name="count"/> lengths a scene holds, times <paramref name="scale"/>; not copied.</summary>
    internal StrokePattern(float[] lengths, int start, int count, float scale, float offset) {
        (_lengths, _start, _count, _first, Offset) = (lengths, start, count, scale, offset);
    }

    /// <summary>How many lengths there are: always even, two at least.</summary>
    public int Count => _lengths is null ? 2 : _count;

    /// <summary>The length at <paramref name="index"/> in pixels: a dash at an even index, a gap at an odd one.</summary>
    public float this[int index] {
        get {
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _lengths is null ? index == 0 ? _first : _second : _lengths[_start + index] * _first;
        }
    }

    /// <summary>How far into the pattern the stroke starts, in pixels (<c>stroke-dashoffset</c>); negative is before it.</summary>
    public float Offset { get; }

    /// <summary>How each dash ends (<c>stroke-linecap</c>): cut square where nothing says otherwise.</summary>
    internal StrokeCap Cap { get; init; }

    /// <summary>
    /// Seconds an SVG takes to run the dashes from offset 900 to 0, forever (Mermaid 13's animated edge, shared/src/svg/document.ts
    /// animateEdge: 20 fast, 50 slow); 0 for a still pattern. Every other output draws the pattern still.
    /// </summary>
    internal byte AnimationSeconds { get; init; }

    /// <summary>
    /// Mermaid 13's moving dashes (shared/src/svg/document.ts ANIMATED_DASH '9,5'), <paramref name="seconds"/> a run: they replace a
    /// line's own pattern and an author's, its offset dropped, with round caps unless the author set one.
    /// </summary>
    internal static StrokePattern Animated(byte seconds, StrokeCap? cap) => new(9, 5) { Cap = cap ?? StrokeCap.Round, AnimationSeconds = seconds };

    /// <summary>Seconds a run of Mermaid 13's animated line takes: <c>fast</c>, and a bare <c>animate</c>, or <c>slow</c>.</summary>
    internal const byte FastSeconds = 20, SlowSeconds = 50;

    /// <summary>The lengths added up: from the start of the pattern to its next start.</summary>
    public float Period {
        get {
            if (_lengths is null)
                return _first + _second;
            float sum = 0;
            foreach (float length in _lengths.AsSpan(_start, _count))
                sum += length;
            return sum * _first;
        }
    }

    /// <summary>Whether the lengths add up to nothing, which draws a solid line.</summary>
    public bool IsSolid => Period == 0;

    /// <summary>Whether a pair holds no array.</summary>
    internal bool IsPair => _lengths is null;

    /// <summary>Whether a browser draws it: every length and the offset finite, no length negative.</summary>
    internal bool IsValid {
        get {
            if (!float.IsFinite(Offset))
                return false;
            for (int i = 0; i < Count; i++) {
                float length = this[i];
                if (!float.IsFinite(length) || length < 0)
                    return false;
            }
            return true;
        }
    }

    // A length relative to the drawing, written as a negative number no pixel length takes until the scene has its size:
    // the unit times 2^20 plus the number in 1/256, so it is exact in a float.
    private const int RelativeUnit = 1 << 20, RelativeMiddle = 1 << 19, RelativeSteps = 256;

    /// <summary>The lowest offset in pixels that is not read as a relative length; a pattern repeats long before it.</summary>
    internal const float MinOffset = -RelativeMiddle;

    /// <summary><paramref name="number"/> hundredths of the drawing's size in <paramref name="unit"/>, until <see cref="Resolve"/> knows it.</summary>
    internal static float Relative(DashUnit unit, float number) =>
        -(((int)unit * RelativeUnit) + RelativeMiddle + MathF.Round(Math.Clamp(number, -2047, 2047) * RelativeSteps));

    /// <summary>Whether <paramref name="length"/> is one <see cref="Relative"/> made, and its number.</summary>
    internal static bool IsRelative(float length, out DashUnit unit, out float number) {
        (unit, number) = (default, 0);
        if (length is > (-RelativeUnit) or < (-((int)DashUnit.Height + 1) * RelativeUnit))
            return false;
        int code = (int)-length;
        unit = (DashUnit)(code / RelativeUnit);
        number = (float)((code % RelativeUnit) - RelativeMiddle) / RelativeSteps;
        return true;
    }

    /// <summary>
    /// <paramref name="length"/> in pixels in a drawing of this size: a percentage is of the diagonal over √2 (SVG 2, 8.9),
    /// and the viewport's units take the drawing as the viewport, as in a page that shows it with <c>&lt;img&gt;</c>.
    /// </summary>
    internal static float Resolve(float length, float width, float height) => !IsRelative(length, out DashUnit unit, out float number) ? length
        : number / 100 * unit switch {
            DashUnit.Width => width,
            DashUnit.Height => height,
            _ => MathF.Sqrt(((width * width) + (height * height)) / 2),
        };

    /// <summary>This pattern, its lengths and offset times <paramref name="scale"/>.</summary>
    internal StrokePattern Scaled(float scale) => _lengths is null
        ? new(_first * scale, _second * scale, Offset * scale) { Cap = Cap, AnimationSeconds = AnimationSeconds }
        : new(_lengths, _start, _count, _first * scale, Offset * scale) { Cap = Cap, AnimationSeconds = AnimationSeconds };

    /// <summary>This pattern from <paramref name="offset"/> on.</summary>
    internal StrokePattern WithOffset(float offset) => _lengths is null
        ? new(_first, _second, offset) { Cap = Cap, AnimationSeconds = AnimationSeconds }
        : new(_lengths, _start, _count, _first, offset) { Cap = Cap, AnimationSeconds = AnimationSeconds };

    /// <summary>This pattern with its dashes ending in <paramref name="cap"/>.</summary>
    internal StrokePattern WithCap(StrokeCap cap) => this with { Cap = cap };

    /// <summary>Writes the lengths to <paramref name="to"/>, which holds <see cref="Count"/> of them.</summary>
    internal void CopyTo(Span<float> to) {
        for (int i = 0; i < Count; i++)
            to[i] = this[i];
    }

    /// <summary>A dash and a gap.</summary>
    public static implicit operator StrokePattern((float Dash, float Gap) pair) {
        return new(pair.Dash, pair.Gap);
    }

    /// <inheritdoc/>
    public bool Equals(StrokePattern other) {
        if (Count != other.Count || Offset != other.Offset || Cap != other.Cap || AnimationSeconds != other.AnimationSeconds)
            return false;
        for (int i = 0; i < Count; i++) {
            if (this[i] != other[i])
                return false;
        }
        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is StrokePattern other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() {
        var hash = new HashCode();
        hash.Add(Offset);
        hash.Add(Cap);
        hash.Add(AnimationSeconds);
        for (int i = 0; i < Count; i++)
            hash.Add(this[i]);
        return hash.ToHashCode();
    }

    /// <summary>Whether the two have the same lengths and offset.</summary>
    public static bool operator ==(StrokePattern left, StrokePattern right) {
        return left.Equals(right);
    }

    /// <summary>Whether the two differ in a length or the offset.</summary>
    public static bool operator !=(StrokePattern left, StrokePattern right) {
        return !left.Equals(right);
    }

    /// <summary>The lengths with blanks between them, and the offset after an <c>@</c> when it is not 0.</summary>
    public override string ToString() {
        var text = new StringBuilder();
        for (int i = 0; i < Count; i++)
            text.Append(i == 0 ? "" : " ").Append(this[i].ToString(CultureInfo.InvariantCulture));
        if (Offset != 0)
            text.Append(" @").Append(Offset.ToString(CultureInfo.InvariantCulture));
        return text.ToString();
    }
}

/// <summary>How a dash of a <see cref="StrokePattern"/> ends, as CSS <c>stroke-linecap</c> gives it.</summary>
internal enum DashUnit : byte {
    /// <summary><c>%</c>.</summary>
    Percent = 1,
    /// <summary><c>vw</c>.</summary>
    Width,
    /// <summary><c>vh</c>.</summary>
    Height,
}

/// <summary>How two runs of a stroke meet, as CSS <c>stroke-linejoin</c> gives it.</summary>
internal enum StrokeJoin : byte {
    /// <summary>
    /// The outer sides drawn on until they meet, or <see cref="Bevel"/> where that is over four half widths out: SVG's own
    /// join, which every stroke of Mermaid 13 has unless its author or its diagram type says otherwise.
    /// </summary>
    Miter,
    /// <summary>An arc around the corner.</summary>
    Round,
    /// <summary>Cut straight across.</summary>
    Bevel,
}

internal enum StrokeCap : byte {
    /// <summary>Cut square at the dash's length.</summary>
    Butt,
    /// <summary>A half circle of the stroke's width past each end.</summary>
    Round,
    /// <summary>Half the stroke's width more, cut square, past each end.</summary>
    Square,
}
