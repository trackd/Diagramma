using System.Numerics;

namespace Diagramma.Rendering;

/// <summary>
/// Receives the drawing commands of <see cref="TextScene.Draw{TSink}(in RasterSettings, ref TSink)"/>: the one geometry walk
/// every backend shares (the anti-aliased rasterizer and SVG). Coordinates are pixels with y down,
/// already scaled; a point on a pixel center is <c>n + 0.5</c>. Commands arrive in paint order, so later ones cover
/// earlier ones. Point spans are only valid during the call. Implement it on a struct (or ref struct) and pass it by
/// reference to avoid interface dispatch.
/// </summary>
internal interface IGeometrySink {
    /// <summary>
    /// Whether this sink renders linear gradients natively. When false, the default
    /// <see cref="FillGradientPolygon"/> implementation uses one solid midpoint color instead. A generic constrained
    /// query avoids an explicit interface cast; the default getter may box a legacy struct sink.
    /// </summary>
    bool SupportsGradientFills => false;

    /// <summary>
    /// Whether this sink implements multiply compositing for polygon fills. If false, <see cref="PixelScene.Draw{TSink}(in RasterSettings, ref TSink)"/>
    /// falls back to ordinary source-over painting. Implement both multiply methods when returning true.
    /// </summary>
    bool SupportsMultiplyBlend => false;

    /// <summary>Whether this sink draws RGBA images natively. Other sinks receive source-pixel rectangle runs.</summary>
    bool SupportsImages => false;

    /// <summary>Draws borrowed RGBA pixels inside the supplied bounds.</summary>
    /// <remarks>
    /// Override this and return true from <see cref="SupportsImages"/> for native resampling or embedding.
    /// <see cref="PixelScene.Draw{TSink}(in RasterSettings, ref TSink)"/> applies the portable fallback directly,
    /// preserving mutable struct state. Calling this default implementation directly may box a struct sink.
    /// </remarks>
    void DrawImage(in GeometryImage image, Vector2 min, Vector2 max) {
        IGeometrySink sink = this;
        GeometryImages.Draw(image, min, max, ref sink);
    }

    /// <summary>Starts a drawing. Comes first, once.</summary>
    void BeginFrame(in GeometryFrame frame);

    /// <summary>Fills an axis-aligned rectangle, with exact coverage at fractional edges.</summary>
    void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink);

    /// <summary>Fills a closed polygon with the even-odd rule.</summary>
    void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink);

    /// <summary>Fills a polygon with a linear gradient in frame coordinates.</summary>
    /// <remarks>
    /// The default implementation preserves compatibility with older sinks by filling the polygon once with the
    /// component-wise midpoint color (including opacity). This is a deliberate quality fallback, not a gradient;
    /// check <see cref="SupportsGradientFills"/> when native gradient fidelity matters. Implementations should
    /// override this method and return true from <see cref="SupportsGradientFills"/> to render the gradient accurately
    /// through <see cref="PixelScene.Draw{TSink}(in RasterSettings, ref TSink)"/>. For mutable struct sinks, use
    /// <see cref="PixelScene.Draw{TSink}(in RasterSettings, ref TSink)"/> for the fallback path: a direct constrained
    /// call to a default interface implementation may run on a boxed copy.
    /// </remarks>
    void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) =>
        FillPolygon(points, gradient.MidpointInk);

    /// <summary>Fills a polygon using multiply compositing. The default uses ordinary source-over painting.</summary>
    void FillMultiplyPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => FillPolygon(points, ink);

    /// <summary>Fills a gradient polygon using multiply compositing. The default uses the ordinary gradient fallback.</summary>
    void FillMultiplyGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) =>
        FillGradientPolygon(points, gradient);

    /// <summary>Fills an axis-aligned ellipse.</summary>
    void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink);

    /// <summary>Fills a rectangle whose corners are quarter circles of <paramref name="radius"/> (0 for square corners).</summary>
    void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink);

    /// <summary>
    /// Fills an elliptical sector: the center and the arc from <paramref name="start"/> through <paramref name="sweep"/>
    /// radians (clockwise on screen, 0 pointing right). A sweep of τ or more is the whole ellipse.
    /// </summary>
    void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink);

    /// <summary>Strokes a straight segment with round caps; a dash pattern starts at <paramref name="start"/>.</summary>
    void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke);

    /// <summary>Strokes connected segments, closing back to the first point when <paramref name="closed"/>. A dash pattern continues across vertices.</summary>
    void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke);

    /// <summary>
    /// Strokes a chain of cubic Bézier segments: <paramref name="points"/> is the start point followed by one
    /// (control, control, end) triple per segment, so its length is 1 + 3n. A dash pattern continues across segments.
    /// </summary>
    void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke);

    /// <summary>Strokes an axis-aligned ellipse.</summary>
    void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke);

    /// <summary>Strokes a rectangle whose corners are quarter circles of <paramref name="radius"/> (0 for square corners).</summary>
    void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke);

    /// <summary>Strokes an open elliptical arc from <paramref name="start"/> through <paramref name="sweep"/> radians, as in <see cref="FillSector"/>.</summary>
    void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke);

    /// <summary>
    /// Erases a rectangle of whole pixels to <paramref name="background"/> (RGB, or -1 for transparent) without blending:
    /// <see cref="RasterLabels.Reserve"/> keeps label cells free for the host's text. Transparent erases only follow a
    /// frame with <see cref="GeometryFrame.ClearsToTransparent"/>.
    /// </summary>
    void ClearRectangle(float left, float top, float right, float bottom, int background);

    /// <summary>Draws a label. A backend without text (the rasterizer outside <see cref="RasterLabels.Bake"/>) ignores it.</summary>
    void DrawText(in GeometryText text);

    /// <summary>
    /// Draws one line of proportional text placed in pixels (pixel layout), as opposed to <see cref="DrawText"/>'s
    /// terminal cells. Every backend draws it: the rasterizer bakes it with the embedded font, filling the measured width.
    /// Sinks should honor <see cref="GeometryLabel.Rotation"/>; older sinks that ignore it draw the label unrotated.
    /// </summary>
    void DrawLabel(in GeometryLabel label);

    /// <summary>Ends the drawing. Comes last, once.</summary>
    void EndFrame();
}

/// <summary>The drawing's size and background, passed to <see cref="IGeometrySink.BeginFrame"/>.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Background">Opaque RGB background, or -1 for a transparent one. The rasterizer has filled it before <c>BeginFrame</c>.</param>
/// <param name="ClearsToTransparent">True when transparent <see cref="IGeometrySink.ClearRectangle"/> calls follow the geometry, so a backend that cannot erase pixels (SVG) masks it instead.</param>
/// <param name="ClearedKey">A hash of what is cleared, the same in every run: two frames with one key clear the same places. 0 when nothing is.</param>
internal readonly record struct GeometryFrame(int Width, int Height, int Background, bool ClearsToTransparent, uint ClearedKey = 0);

/// <summary>A linear gradient, clamped outside its endpoints and interpolated in sRGB.</summary>
/// <param name="Start">Start point in frame coordinates.</param>
/// <param name="End">End point in frame coordinates.</param>
/// <param name="From">Start color.</param>
/// <param name="To">End color.</param>
internal readonly record struct GeometryGradient(Vector2 Start, Vector2 End, RgbaColor From, RgbaColor To) {
    internal RgbaColor MidpointInk {
        get {
            int from = From.Rgb, to = To.Rgb;
            int red = (int)MathF.Round((((from >> 16) & 255) + ((to >> 16) & 255)) * 0.5f);
            int green = (int)MathF.Round((((from >> 8) & 255) + ((to >> 8) & 255)) * 0.5f);
            int blue = (int)MathF.Round(((from & 255) + (to & 255)) * 0.5f);
            byte alpha = (byte)MathF.Round((From.Alpha + To.Alpha) * 0.5f);
            return new RgbaColor((red << 16) | (green << 8) | blue, alpha);
        }
    }
}

/// <summary>How a line is stroked.</summary>
/// <param name="Ink">The color.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Dotted">Dashed, by <see cref="Pattern"/>.</param>
internal readonly record struct GeometryStroke(RgbaColor Ink, float Width, bool Dotted) {
    /// <summary>
    /// The dashes when <see cref="Dotted"/> is true: an authored pattern, drawn as written and cut square; or null for the
    /// default of a stroke this wide, dashes of three widths (two pixels at least) and gaps of two and a half widths (two
    /// at least), each dash with round ends inside those lengths.
    /// </summary>
    public StrokePattern? Pattern { get; init; }

    /// <summary>How the stroke turns a corner. Internal: only Diagramma's own SVG writer and rasterizer draw it.</summary>
    internal StrokeJoin Join { get; init; }
    /// <summary>How an open line without dashes ends, or null for the drawing's own round ends; dashes have their <see cref="StrokePattern.Cap"/>.</summary>
    internal StrokeCap? Ends { get; init; }
    /// <summary>
    /// A solid line whose corners or ends <see cref="PixelPainter.StrokeJoined"/> draws. The corner a miter adds to a round join
    /// is a fifth of a pixel in a line two pixels wide, so a thinner one is drawn the quick way.
    /// </summary>
    internal bool IsCut => !Dotted && (Join == StrokeJoin.Bevel || Ends is not null || (Join == StrokeJoin.Miter && Width > 2));
    /// <summary>The default dash for a stroke this wide: three widths, two pixels at least.</summary>
    internal static float DefaultDash(float width) => MathF.Max(2, width * 3);
    /// <summary>The default gap for a stroke this wide: two and a half widths, two pixels at least.</summary>
    internal static float DefaultGap(float width) => MathF.Max(2, width * 2.5f);
    /// <summary>The dashes of this stroke when <see cref="Dotted"/>: what the SVG writer writes and what the painter draws.</summary>
    internal StrokeDashes Dashes => StrokeDashes.Of(Pattern, Width);
    /// <summary>A dotted line on the cell raster, which has no widths: this many pixels on, then as many off.</summary>
    internal const int CellDash = 3;
}

/// <summary>
/// The one rule of a dashed stroke: how long its dashes and gaps are, what cap a dash gets and where the pattern starts.
/// The SVG writer writes <see cref="On"/> and <see cref="Off"/> (or <see cref="List"/>'s lengths) as
/// <c>stroke-dasharray</c>, <see cref="Offset"/> as <c>stroke-dashoffset</c> and the cap as <c>stroke-linecap</c>; the
/// painter draws the same lengths with the same cap, so a PNG's dashes lie where a browser puts the SVG's.
/// <para>
/// The default pattern has round caps (the SVG's own): a cap adds half the width at both ends of a dash, so the dash is
/// written a width shorter and the gap a width longer than <see cref="GeometryStroke.DefaultDash"/> and
/// <see cref="GeometryStroke.DefaultGap"/>, and the ink keeps those lengths. An explicit pattern is taken as written and
/// cut square (butt caps), at the ends of an open line too. A pattern of more than one dash and gap is
/// <see cref="List"/>; <see cref="On"/> and <see cref="Off"/> are its first two lengths.
/// </para>
/// <para>
/// The pattern starts at the first point of the line or outline, <see cref="Offset"/> into it (with a dash when that is
/// zero), and runs the way its points do. A closed
/// outline's pattern ends where it started and does not carry over. The shapes without points start where their SVG
/// element does: a rectangle where its top side begins (<see cref="RectangleStart"/>) and an ellipse at its rightmost
/// point, both clockwise.
/// </para>
/// </summary>
/// <param name="On">Length of a dash along the center line, without its caps.</param>
/// <param name="Off">Length of the gap between two dashes, caps not taken off.</param>
/// <param name="Cap">How every dash ends: a half circle of the stroke's width (round), half the width more (square), or cut at its length (butt).</param>
internal readonly record struct StrokeDashes(float On, float Off, StrokeCap Cap) {
    /// <summary>Every dash ends in a half circle of the stroke's width.</summary>
    internal bool RoundCaps => Cap == StrokeCap.Round;

    /// <summary>How far a dash's ink reaches past each end of its length along the line: half the width for a square or round cap.</summary>
    internal float Reach { get; init; }

    /// <summary>Seconds an SVG's dashes take to run from offset 900 to 0 (<see cref="StrokePattern.AnimationSeconds"/>); 0 for still.</summary>
    internal byte AnimationSeconds { get; init; }

    /// <summary>From the start of the pattern to its next start.</summary>
    internal float Period => List is { } list ? list.Period : On + Off;

    /// <summary>How far into the pattern the line starts (<c>stroke-dashoffset</c>).</summary>
    internal float Offset { get; init; }

    /// <summary>A pattern of more than two lengths, which <see cref="On"/> and <see cref="Off"/> begin; null for a pair.</summary>
    internal StrokePattern? List { get; init; }

    /// <summary>The dashes of a pattern, or the default ones of a stroke this wide.</summary>
    internal static StrokeDashes Of(StrokePattern? pattern, float width) => pattern is { } given
        ? new(given[0], given[1], given.Cap) { Offset = given.Offset, List = given.Count > 2 ? given : null, Reach = given.Cap == StrokeCap.Butt ? 0 : width / 2, AnimationSeconds = given.AnimationSeconds }
        : new(GeometryStroke.DefaultDash(width) - width, GeometryStroke.DefaultGap(width) + width, StrokeCap.Round) { Reach = width / 2 };

    /// <summary>Where a (rounded) rectangle's pattern starts: the left end of its top side, as an SVG <c>rect</c>'s outline does.</summary>
    internal static Vector2 RectangleStart(float left, float top, float cornerRadius) => new(left + cornerRadius, top);
}

/// <summary>When an arc is a whole turn, for the sinks that draw one differently from a part of one.</summary>
internal static class ArcSweep {
    /// <summary>
    /// The gap, in pixels along the larger radius, under which an arc's two ends are one point: the SVG writer cannot write
    /// them apart (a browser leaves out an arc that ends where it starts), so it writes the ellipse, and the painter fills
    /// the ellipse too rather than a sector with a seam.
    /// </summary>
    internal const double ClosedGap = 0.02;

    /// <summary>Whether an arc of <paramref name="sweep"/> radians, either way, comes back to where it starts.</summary>
    internal static bool IsWholeTurn(Vector2 radii, double sweep) => (Math.Tau - Math.Abs(sweep)) * MathF.Max(radii.X, radii.Y) < ClosedGap;
}

/// <summary>A label placed on terminal cells, passed to <see cref="IGeometrySink.DrawText"/>.</summary>
internal readonly record struct GeometryText {
    /// <summary>
    /// The font size for labels on cells of this size, in every output: 80% of the line, narrowed so the font's 0.6 em
    /// advance fits the cell, so the text fills its cells unless they are too low for it.
    /// </summary>
    internal static float FontSize(float cellWidth, float cellHeight) => MathF.Min(cellHeight * 0.8f, cellWidth / 0.6f);

    /// <summary>Left edge in pixels.</summary>
    public float Left { get; init; }
    /// <summary>Top edge in pixels.</summary>
    public float Top { get; init; }
    /// <summary>Width of one cell (one monospace column) in pixels.</summary>
    public float CellWidth { get; init; }
    /// <summary>Height of the line in pixels.</summary>
    public float CellHeight { get; init; }
    /// <summary>Columns the text occupies (wide characters take two).</summary>
    public int Cells { get; init; }
    /// <summary>The text, one line.</summary>
    public string Value { get; init; }
    /// <summary>Text RGB: the label's color, else the foreground.</summary>
    public int Color { get; init; }
    /// <summary>RGB painted behind the text, or -1 for none.</summary>
    public int Fill { get; init; }
    /// <summary>Bold, italic, underline and strikethrough.</summary>
    public LabelDecoration Decoration { get; init; }

    /// <summary>Width in pixels: <see cref="Cells"/> × <see cref="CellWidth"/>.</summary>
    public float Width => Cells * CellWidth;
}

/// <summary>Which point of a <see cref="GeometryLabel"/>'s line its <see cref="GeometryLabel.X"/> names.</summary>
public enum GeometryAnchor : byte {
    /// <summary>X is the left end of the line.</summary>
    Start,
    /// <summary>X is the center of the line.</summary>
    Middle,
    /// <summary>X is the right end of the line.</summary>
    End,
}

/// <summary>One line of text placed in pixels, which <see cref="ILabelFontFace"/> draws.</summary>
public readonly record struct GeometryLabel {
    /// <summary>The horizontal anchor in pixels; <see cref="Anchor"/> says which end or the middle.</summary>
    public float X { get; init; }
    /// <summary>The vertical middle of the line box in pixels (SVG's <c>dominant-baseline: central</c>).</summary>
    public float Y { get; init; }
    /// <summary>What <see cref="X"/> anchors.</summary>
    public GeometryAnchor Anchor { get; init; }
    /// <summary>The measured width of <see cref="Value"/> in pixels (see <see cref="LabelFont.Measure(ReadOnlySpan{char})"/>).</summary>
    public float Width { get; init; }
    /// <summary>The em size in pixels.</summary>
    public float FontSize { get; init; }
    /// <summary>The line box height in pixels.</summary>
    public float LineHeight { get; init; }
    /// <summary>The CSS font-family whose metrics <see cref="Width"/> was measured with.</summary>
    public string FontFamily { get; init; }
    /// <summary>The host face used to measure and rasterize this label, or null for embedded-font output.</summary>
    public ILabelFontFace? FontFace { get; init; }
    /// <summary>The text, one line.</summary>
    public string Value { get; init; }
    /// <summary>The color of the text, with its opacity.</summary>
    public required RgbaColor Color { get; init; }
    /// <summary>Bold, italic, underline and strikethrough.</summary>
    public LabelDecoration Decoration { get; init; }
    /// <summary>Clockwise rotation in degrees about (<see cref="X"/>, <see cref="Y"/>); zero leaves the line horizontal.</summary>
    public float Rotation { get; init; }
    /// <summary>
    /// Room after each character in pixels (CSS <c>letter-spacing</c>), which <see cref="Width"/> includes; zero for none. Internal:
    /// only Diagramma's own SVG writer and rasterizer draw it.
    /// </summary>
    internal float LetterSpacing { get; init; }
    /// <summary>See <see cref="LabelFont.Weight"/>.</summary>
    internal ushort Weight { get; init; }
    /// <summary>
    /// The link the text is in the label for, or null. SVG writes it as an <c>&lt;a&gt;</c>; every other sink gets the text underlined.
    /// </summary>
    internal LabelLink? Link { get; init; }

    /// <summary>The left end of the line in pixels.</summary>
    public float Left => Anchor switch {
        GeometryAnchor.Middle => X - (Width / 2),
        GeometryAnchor.End => X - Width,
        _ => X,
    };

    internal (Vector2 Min, Vector2 Max) InkBounds() {
        if (FontFace is { } face) {
            LabelInkBounds ink = face.GetInkBounds(this);
            (Vector2 faceMin, Vector2 faceMax) = (ink.Min, ink.Max);
            if (!float.IsFinite(faceMin.X) || !float.IsFinite(faceMin.Y) || !float.IsFinite(faceMax.X) || !float.IsFinite(faceMax.Y)
                || faceMin.X > faceMax.X || faceMin.Y > faceMax.Y) {
                throw new InvalidOperationException("The font face returned invalid ink bounds.");
            }

            return (faceMin, faceMax);
        }
        return BoxBounds(MathF.Max(FontSize, LineHeight));
    }

    /// <summary>The box of the line, turned with it: an em wider at each end, and <paramref name="reach"/> up and down from its middle.</summary>
    internal (Vector2 Min, Vector2 Max) BoxBounds(float reach) {
        reach = MathF.Max(reach, LineHeight);
        Vector2 min = new(Left - FontSize, Y - reach), max = new(Left + Width + FontSize, Y + reach);
        if (Rotation == 0)
            return (min, max);
        var rotation = new PointRotation(Rotation, new(X, Y));
        Vector2 a = rotation.Turn(min), b = rotation.Turn(new(max.X, min.Y));
        Vector2 c = rotation.Turn(max), d = rotation.Turn(new(min.X, max.Y));
        return (Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d)), Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d)));
    }
}
