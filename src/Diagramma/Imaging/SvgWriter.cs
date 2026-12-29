using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Unicode;

namespace Diagramma.Imaging;

/// <summary>Mermaid 13's <c>dropShadow</c> values: redux and the modern default's, their dark ones', neo's and neo-dark's.</summary>
internal enum SvgShadow : byte { None, Black, White, Neo, NeoDark }

/// <summary>
/// SVG as an <see cref="IGeometrySink"/>: writes UTF-8 straight into an <see cref="IBufferWriter{T}"/>. Geometry
/// uses groups with round caps and joins (the rasterizer's capsule strokes) and the even-odd fill rule;
/// labels are written as <c>&lt;text&gt;</c> in paint order. Gradient IDs encode their exact endpoints and stops so
/// separately generated SVGs can be embedded together without differently defined gradients sharing an ID. Numbers
/// have at most two decimals. Geometry-only output allocates nothing; embedded images use pooled PNG/base64 scratch.
/// </summary>
internal ref struct SvgWriter : IGeometrySink {
    private const int Chunk = 4096;
    private const string DefaultScope = "diagramma";
    private readonly IBufferWriter<byte> _output;
    private readonly string _fontFamily;
    private readonly bool _useMaxWidth;
    private readonly string? _accessibleTitle, _accessibleDescription;
    private readonly PixelScene? _interactionScene;
    private readonly bool _relativeLinksOnly;
    private readonly float _interactionScale;
    private readonly bool _interactions, _dataAst;
    private readonly BidiPolicy _bidi;
    private readonly SvgThemeVariables? _variables;
    private readonly Mermaid.Parsing.SvgClassNames? _classes;
    private bool _hasInteractions;
    /// <summary>The label links written so far, for the regions that go over the labels.</summary>
    private List<(Vector2 Min, Vector2 Max, string Href, LabelLink Link)>? _labelLinks;
    private readonly string? _rootId;
    // The prefix of every other id: the root id when it is a valid scope, otherwise null with _scopeHash set.
    private readonly string? _scope;
    private readonly uint _scopeHash;
    private Span<byte> _span;
    private int _used;
    private GeometryFrame _frame;
    private Part _part;
    private bool _masked;
    private float _fontSize;
    private bool _cellFont;
    private GeometryGradient _lastGradient;
    private uint _gradientSerial;
    private Layout.OutlineGradient? _outlineGradient;
    private bool _outlined;
    private Base64BufferWriter? _imageWriter;
    private SvgShadow _shadow;
    /// <summary>The seconds of the animated dashes the stroke just written asks for (<see cref="StrokeDashes.AnimationSeconds"/>); 0 for none.</summary>
    private byte _animate;
    /// <summary>The arcs the polygon written next was flattened from (<see cref="Arcs"/>), or none.</summary>
    private ArcRuns _arcs;

    /// <summary>What is open: the geometry group, the label mask, nothing, or the label group.</summary>
    private enum Part : byte { Geometry, Mask, Closed, Labels }

    internal SvgWriter(IBufferWriter<byte> output, string fontFamily, bool useMaxWidth = false, string? accessibleTitle = null, string? accessibleDescription = null,
        PixelScene? interactionScene = null, bool relativeLinksOnly = false, float interactionScale = 1, in SvgOptions options = default,
        PixelScene? cssScene = null) {
        _output = output;
        _fontFamily = fontFamily;
        _useMaxWidth = useMaxWidth;
        _accessibleTitle = accessibleTitle;
        _accessibleDescription = accessibleDescription;
        _interactionScene = interactionScene;
        _relativeLinksOnly = relativeLinksOnly;
        _interactionScale = interactionScale;
        _span = default;
        _interactions = !options.DisableInteractions;
        _bidi = options.Bidi;
        _dataAst = options.DataAst;
        if (cssScene is not null) {
            _classes = cssScene.ClassNames;
            _variables = SvgThemeVariables.Of(cssScene.Look, _classes?.Palettes ?? Mermaid.Parsing.SvgPalettes.None);
        }
        if (!string.IsNullOrEmpty(options.IdPrefix)) {
            _rootId = options.IdPrefix;
            if (IsScope(_rootId))
                _scope = _rootId;
            else
                _scopeHash = Fnv1a(_rootId);
        }
        else
            _scope = DefaultScope;
    }

    /// <summary>Whether an id can prefix the others as it is (Mermaid 13's <c>styleScope</c>: <c>^[A-Za-z_][\w-]{0,63}$</c>).</summary>
    internal static bool IsScope(ReadOnlySpan<char> id) {
        if (id.IsEmpty || id.Length > 64 || !(char.IsAsciiLetter(id[0]) || id[0] == '_'))
            return false;
        foreach (char c in id[1..]) {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
                return false;
        }
        return true;
    }

    /// <summary>FNV-1a (32-bit) over UTF-16 code units, as Mermaid 13's <c>hash36</c> computes it.</summary>
    internal static uint Fnv1a(ReadOnlySpan<char> text) {
        uint hash = 0x811c9dc5;
        foreach (char c in text)
            hash = unchecked((hash ^ c) * 0x01000193);
        return hash;
    }

    /// <summary>The prefix of the mask and gradient ids: the scope, or <c>p-</c> and the id's hash in base 36.</summary>
    private void WriteScope() {
        if (_scope is not null) {
            WriteAscii(_scope);
            return;
        }
        Write("p-"u8);
        // An inline buffer, not a stackalloc: this method loops, and would be fully optimised on its first call.
        Buffer16<byte> digitBuffer = default;
        Span<byte> digits = digitBuffer[..7];
        int at = digits.Length;
        uint value = _scopeHash;
        do {
            uint digit = value % 36;
            digits[--at] = (byte)(digit < 10 ? '0' + digit : 'a' + digit - 10);
            value /= 36;
        } while (value != 0);
        Write(digits[at..]);
    }

    public readonly bool SupportsGradientFills => true;
    public readonly bool SupportsMultiplyBlend => true;
    public readonly bool SupportsImages => true;

    public void DrawImage(in GeometryImage image, Vector2 min, Vector2 max) {
        if (!image.Available || max.X <= min.X || max.Y <= min.Y)
            return;
        OpenGeometryAfterLabels();
        Write("<image x=\""u8);
        Write(min.X);
        Write("\" y=\""u8);
        Write(min.Y);
        Write("\" width=\""u8);
        Write(max.X - min.X);
        Write("\" height=\""u8);
        Write(max.Y - min.Y);
        Write("\" preserveAspectRatio=\"none\" href=\"data:image/png;base64,"u8);
        Flush();
        _imageWriter ??= new(_output);
        PngEncoder.EncodeRgba(_imageWriter, image.Pixels.Span, image.Width, image.Height,
            new PngOptions { Compression = PngCompression.Fastest });
        _imageWriter.Complete();
        Write("\"/>\n"u8);
    }

    /// <summary>
    /// An image a label shows (Mermaid 13's <c>imageLabels</c>): <c>&lt;image href&gt;</c> with its URL checked again under
    /// <see cref="SvgOptions.RelativeLinksOnly"/> (Mermaid's <c>stricter</c>), its alt text as <c>aria-label</c> and its title as a
    /// <c>&lt;title&gt;</c>; nothing when the URL is refused. The library never fetches it.
    /// </summary>
    internal void DrawLabelImage(Layout.Pixels.PixelLabelImage image, Vector2 min, Vector2 max) {
        if (max.X <= min.X || max.Y <= min.Y || SvgLinks.CheckImage(image.Href, _relativeLinksOnly) is not { } href)
            return;
        OpenGeometryAfterLabels();
        string? target = _interactions && image.Link is { } link ? SvgLinks.Check(link.Url, _relativeLinksOnly) : null;
        if (target is not null) {
            OpenLink(target, image.Link!);
            (_labelLinks ??= []).Add((min, max, target, image.Link!));
        }
        Write("<image x=\""u8);
        Write(min.X);
        Write("\" y=\""u8);
        Write(min.Y);
        Write("\" width=\""u8);
        Write(max.X - min.X);
        Write("\" height=\""u8);
        Write(max.Y - min.Y);
        Write("\" preserveAspectRatio=\"xMidYMid meet\" href=\""u8);
        WriteEscaped(href);
        if (image.Alt is { Length: > 0 } alt) {
            Write("\" aria-label=\""u8);
            WriteEscaped(alt);
        }
        if (image.Title is { Length: > 0 } title) {
            Write("\"><title>"u8);
            WriteEscaped(title);
            Write("</title></image>"u8);
        }
        else
            Write("\"/>"u8);
        Write(target is null ? "\n"u8 : "</a>\n"u8);
    }

    internal void Dispose() {
        _imageWriter?.Dispose();
        _imageWriter = null;
    }

    /// <summary>The font size for labels on cells of this size.</summary>
    internal static float FontSize(float cellWidth, float cellHeight) => GeometryText.FontSize(cellWidth, cellHeight);

    public void BeginFrame(in GeometryFrame frame) {
        _frame = frame;
        _gradientSerial = 0;
        _outlineGradient = null;
        _outlined = false;
        Write("<svg xmlns=\"http://www.w3.org/2000/svg\""u8);
        if (_rootId is not null) {
            Write(" id=\""u8);
            WriteEscaped(_rootId);
            Write('"');
        }
        Write(" width=\""u8);
        if (_useMaxWidth)
            Write("100%"u8);
        else {
            Write(frame.Width);
            Write("\" height=\""u8);
            Write(frame.Height);
        }
        Write("\" viewBox=\"0 0 "u8);
        Write(frame.Width);
        Write(' ');
        Write(frame.Height);
        if (_useMaxWidth) {
            Write("\" style=\"max-width:"u8);
            Write(frame.Width);
            Write("px"u8);
        }
        Write('"');
        if (_classes is not null) {
            Write(" class=\""u8);
            WriteEscaped(_classes.Root);
            Write('"');
        }
        if (!string.IsNullOrEmpty(_accessibleTitle) || !string.IsNullOrEmpty(_accessibleDescription))
            Write(" role=\"img\""u8);
        Write(">\n"u8);
        if (!string.IsNullOrEmpty(_accessibleTitle)) {
            Write("<title>"u8);
            WriteEscaped(_accessibleTitle);
            Write("</title>\n"u8);
        }
        if (!string.IsNullOrEmpty(_accessibleDescription)) {
            Write("<desc>"u8);
            WriteEscaped(_accessibleDescription);
            Write("</desc>\n"u8);
        }
        if (frame.Background >= 0) {
            Write("<rect width=\"100%\" height=\"100%\""u8);
            Fill(new RgbaColor(frame.Background));
            Write("/>\n"u8);
        }
        Write("<g"u8);
        if (frame.ClearsToTransparent) {
            Write(" mask=\"url(#"u8);
            WriteScope();
            Write("-labels)\""u8);
            _masked = true;
        }
        Write(" fill-rule=\"evenodd\" stroke-linecap=\"round\">\n"u8);
        _part = Part.Geometry;
    }

    /// <summary>Puts the theme's drop shadow on the next shape written, as Mermaid 13's <c>filter</c> attribute.</summary>
    internal void Shadow(SvgShadow shadow) => _shadow = shadow;

    /// <summary>The shapes written from here to <see cref="CloseGroup"/> are faded as one picture.</summary>
    internal void OpenGroup(byte share) {
        OpenGeometryAfterLabels();
        Write("<g opacity=\""u8);
        Write(share / 255f);
        Write("\">\n"u8);
    }

    internal void CloseGroup() => Write("</g>\n"u8);

    /// <summary>Forgets a shadow no shape took.</summary>
    internal void NoShadow() => _shadow = SvgShadow.None;

    /// <summary>
    /// The element written next is stroked with the theme's outline gradient: one definition, before the first such element, as
    /// Mermaid 13 writes it (core/src/svg/writer.ts), whose id holds its colors, so SVGs in one page never share an id for two gradients.
    /// </summary>
    internal void OutlineWith(Layout.OutlineGradient gradient) {
        if (_outlineGradient is null) {
            _outlineGradient = gradient;
            OpenGeometryAfterLabels();
            Write("<defs><linearGradient id=\""u8);
            WriteOutlineId(gradient);
            Write("\" gradientUnits=\"objectBoundingBox\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"0\">"u8);
            OutlineStop("<stop offset=\"0\" stop-color=\""u8, "gradientStart"u8, gradient.From);
            OutlineStop("<stop offset=\"1\" stop-color=\""u8, "gradientStop"u8, gradient.To);
            Write("</linearGradient></defs>\n"u8);
        }
        _outlined = true;
    }

    /// <summary>A rectangle filled and outlined, as one element.</summary>
    internal void FillAndStrokeRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Rectangle(left, top, right, bottom, radius);
        Fill(ink);
        Stroke(stroke, false);
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>An ellipse filled and outlined, as one element.</summary>
    internal void FillAndStrokeEllipse(Vector2 center, Vector2 radii, RgbaColor ink, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Ellipse(center, radii);
        Fill(ink);
        Stroke(stroke, false);
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>The polygon written next is these arcs flattened, at the sink's scale, and is written as them.</summary>
    internal void Arcs(in ArcRuns arcs) => _arcs = arcs;

    /// <summary>
    /// A closed outline's element as far as its geometry: a polygon, or the pending arcs (<see cref="Arcs"/>) as a path of
    /// arc commands between the arcs' end points, the kind of path Mermaid 13 writes a cylinder and a Venn circle as.
    /// </summary>
    private void Outline(scoped ReadOnlySpan<Vector2> points) {
        ArcRuns arcs = _arcs;
        _arcs = default;
        int first = arcs.First, second = arcs.Second;
        bool whole = first == points.Length && second == 0 && (first & 1) == 0;
        if (first < 2 || second == 1 || second < 0 || first + second > points.Length || (second == 0 && !whole)) {
            Points("<polygon"u8, points);
            return;
        }
        Write("<path d=\"M"u8);
        Point(points[0]);
        if (whole) {
            ArcTo(arcs.Radii, false, true, points[first / 2]);
            ArcTo(arcs.Radii, false, true, points[0]);
        }
        else {
            ArcTo(arcs.Radii, false, true, points[first - 1]);
            Write(" L"u8);
            Point(points[first]);
            ArcTo(arcs.Radii, false, true, points[first + second - 1]);
            for (int i = first + second; i < points.Length; i++) {
                Write(" L"u8);
                Point(points[i]);
            }
        }
        Write(" Z\""u8);
    }

    /// <summary>A polygon filled and outlined, as one element.</summary>
    internal void FillAndStrokePolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Outline(points);
        Fill(ink);
        Stroke(stroke, false);
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>
    /// The pending shadow's <c>filter</c>, Mermaid 13's theme value (theme.spec.ts, "drop shadow"), then none. Its offsets
    /// and blur are multiplied by the scale as the geometry is, so the shadow keeps its proportion to the shape.
    /// </summary>
    private void Filter() {
        if (_shadow == SvgShadow.None)
            return;
        (int x, int y, int blur) = _shadow switch {
            SvgShadow.Black or SvgShadow.White => (4, 4, 0),
            SvgShadow.Neo => (0, 1, 2),
            _ => (1, 2, 2),
        };
        Write(" filter=\"drop-shadow("u8);
        ShadowLength(x);
        Write(' ');
        ShadowLength(y);
        Write(' ');
        ShadowLength(blur);
        Write(_shadow switch {
            SvgShadow.Black => " rgb(0 0 0 / 0.06))\""u8,
            SvgShadow.White => " rgb(255 255 255 / 0.06))\""u8,
            SvgShadow.Neo => " rgb(0 0 0 / 0.25))\""u8,
            _ => " rgb(185 185 185 / 0.2))\""u8,
        });
        _shadow = SvgShadow.None;
    }

    private void ShadowLength(int length) {
        if (length == 0) {
            Write('0');
            return;
        }
        Write(length * _interactionScale);
        Write("px"u8);
    }

    public void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) {
        if (right <= left || bottom <= top)
            return;
        OpenGeometryAfterLabels();
        Rectangle(left, top, right, bottom, 0);
        Fill(ink);
        Filter();
        Write("/>\n"u8);
    }

    public void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => FillPolygon(points, ink, false);

    public void FillMultiplyPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => FillPolygon(points, ink, true);

    private void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink, bool multiply) {
        if (points.Length < 3) {
            _arcs = default;
            return;
        }
        OpenGeometryAfterLabels();
        Outline(points);
        Fill(ink);
        if (multiply)
            Write(" style=\"mix-blend-mode:multiply\""u8);
        Filter();
        Write("/>\n"u8);
    }

    public void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) => FillGradientPolygon(points, gradient, false);

    public void FillMultiplyGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) => FillGradientPolygon(points, gradient, true);

    private void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient, bool multiply) {
        if (points.Length < 3)
            return;
        OpenGeometryAfterLabels();
        if (_gradientSerial == 0 || gradient != _lastGradient) {
            _lastGradient = gradient;
            _gradientSerial++;
            GradientDefinition(gradient);
        }
        Points("<polygon"u8, points);
        Write(" fill=\"url(#"u8);
        WriteGradientId(_lastGradient);
        Write(")\""u8);
        if (multiply)
            Write(" style=\"mix-blend-mode:multiply\""u8);
        Filter();
        Write("/>\n"u8);
    }

    private void GradientDefinition(in GeometryGradient gradient) {
        Write("<defs><linearGradient id=\""u8);
        WriteGradientId(gradient);
        Write("\" gradientUnits=\"userSpaceOnUse\" x1=\""u8);
        Write(gradient.Start.X);
        Write("\" y1=\""u8);
        Write(gradient.Start.Y);
        Write("\" x2=\""u8);
        Write(gradient.End.X);
        Write("\" y2=\""u8);
        Write(gradient.End.Y);
        Write("\"><stop offset=\"0\" stop-color=\""u8);
        Color(gradient.From.Rgb);
        Write("\" stop-opacity=\""u8);
        Write(gradient.From.Alpha / 255f);
        Write("\"/><stop offset=\"1\" stop-color=\""u8);
        Color(gradient.To.Rgb);
        Write("\" stop-opacity=\""u8);
        Write(gradient.To.Alpha / 255f);
        Write("\"/></linearGradient></defs>\n"u8);
    }

    public void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) {
        OpenGeometryAfterLabels();
        Ellipse(center, radii);
        Fill(ink);
        Filter();
        Write("/>\n"u8);
    }

    public void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) {
        OpenGeometryAfterLabels();
        Rectangle(left, top, right, bottom, radius);
        Fill(ink);
        Filter();
        Write("/>\n"u8);
    }

    public void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) {
        // A whole turn is the ellipse; nearly one, too near for its two ends to be written apart, is as well.
        if (WholeTurn(radii, sweep)) {
            FillEllipse(center, radii, ink);
            return;
        }
        OpenGeometryAfterLabels();
        Write("<path d=\"M"u8);
        Point(center);
        Write(" L"u8);
        Arc(center, radii, start, sweep);
        Write(" Z\""u8);
        Fill(ink);
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>
    /// A part of a ring (<see cref="PixelCommandKind.FillRing"/>) as arc commands, as d3's arc writes Mermaid's pie slices:
    /// the outer arc clockwise, a line in, the inner arc back. Its corners are the ones its flattened outline starts and
    /// ends each arc at, at <paramref name="scale"/>. A whole turn is two circles, each of two half turns, the inner one a hole.
    /// </summary>
    internal void FillRing(Vector2 center, float inner, float outer, double start, double end, float scale, RgbaColor ink) {
        OpenGeometryAfterLabels();
        Vector2 from = RingOutline.Turn(start);
        // A gap too narrow for two written points to tell its sides apart is closed: an arc back to where it starts draws nothing.
        bool whole = (1 - (end - start)) * Math.Tau * outer * scale < 0.02;
        Vector2 to = RingOutline.Turn(whole ? start + 0.5 : end);
        Write("<path d=\"M"u8);
        Point((center + (from * outer)) * scale);
        RingArc(outer * scale, whole || end - start > 0.5, true, (center + (to * outer)) * scale);
        if (whole)
            RingArc(outer * scale, true, true, (center + (from * outer)) * scale);
        if (inner <= 0) {
            if (!whole) {
                Write(" L"u8);
                Point(center * scale);
            }
        }
        else if (whole) {
            Write(" Z M"u8);
            Point((center + (from * inner)) * scale);
            RingArc(inner * scale, true, false, (center + (to * inner)) * scale);
            RingArc(inner * scale, true, false, (center + (from * inner)) * scale);
        }
        else {
            Write(" L"u8);
            Point((center + (to * inner)) * scale);
            RingArc(inner * scale, end - start > 0.5, false, (center + (from * inner)) * scale);
        }
        Write(" Z\""u8);
        Fill(ink);
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>A circular arc command to <paramref name="end"/>.</summary>
    private void RingArc(float radius, bool large, bool clockwise, Vector2 end) => ArcTo(new(radius), large, clockwise, end);

    public void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Write("<line x1=\""u8);
        Write(start.X);
        Write("\" y1=\""u8);
        Write(start.Y);
        Write("\" x2=\""u8);
        Write(finish.X);
        Write("\" y2=\""u8);
        // A level line has no box for the gradient to run across, and would not be drawn: its end is lifted a hair, as Mermaid 13 lifts it.
        Write(_outlined && start.Y == finish.Y ? finish.Y + 0.01f : finish.Y);
        Write('"');
        Stroke(stroke, false);
        Filter();
        EndStroked("line"u8);
    }

    public void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) {
        if (points.Length < 2) {
            _arcs = default;
            return;
        }
        OpenGeometryAfterLabels();
        if (closed)
            Outline(points);
        else
            Points("<polyline"u8, points);
        Stroke(stroke, true);
        Filter();
        if (closed)
            Write("/>\n"u8);
        else
            EndStroked("polyline"u8);
    }

    public void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) {
        if (points.Length < 4)
            return;
        OpenGeometryAfterLabels();
        Write("<path d=\"M"u8);
        Point(points[0]);
        Write(" C"u8);
        for (int i = 1; i < points.Length; i++) {
            if (i > 1)
                Write(' ');
            Point(points[i]);
        }
        Write('"');
        Stroke(stroke, true);
        Filter();
        EndStroked("path"u8);
    }

    public void DrawLabel(in GeometryLabel label) {
        if (string.IsNullOrEmpty(label.Value))
            return;
        if (_part != Part.Labels) {
            CloseGeometry();
            Write("<g dominant-baseline=\"central\">\n"u8);
            _part = Part.Labels;
        }
        string? href = label.Link is { } link ? SvgLinks.Check(link.Url, _relativeLinksOnly) : null;
        bool anchored = href is not null && _interactions;
        if (anchored) {
            OpenLink(href!, label.Link!);
            Vector2 half = new(0, label.LineHeight / 2);
            if (label.Rotation == 0)
                (_labelLinks ??= []).Add((new Vector2(label.Left, label.Y) - half, new Vector2(label.Left + label.Width, label.Y) + half, href!, label.Link!));
        }
        Write("<text x=\""u8);
        Write(label.X);
        Write("\" y=\""u8);
        Write(label.Y);
        Write('"');
        if (label.Rotation != 0) {
            Write(" transform=\"rotate("u8);
            Write(label.Rotation);
            Write(' ');
            Write(label.X);
            Write(' ');
            Write(label.Y);
            Write(")\""u8);
        }
        if (label.Anchor != GeometryAnchor.Start)
            Write(label.Anchor == GeometryAnchor.Middle ? " text-anchor=\"middle\""u8 : " text-anchor=\"end\""u8);
        Write(" font-family=\""u8);
        WriteEscaped(string.IsNullOrEmpty(label.FontFamily) ? _fontFamily : label.FontFamily);
        Write("\" font-size=\""u8);
        Write(label.FontSize);
        Write('"');
        if (label.LetterSpacing != 0) {
            Write(" letter-spacing=\""u8);
            Write(label.LetterSpacing);
            Write('"');
        }
        if (label.Value.StartsWith(' ') || label.Value.EndsWith(' ') || label.Value.Contains("  ", StringComparison.Ordinal))
            Write(" xml:space=\"preserve\""u8);
        Fill(new RgbaColor(label.Color, label.Alpha ?? 255), SvgPaint.Text);
        Decoration(href is null ? label.Decoration : label.Decoration | LabelDecoration.Underline, label.Weight);
        Write('>');
        WriteEscaped(label.Value);
        Write(anchored ? "</text></a>\n"u8 : "</text>\n"u8);
    }

    // Mermaid 13's inline anchor (core/src/svg/writer.ts openLink), whose text is a <text> of its own here.
    private void OpenLink(string href, LabelLink link) {
        Write("<a href=\""u8);
        WriteEscaped(href);
        Write("\" target=\""u8);
        WriteEscaped(link.Target);
        Write(link.Target == "_blank" ? "\" rel=\"noopener noreferrer\" cursor=\"pointer\">"u8 : "\" cursor=\"pointer\">"u8);
        if (link.Title is { Length: > 0 } title) {
            Write("<title>"u8);
            WriteEscaped(title);
            Write("</title>"u8);
        }
    }

    public void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Ellipse(center, radii);
        Stroke(stroke, true);
        Filter();
        Write("/>\n"u8);
    }

    public void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Rectangle(left, top, right, bottom, radius);
        Stroke(stroke, true);
        Filter();
        Write("/>\n"u8);
    }

    public void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) {
        OpenGeometryAfterLabels();
        Write("<path d=\"M"u8);
        Arc(center, radii, start, sweep);
        Write('"');
        Stroke(stroke, true);
        Filter();
        EndStroked("path"u8);
    }

    public void ClearRectangle(float left, float top, float right, float bottom, int background) {
        if (right <= left || bottom <= top)
            return;
        if (background >= 0) {
            CloseMask();
            Rectangle(left, top, right, bottom, 0);
            Fill(new RgbaColor(background));
            Write("/>\n"u8);
            return;
        }
        // SVG cannot erase pixels: transparent clears become black holes in a mask over the geometry group.
        if (_part == Part.Geometry && _masked)
            OpenMask();
        if (_part != Part.Mask)
            return;
        Rectangle(left, top, right, bottom, 0);
        Write(" fill=\"#000\"/>\n"u8);
    }

    public void DrawText(in GeometryText text) {
        if (text.Cells <= 0 || string.IsNullOrEmpty(text.Value))
            return;
        if (_part != Part.Labels) {
            CloseGeometry();
            _cellFont = true;
            _fontSize = FontSize(text.CellWidth, text.CellHeight);
            Write("<g font-family=\""u8);
            WriteEscaped(_fontFamily);
            Write("\" font-size=\""u8);
            Write(_fontSize);
            Write("\" dominant-baseline=\"central\">\n"u8);
            _part = Part.Labels;
        }
        if (text.Fill >= 0) {
            Rectangle(text.Left, text.Top, text.Left + text.Width, text.Top + text.CellHeight, 0);
            Fill(new RgbaColor(text.Fill));
            Write("/>\n"u8);
        }
        Write("<text x=\""u8);
        Write(text.Left);
        Write("\" y=\""u8);
        Write(text.Top + (text.CellHeight / 2));
        Write("\" textLength=\""u8);
        Write(text.Width);
        Write('"');
        if (!_cellFont) {
            Write(" font-family=\""u8);
            WriteEscaped(_fontFamily);
            Write('"');
        }
        float size = FontSize(text.CellWidth, text.CellHeight);
        if (size != _fontSize) {
            Write(" font-size=\""u8);
            Write(size);
            Write('"');
        }
        // XML collapses runs of spaces unless told not to; most labels have none, so only those that do say so.
        if (text.Value.StartsWith(' ') || text.Value.EndsWith(' ') || text.Value.Contains("  ", StringComparison.Ordinal) || text.Value.Contains('	'))
            Write(" xml:space=\"preserve\""u8);
        Fill(new RgbaColor(text.Color), SvgPaint.Text);
        Decoration(text.Decoration);
        Write('>');
        WriteEscaped(text.Value);
        Write("</text>\n"u8);
    }

    private void Decoration(LabelDecoration decoration, ushort weight = 0) {
        bool bold = (decoration & LabelDecoration.Bold) != 0;
        // The author's weight names text in the face it is drawn in; a word bold on its own, or a row that is regular, keeps that.
        if (weight != 0 && bold == weight >= 600) {
            Write(" font-weight=\""u8);
            Write(weight);
            Write('"');
        }
        else if (bold)
            Write(" font-weight=\"bold\""u8);
        if ((decoration & LabelDecoration.Italic) != 0)
            Write(" font-style=\"italic\""u8);
        LabelDecoration lines = decoration & (LabelDecoration.Underline | LabelDecoration.Strikethrough | LabelDecoration.Overline);
        if (lines != 0) {
            Write(lines switch {
                LabelDecoration.Underline => " text-decoration=\"underline\""u8,
                LabelDecoration.Strikethrough => " text-decoration=\"line-through\""u8,
                LabelDecoration.Overline => " text-decoration=\"overline\""u8,
                LabelDecoration.Underline | LabelDecoration.Strikethrough => " text-decoration=\"underline line-through\""u8,
                LabelDecoration.Underline | LabelDecoration.Overline => " text-decoration=\"underline overline\""u8,
                LabelDecoration.Strikethrough | LabelDecoration.Overline => " text-decoration=\"overline line-through\""u8,
                _ => " text-decoration=\"underline overline line-through\""u8,
            });
        }
    }

    public void EndFrame() {
        CloseGeometry();
        if (_part == Part.Labels)
            Write("</g>\n"u8);
        Interactions();
        Write("</svg>\n"u8);
        Flush();
        Dispose();
    }

    private void Interactions() {
        if (_interactionScene is not { } scene)
            return;
        string?[]? links = null;
        if (_interactions) {
            for (int index = 0; index < scene.Parts.Count; index++) {
                ScenePart part = scene.Parts[index];
                if (part.Kind == ScenePartKind.Group || part.Link is null && part.Tooltip is null)
                    continue;
                links ??= new string?[scene.Parts.Count];
                if (part.Link is { } link)
                    links[index] = SvgLinks.Check(link.Url, _relativeLinksOnly);
                _hasInteractions |= links[index] is not null || part.Tooltip is not null;
            }
        }
        // Without links or tooltips the regions are written only to carry data-ast or the kept class names.
        bool classes = _classes is { HasParts: true };
        if (!_hasInteractions && !((_dataAst || classes) && scene.PartAreas.Length > 0))
            return;
        Write("<g data-interactions=\"true\" transform=\"scale("u8);
        Write(_interactionScale);
        Write(")\">\n"u8);
        foreach (ref readonly SceneArea area in scene.PartAreas) {
            ScenePart part = scene.Parts[area.Part];
            string? href = links?[area.Part];
            string? tooltip = part.Kind == ScenePartKind.Group || !_hasInteractions ? null : part.Tooltip;
            bool anchor = href is not null;
            Write(anchor ? "<a data-id=\""u8 : "<g data-id=\""u8);
            WriteEscaped(part.Id);
            Write("\" data-part=\""u8);
            Write(area.Part);
            Write('"');
            if (_dataAst)
                AstId(scene, area.Part);
            if (classes && _classes!.Of(part.Kind) is { } className) {
                Write(" class=\""u8);
                WriteEscaped(className);
                Write('"');
            }
            if (anchor) {
                Write(" href=\""u8);
                WriteEscaped(href);
                Write('"');
                if (part.Link!.Target is "_blank" or "_self" or "_parent" or "_top" && part.Link.Target is { } target) {
                    Write(" target=\""u8);
                    WriteEscaped(target);
                    Write('"');
                    if (target == "_blank")
                        Write(" rel=\"noopener noreferrer\""u8);
                }
                Write(" aria-label=\""u8);
                WriteEscaped(tooltip ?? (part.Text.Length > 0 ? part.Text : part.Id));
                Write('"');
            }
            Write('>');
            if (tooltip is not null) {
                Write("<title>"u8);
                WriteEscaped(tooltip);
                Write("</title>"u8);
            }
            if (area.Points is { } points)
                Points(area.Line ? "<polyline"u8 : "<polygon"u8, points);
            else
                Rectangle(area.Min.X, area.Min.Y, area.Max.X, area.Max.Y, 0);
            // Neutral regions block underlying interactions, just as retained scene hit testing does. With class names on, the
            // paint is an inline style, which a host's `.node rect { fill: … }` does not override, so the region stays clear.
            if (classes)
                Write(area.Line
                    ? " style=\"fill:none;stroke:transparent;stroke-width:12px\" pointer-events=\"stroke\"/>"u8
                    : " style=\"fill:transparent;stroke:none\" pointer-events=\"all\"/>"u8);
            else
                Write(area.Line
                    ? " fill=\"none\" stroke=\"transparent\" stroke-width=\"12\" pointer-events=\"stroke\"/>"u8
                    : " fill=\"transparent\" stroke=\"none\" pointer-events=\"all\"/>"u8);
            Write(anchor ? "</a>\n"u8 : "</g>\n"u8);
        }
        Write("</g>\n"u8);
        // The regions lie over the labels, so a label's own links are written once more over them.
        foreach ((Vector2 min, Vector2 max, string href, LabelLink link) in _labelLinks ?? []) {
            OpenLink(href, link);
            Rectangle(min.X, min.Y, max.X, max.Y, 0);
            Write(" fill=\"transparent\" stroke=\"none\" pointer-events=\"all\"/></a>\n"u8);
        }
    }

    /// <summary>
    /// Writes Mermaid 13's AST id of a part as <c>data-ast</c> (core/src/parser-kit/ast.ts): <c>n:</c> and a node's name,
    /// <c>s:</c> and a group's, <c>e:</c>, the ends' names joined by <c>&gt;</c> and <c>#2</c>, <c>#3</c>, … for parallel edges.
    /// <c>%</c>, <c>&gt;</c>, <c>@</c> and <c>#</c> in names are percent-encoded. A part without a name, or a note, has none.
    /// </summary>
    private void AstId(PixelScene scene, int index) {
        ScenePart part = scene.Parts[index];
        switch (part.Kind) {
            case ScenePartKind.Node or ScenePartKind.Group when part.Id.Length > 0:
                Write(part.Kind == ScenePartKind.Node ? " data-ast=\"n:"u8 : " data-ast=\"s:"u8);
                WriteAstName(part.Id);
                break;
            case ScenePartKind.Edge when part.From >= 0 && part.To >= 0 && scene.Parts[part.From].Id.Length > 0 && scene.Parts[part.To].Id.Length > 0:
                Write(" data-ast=\"e:"u8);
                WriteAstName(scene.Parts[part.From].Id);
                Write("&gt;"u8);
                WriteAstName(scene.Parts[part.To].Id);
                int parallel = 1;
                for (int earlier = 0; earlier < index; earlier++) {
                    ScenePart other = scene.Parts[earlier];
                    if (other.Kind == ScenePartKind.Edge && other.From == part.From && other.To == part.To)
                        parallel++;
                }
                if (parallel > 1) {
                    Write('#');
                    Write(parallel);
                }
                break;
            default:
                return;
        }
        Write('"');
    }

    private void WriteAstName(ReadOnlySpan<char> name) {
        while (true) {
            int at = name.IndexOfAny("%>@#");
            if (at < 0) {
                WriteEscaped(name);
                return;
            }
            WriteEscaped(name[..at]);
            Write(name[at] switch {
                '%' => "%25"u8,
                '>' => "%3E"u8,
                '@' => "%40"u8,
                _ => "%23"u8,
            });
            name = name[(at + 1)..];
        }
    }

    private void OpenGeometryAfterLabels() {
        if (_part != Part.Labels)
            return;
        Write("</g>\n<g fill-rule=\"evenodd\" stroke-linecap=\"round\">\n"u8);
        _part = Part.Geometry;
        _masked = false;
        _cellFont = false;
        _fontSize = 0;
    }

    /// <summary>Ends the geometry group, and the mask a masked group needs (only the white base if no clears came).</summary>
    private void CloseGeometry() {
        if (_part == Part.Geometry) {
            if (_masked)
                OpenMask();
            else {
                Write("</g>\n"u8);
                _part = Part.Closed;
            }
        }
        CloseMask();
    }

    private void OpenMask() {
        Write("</g>\n<mask id=\""u8);
        WriteScope();
        Write("-labels\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\""u8);
        Write(_frame.Width);
        Write("\" height=\""u8);
        Write(_frame.Height);
        Write("\">\n<rect width=\"100%\" height=\"100%\" fill=\"#fff\"/>\n"u8);
        _part = Part.Mask;
    }

    private void CloseMask() {
        if (_part != Part.Mask)
            return;
        Write("</mask>\n"u8);
        _part = Part.Closed;
    }

    private void Rectangle(float left, float top, float right, float bottom, float radius) {
        // A negative size is an SVG error; an inverted rectangle (a stroke inset wider than its area) has the same outline.
        if (right < left)
            (left, right) = (right, left);
        if (bottom < top)
            (top, bottom) = (bottom, top);
        Write("<rect x=\""u8);
        Write(left);
        Write("\" y=\""u8);
        Write(top);
        Write("\" width=\""u8);
        Write(right - left);
        Write("\" height=\""u8);
        Write(bottom - top);
        Write('"');
        if (radius > 0) {
            Write(" rx=\""u8);
            Write(radius);
            Write('"');
        }
    }

    private void Ellipse(Vector2 center, Vector2 radii) {
        bool circle = radii.X == radii.Y;
        Write(circle ? "<circle cx=\""u8 : "<ellipse cx=\""u8);
        Write(center.X);
        Write("\" cy=\""u8);
        Write(center.Y);
        if (circle) {
            Write("\" r=\""u8);
            Write(radii.X);
        }
        else {
            Write("\" rx=\""u8);
            Write(radii.X);
            Write("\" ry=\""u8);
            Write(radii.Y);
        }
        Write('"');
    }

    private void Points(ReadOnlySpan<byte> element, scoped ReadOnlySpan<Vector2> points) {
        Write(element);
        Write(" points=\""u8);
        for (int i = 0; i < points.Length; i++) {
            if (i > 0)
                Write(' ');
            Point(points[i]);
        }
        Write('"');
    }

    /// <summary>
    /// Whether an arc of <paramref name="sweep"/> radians comes back to where it starts, as nearly as two written points can
    /// tell: a single arc command between them draws nothing, so a sink writes such a turn in two halves.
    /// </summary>
    private static bool WholeTurn(Vector2 radii, double sweep) => (Math.Tau - Math.Abs(sweep)) * MathF.Max(radii.X, radii.Y) < 0.02;

    /// <summary>
    /// The arc's start point, then an elliptical arc command to its end (clockwise on screen for a positive sweep). A whole
    /// turn is two half turns, the second back to the start: an arc command that ends where it starts is left out by a browser.
    /// </summary>
    private void Arc(Vector2 center, Vector2 radii, double start, double sweep) {
        (double startSine, double startCosine) = Math.SinCos(start);
        Vector2 from = new(center.X + (float)(radii.X * startCosine), center.Y + (float)(radii.Y * startSine));
        Point(from);
        if (WholeTurn(radii, sweep)) {
            ArcTo(radii, false, sweep >= 0, new Vector2(center.X - (float)(radii.X * startCosine), center.Y - (float)(radii.Y * startSine)));
            ArcTo(radii, false, sweep >= 0, from);
            return;
        }
        (double endSine, double endCosine) = Math.SinCos(start + sweep);
        ArcTo(radii, Math.Abs(sweep) > Math.PI, sweep >= 0, new Vector2(center.X + (float)(radii.X * endCosine), center.Y + (float)(radii.Y * endSine)));
    }

    /// <summary>An elliptical arc command to <paramref name="end"/>.</summary>
    private void ArcTo(Vector2 radii, bool large, bool clockwise, Vector2 end) {
        Write(" A"u8);
        Write(radii.X);
        Write(',');
        Write(radii.Y);
        Write(large ? " 0 1 "u8 : " 0 0 "u8);
        Write(clockwise ? '1' : '0');
        Write(' ');
        Point(end);
    }

    private void Point(Vector2 point) {
        // Both numbers at once where they are near ones, as nearly all are: a polygon is mostly this.
        Span<byte> target = Reserve((2 * NearLength) + 1);
        int at = Near(point.X, target);
        if (at > 0) {
            target[at++] = (byte)',';
            int more = Near(point.Y, target[at..]);
            if (more > 0) {
                _used += at + more;
                return;
            }
        }
        Write(point.X);
        Write(',');
        Write(point.Y);
    }

    private void Fill(RgbaColor ink, SvgPaint paint = SvgPaint.Fill) {
        Write(" fill=\""u8);
        Color(ink.Rgb, paint);
        Write('"');
        if (!ink.IsOpaque) {
            Write(" fill-opacity=\""u8);
            Write(ink.Alpha / 255f);
            Write('"');
        }
    }

    /// <summary>
    /// Closes an open line's element; one with animated dashes holds Mermaid 13's <c>&lt;animate&gt;</c> of its
    /// <c>stroke-dashoffset</c> from 900 to 0, linear and forever (shared/src/svg/document.ts animateEdge: SMIL, no script or
    /// keyframes), the distance in the drawing's scale.
    /// </summary>
    private void EndStroked(ReadOnlySpan<byte> tag) {
        if (_animate == 0) {
            Write("/>\n"u8);
            return;
        }
        Write("><animate attributeName=\"stroke-dashoffset\" from=\""u8);
        Write(900 * _interactionScale);
        Write("\" to=\"0\" dur=\""u8);
        Write((float)_animate);
        Write("\" repeatCount=\"indefinite\"/></"u8);
        Write(tag);
        Write(">\n"u8);
        _animate = 0;
    }

    private void Stroke(in GeometryStroke stroke, bool unfilled) {
        _animate = 0;
        if (unfilled)
            Write(" fill=\"none\""u8);
        Write(" stroke=\""u8);
        if (_outlined && _outlineGradient is { } gradient) {
            _outlined = false;
            Write("url(#"u8);
            WriteOutlineId(gradient);
            Write(')');
        }
        else
            Color(stroke.Ink.Rgb, SvgPaint.Stroke);
        Write("\" stroke-width=\""u8);
        Write(stroke.Width);
        Write('"');
        if (!stroke.Ink.IsOpaque) {
            Write(" stroke-opacity=\""u8);
            Write(stroke.Ink.Alpha / 255f);
            Write('"');
        }
        // Miter is SVG's own join.
        if (stroke.Join != StrokeJoin.Miter)
            Write(stroke.Join == StrokeJoin.Round ? " stroke-linejoin=\"round\""u8 : " stroke-linejoin=\"bevel\""u8);
        if (stroke.Dotted) {
            // The lengths and the cap are StrokeDashes', which the painter draws by too.
            StrokeDashes dashes = stroke.Dashes;
            Write(" stroke-dasharray=\""u8);
            if (dashes.List is { } list) {
                for (int i = 0; i < list.Count; i++) {
                    if (i > 0)
                        Write(' ');
                    Write(list[i]);
                }
            }
            else {
                Write(dashes.On);
                Write(' ');
                Write(dashes.Off);
            }
            Write('"');
            if (dashes.Offset != 0) {
                Write(" stroke-dashoffset=\""u8);
                Write(dashes.Offset);
                Write('"');
            }
            // Round is the drawing's own cap.
            _animate = dashes.AnimationSeconds;
            if (dashes.Cap == StrokeCap.Butt)
                Write(" stroke-linecap=\"butt\""u8);
            else if (dashes.Cap == StrokeCap.Square)
                Write(" stroke-linecap=\"square\""u8);
        }
        else if (stroke.Ends is { } ends && ends != StrokeCap.Round)
            Write(ends == StrokeCap.Butt ? " stroke-linecap=\"butt\""u8 : " stroke-linecap=\"square\""u8);
    }

    private void Color(int rgb, SvgPaint paint = SvgPaint.Fill) {
        if (_variables is not null && _variables.TryGet(rgb, paint, out string name, out int number)) {
            Write("var(--mermaid-"u8);
            WriteEscaped(name);
            if (number >= 0)
                Write(number);
            Write(',');
            Hex(rgb);
            Write(')');
            return;
        }
        Hex(rgb);
    }

    private void Hex(int rgb) {
        Span<byte> target = Reserve(7);
        target[0] = (byte)'#';
        for (int i = 0; i < 6; i++) {
            int nibble = (rgb >> (20 - (i * 4))) & 0xf;
            target[i + 1] = (byte)(nibble < 10 ? '0' + nibble : 'a' + nibble - 10);
        }
        _used += 7;
    }

    private void OutlineStop(ReadOnlySpan<byte> start, ReadOnlySpan<byte> variable, RgbaColor ink) {
        Write(start);
        if (_variables is not null) {
            Write("var(--mermaid-"u8);
            Write(variable);
            Write(',');
        }
        Hex(ink.Rgb);
        if (_variables is not null)
            Write(')');
        if (!ink.IsOpaque) {
            Write("\" stop-opacity=\""u8);
            Write(ink.Alpha / 255f);
        }
        Write("\"/>"u8);
    }

    private void WriteOutlineId(Layout.OutlineGradient gradient) {
        WriteScope();
        Write("-outline-"u8);
        WriteHex(Reserve(8), unchecked((uint)((gradient.From.Rgb << 8) | gradient.From.Alpha)));
        _used += 8;
        WriteHex(Reserve(8), unchecked((uint)((gradient.To.Rgb << 8) | gradient.To.Alpha)));
        _used += 8;
    }

    private void WriteGradientId(in GeometryGradient gradient) {
        WriteScope();
        Write("-gradient-"u8);
        Span<byte> target = Reserve(64);
        WriteHex(target[..8], unchecked((uint)BitConverter.SingleToInt32Bits(gradient.Start.X)));
        WriteHex(target[8..16], unchecked((uint)BitConverter.SingleToInt32Bits(gradient.Start.Y)));
        WriteHex(target[16..24], unchecked((uint)BitConverter.SingleToInt32Bits(gradient.End.X)));
        WriteHex(target[24..32], unchecked((uint)BitConverter.SingleToInt32Bits(gradient.End.Y)));
        WriteHex(target[32..40], unchecked((uint)gradient.From.Rgb));
        WriteHex(target[40..48], gradient.From.Alpha);
        WriteHex(target[48..56], unchecked((uint)gradient.To.Rgb));
        WriteHex(target[56..64], gradient.To.Alpha);
        _used += 64;
        Write("-"u8);
        WriteHex(Reserve(8), _gradientSerial);
        _used += 8;
    }

    private static void WriteHex(Span<byte> target, uint value) {
        for (int i = 0; i < 8; i++) {
            int nibble = (int)((value >> (28 - (i * 4))) & 0xf);
            target[i] = (byte)(nibble < 10 ? '0' + nibble : 'a' + nibble - 10);
        }
    }

    /// <summary>The most bytes <see cref="Near"/> writes: a sign, five digits, a point and two.</summary>
    private const int NearLength = 9;

    /// <summary>
    /// Writes a number as <see cref="Write(float)"/> does, where it is zero or under 100,000, as nearly every coordinate is, into
    /// <paramref name="near"/>, which has <see cref="NearLength"/> bytes; how many were written, or 0 for a number that is neither.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Near(float value, Span<byte> near) {
        if (!float.IsFinite(value) || MathF.Abs(value) < 0.005f) {
            near[0] = (byte)'0';
            return 1;
        }
        // A float times 100 is exact in a double (24 bits and 7), so rounding that to a whole number, half to even, gives the
        // two decimals "F2" writes, without its exact-digit generation (Dragon4), which is most of the time of writing a curve.
        double hundredths = Math.Round(Math.Abs((double)value) * 100, MidpointRounding.ToEven);
        if (!(hundredths < 10_000_000))
            return 0;
        uint count = (uint)hundredths, whole = count / 100, cents = count - (whole * 100);
        int at = 0;
        if (value < 0)
            near[at++] = (byte)'-';
        int first = at;
        at += whole < 10 ? 1 : whole < 100 ? 2 : whole < 1000 ? 3 : whole < 10_000 ? 4 : 5;
        for (int digit = at - 1; digit > first; digit--) {
            uint rest = whole / 10;
            near[digit] = (byte)('0' + (whole - (rest * 10)));
            whole = rest;
        }
        near[first] = (byte)('0' + whole);
        if (cents != 0) {
            uint tens = cents / 10, ones = cents - (tens * 10);
            near[at++] = (byte)'.';
            near[at++] = (byte)('0' + tens);
            if (ones != 0)
                near[at++] = (byte)('0' + ones);
        }
        return at;
    }

    /// <summary>A number with at most two decimals, trailing zeros trimmed, culture-invariant.</summary>
    private void Write(float value) {
        int near = Near(value, Reserve(NearLength));
        if (near > 0) {
            _used += near;
            return;
        }
        double hundredths = Math.Round(Math.Abs((double)value) * 100, MidpointRounding.ToEven);
        Span<byte> target = Reserve(48);
        if (hundredths < 1e18) {
            long count = (long)hundredths, whole = count / 100;
            int cents = (int)(count - (whole * 100)), at = 0;
            if (value < 0)
                target[at++] = (byte)'-';
            if (!whole.TryFormat(target[at..], out int digits, default, CultureInfo.InvariantCulture))
                throw new InvalidOperationException("Number formatting failed.");
            at += digits;
            if (cents != 0) {
                target[at++] = (byte)'.';
                target[at++] = (byte)('0' + (cents / 10));
                if (cents % 10 != 0)
                    target[at++] = (byte)('0' + (cents % 10));
            }
            _used += at;
            return;
        }
        if (!value.TryFormat(target, out int written, "F2", CultureInfo.InvariantCulture))
            throw new InvalidOperationException("Number formatting failed.");
        while (target[written - 1] == (byte)'0')
            written--;
        if (target[written - 1] == (byte)'.')
            written--;
        _used += written;
    }

    private void Write(int value) {
        Span<byte> target = Reserve(11);
        if (!value.TryFormat(target, out int written, default, CultureInfo.InvariantCulture))
            throw new InvalidOperationException("Number formatting failed.");
        _used += written;
    }

    private void Write(char ascii) {
        Reserve(1)[0] = (byte)ascii;
        _used++;
    }

    private void Write(scoped ReadOnlySpan<byte> utf8) {
        utf8.CopyTo(Reserve(utf8.Length));
        _used += utf8.Length;
    }

    private void WriteAscii(string ascii) {
        Span<byte> target = Reserve(ascii.Length);
        for (int i = 0; i < ascii.Length; i++)
            target[i] = (byte)ascii[i];
        _used += ascii.Length;
    }

    /// <summary>
    /// Text content or an attribute value: XML-escapes <c>&amp; &lt; &gt; " '</c>, replaces characters XML 1.0 forbids
    /// with U+FFFD, and transcodes the rest to UTF-8 (lone surrogates also become U+FFFD).
    /// </summary>
    private void WriteEscaped(ReadOnlySpan<char> text) {
        // Under a security profile, a text with a BiDi control is written as its policy makes it (isolated or stripped).
        if (_bidi is BidiPolicy.Isolate or BidiPolicy.Strip && text.IndexOfAny(BidiText.Controls) >= 0)
            text = BidiText.Apply(text, _bidi);
        while (!text.IsEmpty) {
            int run = text.IndexOfAny(s_escaped);
            if (run < 0)
                run = text.Length;
            if (run > 0) {
                ReadOnlySpan<char> plain = text[..run];
                while (!plain.IsEmpty) {
                    ReadOnlySpan<char> part = plain.Length > 1024 ? plain[..1024] : plain;
                    if (part.Length == 1024 && char.IsHighSurrogate(part[^1]))
                        part = part[..^1];
                    Utf8.FromUtf16(part, Reserve(part.Length * 3), out int read, out int written);
                    _used += written;
                    plain = plain[read..];
                }
                text = text[run..];
                continue;
            }
            char c = text[0];
            Write(c switch {
                '&' => "&amp;"u8,
                '<' => "&lt;"u8,
                '>' => "&gt;"u8,
                '"' => "&quot;"u8,
                '\'' => "&apos;"u8,
                _ => "�"u8,
            });
            text = text[1..];
        }
    }

    /// <summary>What <see cref="WriteEscaped"/> writes as something else: XML's five, and the characters XML 1.0 forbids.</summary>
    private static readonly SearchValues<char> s_escaped = SearchValues.Create(
        "&<>\"'\uFFFE\uFFFF\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u000B\u000C\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F");

    private Span<byte> Reserve(int length) {
        if (_span.Length - _used < length) {
            Flush();
            _span = _output.GetSpan(Math.Max(length, Chunk));
        }
        return _span[_used..];
    }

    private void Flush() {
        if (_used > 0)
            _output.Advance(_used);
        _used = 0;
        _span = default;
    }
}
