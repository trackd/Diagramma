using System.Numerics;
using System.Text.Unicode;

namespace Diagramma.Imaging.Svg;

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
    /// <summary>The Mermaid source that the document holds; null for none.</summary>
    internal string? Source { get; init; }
    private readonly PixelScene? _interactionScene;
    private readonly bool _relativeLinksOnly;
    private readonly HostList? _hosts;
    private readonly ReferencePolicy _references;
    private readonly float _interactionScale;
    private readonly bool _interactions, _dataAst;
    private readonly BidiPolicy _bidi;
    private readonly SvgThemeVariables? _variables;
    private readonly SvgClassNames? _classes;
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
    /// <summary>Whether the geometry group is still to be written: its first element's paint goes on it.</summary>
    private bool _pending;
    /// <summary>Whether the geometry group is inside the label group, which is still open for the labels after it.</summary>
    private bool _inLabels;
    private SvgRuns<SvgShapePaint> _shapes;
    /// <summary>What the shape being written is painted with, and its dashes when they are more than a pair.</summary>
    private SvgShapePaint _paint;
    private StrokePattern? _dashList;
    private SvgRuns<SvgTextPaint> _texts;
    private GeometryGradient _lastGradient;
    private uint _gradientSerial;
    private OutlineGradient? _outlineGradient;
    private bool _outlined;
    private Base64BufferWriter? _imageWriter;
    private SvgShadow _shadow;
    /// <summary>The seconds of the animated dashes the stroke just written asks for (<see cref="StrokeDashes.AnimationSeconds"/>); 0 for none.</summary>
    private byte _animate;
    /// <summary>The arcs the polygon written next was flattened from (<see cref="Arcs"/>), or none.</summary>
    private ArcRuns _arcs;

    /// <summary>What is open: the geometry group, the label mask, nothing, or the label group, which stays open around geometry that comes between labels.</summary>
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
        _interactions = options.Links != LinkPolicy.None;
        _bidi = options.Bidi;
        _hosts = options.Hosts;
        _references = options.References;
        _dataAst = interactionScene?.ClassNames?.AstIds is not null;
        if (cssScene is not null) {
            _classes = cssScene.ClassNames;
            _variables = SvgThemeVariables.Of(cssScene.Look, _classes?.Palettes ?? SvgPalettes.None);
        }
        if (!string.IsNullOrEmpty(options.IdPrefix)) {
            _rootId = options.IdPrefix;
            if (IsScope(_rootId))
                _scope = _rootId;
            else
                _scopeHash = Fnv1a(_rootId);
        }
        else {
            _scope = DefaultScope;
        }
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
        uint hash = Fnv.Start;
        foreach (char c in text)
            hash = Fnv.Add(hash, c);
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
        BeginGeometry();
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
    /// <see cref="LinkPolicy.RelativeOnly"/> (Mermaid's <c>stricter</c>), its alt text as <c>aria-label</c> and its title as a
    /// <c>&lt;title&gt;</c>; nothing when the URL is refused. The library never fetches it.
    /// </summary>
    internal void DrawLabelImage(PixelLabelImage image, Vector2 min, Vector2 max) {
        if (max.X <= min.X || max.Y <= min.Y || SvgLinks.CheckImage(image.Href, _relativeLinksOnly, _hosts) is not { } href || !SecurityInputs.Allows(_references, href))
            return;
        OpenGeometryAfterLabels();
        BeginGeometry();
        string? target = _interactions && image.Link is { } link ? SvgLinks.Check(link.Url, _relativeLinksOnly, _hosts) : null;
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
        else {
            Write("\"/>"u8);
        }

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
        Write(frame.Width);
        Write("\" height=\""u8);
        Write(frame.Height);
        Write("\" viewBox=\"0 0 "u8);
        Write(frame.Width);
        Write(' ');
        Write(frame.Height);
        // Mermaid writes width="100%" with this max-width. The attributes above keep the size where a page's policy drops the style.
        if (_useMaxWidth) {
            Write("\" style=\"max-width:"u8);
            Write(frame.Width);
            Write("px;width:100%;height:auto"u8);
        }
        Write('"');
        if (_classes is not null) {
            Write(" class=\""u8);
            WriteEscaped(_classes.Root);
            Write('"');
        }
        Write(" role=\"img\">\n"u8);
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
        if (Source is not null) {
            Flush();
            PictureSource.WriteSvg(_output, Source);
        }
        if (frame.Background >= 0) {
            Write("<rect width=\"100%\" height=\"100%\""u8);
            Fill(new RgbaColor(frame.Background));
            Write("/>\n"u8);
        }
        _masked = frame.ClearsToTransparent;
        _pending = true;
        _part = Part.Geometry;
        _shapes.Start(SvgShapePaint.Root);
    }

    /// <summary>Puts the theme's drop shadow on the next shape written, as Mermaid 13's <c>filter</c> attribute.</summary>
    internal void Shadow(SvgShadow shadow) => _shadow = shadow;

    /// <summary>The shapes written from here to <see cref="CloseGroup"/> are faded as one picture.</summary>
    internal void OpenGroup(byte share) {
        OpenGeometryAfterLabels();
        BeginGeometry();
        LeaveShapes();
        Write("<g opacity=\""u8);
        Write(share / 255f);
        Write("\">\n"u8);
    }

    internal void CloseGroup() {
        LeaveShapes();
        Write("</g>\n"u8);
    }

    /// <summary>Forgets a shadow no shape took.</summary>
    internal void NoShadow() => _shadow = SvgShadow.None;

    /// <summary>
    /// The element written next is stroked with the theme's outline gradient: one definition, before the first such element, as
    /// Mermaid 13 writes it (core/src/svg/writer.ts), whose id holds its colors, so SVGs in one page never share an id for two gradients.
    /// </summary>
    internal void OutlineWith(OutlineGradient gradient) {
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
        BeginShape(ink, stroke);
        Rectangle(left, top, right, bottom, radius);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>An ellipse filled and outlined, as one element.</summary>
    internal void FillAndStrokeEllipse(Vector2 center, Vector2 radii, RgbaColor ink, in GeometryStroke stroke) {
        BeginShape(ink, stroke);
        Ellipse(center, radii);
        Paint();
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
        BeginShape(ink, stroke);
        Outline(points);
        Paint();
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
        BeginShape(ink);
        Rectangle(left, top, right, bottom, 0);
        Paint();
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
        BeginShape(ink);
        Outline(points);
        Paint();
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
        BeginShape(new SvgShapePaint { Fill = SvgShapePaint.Own, FillAlpha = 255, Stroke = SvgShapePaint.None });
        Points("<polygon"u8, points);
        Write(" fill=\"url(#"u8);
        WriteGradientId(_lastGradient);
        Write(")\""u8);
        Paint();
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
        BeginShape(ink);
        Ellipse(center, radii);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    public void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) {
        BeginShape(ink);
        Rectangle(left, top, right, bottom, radius);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    public void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) {
        // A whole turn is the ellipse; nearly one, too near for its two ends to be written apart, is as well.
        if (WholeTurn(radii, sweep)) {
            FillEllipse(center, radii, ink);
            return;
        }
        BeginShape(ink);
        Write("<path d=\"M"u8);
        Point(center);
        Write(" L"u8);
        Arc(center, radii, start, sweep);
        Write(" Z\""u8);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>
    /// A part of a ring (<see cref="PixelCommandKind.FillRing"/>) as arc commands, as d3's arc writes Mermaid's pie slices:
    /// the outer arc clockwise, a line in, the inner arc back. Its corners are the ones its flattened outline starts and
    /// ends each arc at, at <paramref name="scale"/>. A whole turn is two circles, each of two half turns, the inner one a hole.
    /// </summary>
    internal void FillRing(Vector2 center, float inner, float outer, double start, double end, float scale, RgbaColor ink) {
        BeginShape(ink);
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
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    /// <summary>A circular arc command to <paramref name="end"/>.</summary>
    private void RingArc(float radius, bool large, bool clockwise, Vector2 end) => ArcTo(new(radius), large, clockwise, end);

    public void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) {
        // A level line has no box for the gradient to run across, and would not be drawn: its end is lifted a hair, as Mermaid 13 lifts it.
        float end = _outlined && start.Y == finish.Y ? finish.Y + 0.01f : finish.Y;
        BeginShape(stroke, SvgShapePaint.Any);
        Write("<line x1=\""u8);
        Write(start.X);
        Write("\" y1=\""u8);
        Write(start.Y);
        Write("\" x2=\""u8);
        Write(finish.X);
        Write("\" y2=\""u8);
        Write(end);
        Write('"');
        Paint();
        Filter();
        EndStroked("line"u8);
    }

    public void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) {
        if (points.Length < 2) {
            _arcs = default;
            return;
        }
        BeginShape(stroke);
        if (closed)
            Outline(points);
        else
            Points("<polyline"u8, points);
        Paint();
        Filter();
        if (closed)
            Write("/>\n"u8);
        else
            EndStroked("polyline"u8);
    }

    public void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) {
        if (points.Length < 4)
            return;
        BeginShape(stroke);
        Write("<path d=\"M"u8);
        Point(points[0]);
        Write(" C"u8);
        for (int i = 1; i < points.Length; i++) {
            if (i > 1)
                Write(' ');
            Point(points[i]);
        }
        Write('"');
        Paint();
        Filter();
        EndStroked("path"u8);
    }

    public void DrawLabel(in GeometryLabel label) {
        if (string.IsNullOrEmpty(label.Value))
            return;
        string? href = label.Link is { } link ? SvgLinks.Check(link.Url, _relativeLinksOnly, _hosts) : null;
        bool anchored = href is not null && _interactions;
        bool bold = (label.Decoration & LabelDecoration.Bold) != 0;
        SvgTextPaint need = new() {
            Family = string.IsNullOrEmpty(label.FontFamily) ? _fontFamily : label.FontFamily,
            Size = label.FontSize,
            Spacing = label.LetterSpacing,
            Fill = label.Color.Rgb,
            Alpha = label.Color.Alpha,
            Anchor = label.Anchor,
            Italic = (label.Decoration & LabelDecoration.Italic) != 0,
            // The author's weight names text in the face it is drawn in; a word bold on its own, or a row that is regular, keeps that.
            Weight = label.Weight != 0 && bold == (label.Weight >= 600) ? label.Weight : bold ? SvgTextPaint.Bold : (ushort)0,
        };
        BeginText(need, anchored);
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
        // A page's own rule for links comes between a group and the text in one, so that text says all itself.
        Paint(need, anchored ? SvgTextPaint.Whole(need, _texts.Current) : _texts.Current);
        if (label.Value.StartsWith(' ') || label.Value.EndsWith(' ') || label.Value.Contains("  ", StringComparison.Ordinal))
            Write(" xml:space=\"preserve\""u8);
        Lines(href is null ? label.Decoration : label.Decoration | LabelDecoration.Underline);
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
        BeginShape(stroke);
        Ellipse(center, radii);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    public void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) {
        BeginShape(stroke);
        Rectangle(left, top, right, bottom, radius);
        Paint();
        Filter();
        Write("/>\n"u8);
    }

    public void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) {
        BeginShape(stroke);
        Write("<path d=\"M"u8);
        Arc(center, radii, start, sweep);
        Write('"');
        Paint();
        Filter();
        EndStroked("path"u8);
    }

    public void ClearRectangle(float left, float top, float right, float bottom, int background) {
        if (right <= left || bottom <= top)
            return;
        if (background >= 0) {
            CloseMask();
            if (_part == Part.Geometry) {
                BeginShape(new RgbaColor(background));
                Rectangle(left, top, right, bottom, 0);
                Paint();
            }
            else {
                Rectangle(left, top, right, bottom, 0);
                Fill(new RgbaColor(background));
            }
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
        SvgTextPaint need = new() {
            Family = _fontFamily,
            Size = FontSize(text.CellWidth, text.CellHeight),
            Fill = text.Color,
            Alpha = 255,
            Weight = (text.Decoration & LabelDecoration.Bold) != 0 ? SvgTextPaint.Bold : (ushort)0,
            Italic = (text.Decoration & LabelDecoration.Italic) != 0,
        };
        BeginText(need, false);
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
        // XML collapses runs of spaces unless told not to; most labels have none, so only those that do say so.
        if (text.Value.StartsWith(' ') || text.Value.EndsWith(' ') || text.Value.Contains("  ", StringComparison.Ordinal) || text.Value.Contains('	'))
            Write(" xml:space=\"preserve\""u8);
        Paint(need, _texts.Current);
        Lines(text.Decoration);
        Write('>');
        WriteEscaped(text.Value);
        Write("</text>\n"u8);
    }

    /// <summary>Opens the label group, or ends and opens the groups in it that a text painted so asks for; a text in a link is not counted.</summary>
    private void BeginText(in SvgTextPaint need, bool anchored) {
        if (_part != Part.Labels)
            CloseGeometry();
        if (_part != Part.Labels) {
            Write("<g dominant-baseline=\"central\""u8);
            var first = SvgTextPaint.First(need);
            Paint(first, SvgTextPaint.Root);
            Write(">\n"u8);
            _part = Part.Labels;
            _texts.Start(first);
            return;
        }
        SvgRunStep step = anchored ? SvgRunStep.Stay : _texts.Next(need);
        if (step == SvgRunStep.Stay)
            return;
        if (step != SvgRunStep.Open)
            Write("</g>\n"u8);
        if (step == SvgRunStep.Close)
            return;
        Write("<g"u8);
        Paint(_texts.Current, _texts.Outer);
        Write(">\n"u8);
    }

    private void Paint(in SvgTextPaint need, in SvgTextPaint has) {
        if (need.Anchor != has.Anchor) {
            Write(need.Anchor switch {
                GeometryAnchor.Middle => " text-anchor=\"middle\""u8,
                GeometryAnchor.End => " text-anchor=\"end\""u8,
                _ => " text-anchor=\"start\""u8,
            });
        }

        if ((object?)need.Family != has.Family && need.Family != has.Family) {
            Write(" font-family=\""u8);
            WriteEscaped(need.Family);
            Write('"');
        }
        if (need.Size != has.Size) {
            Write(" font-size=\""u8);
            Write(need.Size);
            Write('"');
        }
        if (need.Spacing != has.Spacing) {
            Write(" letter-spacing=\""u8);
            Write(need.Spacing);
            Write('"');
        }
        if (need.Fill != has.Fill) {
            Write(" fill=\""u8);
            Color(need.Fill, SvgPaint.Text);
            Write('"');
        }
        if (need.Alpha != has.Alpha) {
            Write(" fill-opacity=\""u8);
            Write(need.Alpha / 255f);
            Write('"');
        }
        if (need.Weight != has.Weight) {
            if (need.Weight > SvgTextPaint.Bold) {
                Write(" font-weight=\""u8);
                Write(need.Weight);
                Write('"');
            }
            else {
                Write(need.Weight == SvgTextPaint.Bold ? " font-weight=\"bold\""u8 : " font-weight=\"normal\""u8);
            }
        }
        if (need.Italic != has.Italic)
            Write(need.Italic ? " font-style=\"italic\""u8 : " font-style=\"normal\""u8);
    }

    private void EndLabels() {
        Write(_texts.Leave() ? "</g>\n</g>\n"u8 : "</g>\n"u8);
        _part = Part.Closed;
    }

    /// <summary>The lines through or by a text, which do not inherit.</summary>
    private void Lines(LabelDecoration decoration) {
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
            EndLabels();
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
                if (part.Kind == ScenePartKind.Group || (part.Link is null && part.Tooltip is null))
                    continue;
                links ??= new string?[scene.Parts.Count];
                if (part.Link is { } link)
                    links[index] = SvgLinks.Check(link.Url, _relativeLinksOnly, _hosts);
                _hasInteractions |= links[index] is not null || part.Tooltip is not null;
            }
        }
        // Without links or tooltips the regions are written only to carry data-ast or the kept class names.
        bool classes = _classes is { HasParts: true };
        if (!_hasInteractions && !((_dataAst || classes) && scene.PartAreas.Length > 0))
            return;
        Write("<g data-interactions=\"true\" transform=\"scale("u8);
        Write(_interactionScale);
        // What nearly every region is painted with; one in a link says it itself, for a page may style its links.
        Write(classes ? ")\">\n"u8 : ")\" fill=\"transparent\" stroke=\"none\" pointer-events=\"all\">\n"u8);
        string?[]? ids = scene.ClassNames?.AstIds;
        foreach (ref readonly SceneArea area in scene.PartAreas) {
            ScenePart part = scene.Parts[area.Part];
            string? href = links?[area.Part];
            string? tooltip = part.Kind == ScenePartKind.Group || !_hasInteractions ? null : part.Tooltip;
            bool anchor = href is not null;
            Write(anchor ? "<a"u8 : "<g"u8);
            // A line has no id, and [data-id] is to find what has one.
            if (part.Id.Length > 0) {
                Write(" data-id=\""u8);
                WriteEscaped(part.Id);
                Write('"');
            }
            Write(" data-part=\""u8);
            Write(area.Part);
            Write('"');
            if (ids?[area.Part] is { } ast) {
                Write(" data-ast=\""u8);
                // A line break or tab would be read back as a blank.
                for (ReadOnlySpan<char> rest = ast; !rest.IsEmpty;) {
                    int at = rest.IndexOfAny('\n', '\r', '\t');
                    WriteEscaped(at < 0 ? rest : rest[..at]);
                    if (at < 0)
                        break;
                    Write(rest[at] switch { '\n' => "&#10;"u8, '\r' => "&#13;"u8, _ => "&#9;"u8 });
                    rest = rest[(at + 1)..];
                }
                Write('"');
            }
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
            if (classes) {
                Write(area.Line
                    ? " fill=\"none\" style=\"fill:none;stroke:transparent;stroke-width:12px\" pointer-events=\"stroke\"/>"u8
                    : " fill=\"none\" style=\"fill:transparent;stroke:none\" pointer-events=\"all\"/>"u8);
            }
            else {
                Write(area.Line
                    ? " fill=\"none\" stroke=\"transparent\" stroke-width=\"12\" pointer-events=\"stroke\"/>"u8
                    : anchor ? " fill=\"transparent\" stroke=\"none\" pointer-events=\"all\"/>"u8 : "/>"u8);
            }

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

    private void OpenGeometryAfterLabels() {
        if (_part != Part.Labels)
            return;
        _part = Part.Geometry;
        _pending = _inLabels = true;
        _masked = false;
    }

    /// <summary>Ends the geometry group, and the mask a masked group needs (only the white base if no clears came).</summary>
    private void CloseGeometry() {
        if (_part == Part.Geometry) {
            if (_masked) {
                OpenMask();
            }
            else {
                if (!_pending) {
                    LeaveShapes();
                    Write("</g>\n"u8);
                }
                _part = _inLabels ? Part.Labels : Part.Closed;
                _inLabels = false;
                _shapes.Start(SvgShapePaint.Root);
            }
        }
        CloseMask();
    }

    private void OpenMask() {
        BeginGeometry();
        LeaveShapes();
        _shapes.Start(SvgShapePaint.Root);
        Write("</g>\n<mask id=\""u8);
        WriteMaskId();
        Write("\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\""u8);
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

    /// <summary>The fill of an element outside the runs: the background, and a cell's in the label group.</summary>
    private void Fill(RgbaColor ink) {
        Write(" fill=\""u8);
        Color(ink.Rgb);
        Write('"');
        if (ink.Alpha != (_part == Part.Labels ? _texts.Current.Alpha : 255)) {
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

    /// <summary>
    /// Before an element filled with <paramref name="ink"/>: ends and opens the groups its paint asks for. <see cref="Paint()"/>
    /// then writes, after its geometry, what it does not inherit.
    /// </summary>
    private void BeginShape(RgbaColor ink) => BeginShape(new SvgShapePaint { Fill = ink.Rgb, FillAlpha = ink.Alpha, Stroke = SvgShapePaint.None });

    private void BeginShape(RgbaColor ink, in GeometryStroke stroke) => BeginShape(stroke, ink.Rgb, ink.Alpha);

    private void BeginShape(in GeometryStroke stroke, int fill = SvgShapePaint.None, byte fillAlpha = 255) {
        _animate = 0;
        SvgShapePaint need = new() {
            Fill = fill,
            FillAlpha = fillAlpha,
            Stroke = _outlined && _outlineGradient is not null ? SvgShapePaint.Outline : stroke.Ink.Rgb,
            StrokeAlpha = stroke.Ink.Alpha,
            Width = stroke.Width,
            Join = stroke.Join,
            DashOn = SvgShapePaint.Solid,
            Cap = stroke.Ends ?? StrokeCap.Round,
        };
        if (need.Stroke == SvgShapePaint.Outline)
            _outlined = false;
        if (stroke.Dotted) {
            // The lengths and the cap are StrokeDashes', which the painter draws by too.
            StrokeDashes dashes = stroke.Dashes;
            _dashList = dashes.List;
            _animate = dashes.AnimationSeconds;
            (need.DashOn, need.DashOff) = _dashList is null ? (dashes.On, dashes.Off) : (SvgShapePaint.OwnDashes, 0);
            need.DashOffset = dashes.Offset;
            need.Cap = dashes.Cap;
        }
        BeginShape(need);
    }

    private void BeginShape(in SvgShapePaint need) {
        OpenGeometryAfterLabels();
        _paint = need;
        // The erased cells' mask and what comes after it are outside the groups.
        if (_part != Part.Geometry)
            return;
        if (_pending) {
            BeginGeometry(SvgShapePaint.First(need, Around));
            return;
        }
        SvgRunStep step = _shapes.Next(need);
        if (step == SvgRunStep.Stay)
            return;
        if (step != SvgRunStep.Open)
            Write("</g>\n"u8);
        if (step == SvgRunStep.Close)
            return;
        Write("<g"u8);
        Paint(_shapes.Current, _shapes.Outer);
        Write(">\n"u8);
    }

    /// <summary>What the element being written is painted with and does not inherit.</summary>
    private void Paint() => Paint(_paint, _shapes.Current);

    private void Paint(in SvgShapePaint need, in SvgShapePaint has) {
        if (need.Fill != has.Fill && need.Fill is not (SvgShapePaint.Own or SvgShapePaint.Any or SvgShapePaint.Unsaid)) {
            Write(" fill=\""u8);
            PaintColor(need.Fill, SvgPaint.Fill);
        }
        if (need.FillAlpha != has.FillAlpha && need.Fill is not (SvgShapePaint.None or SvgShapePaint.Any)) {
            Write(" fill-opacity=\""u8);
            Write(need.FillAlpha / 255f);
            Write('"');
        }
        if (need.Stroke != has.Stroke) {
            Write(" stroke=\""u8);
            PaintColor(need.Stroke, SvgPaint.Stroke);
        }
        if (need.Stroke == SvgShapePaint.None)
            return;
        if (need.Width != has.Width) {
            Write(" stroke-width=\""u8);
            Write(need.Width);
            Write('"');
        }
        if (need.StrokeAlpha != has.StrokeAlpha) {
            Write(" stroke-opacity=\""u8);
            Write(need.StrokeAlpha / 255f);
            Write('"');
        }
        if (need.Join != has.Join) {
            Write(need.Join switch {
                StrokeJoin.Round => " stroke-linejoin=\"round\""u8,
                StrokeJoin.Bevel => " stroke-linejoin=\"bevel\""u8,
                _ => " stroke-linejoin=\"miter\""u8,
            });
        }

        if (need.DashOn != has.DashOn || need.DashOff != has.DashOff)
            Dashes(need);
        if (need.DashOffset != has.DashOffset && need.DashOn != SvgShapePaint.Solid) {
            Write(" stroke-dashoffset=\""u8);
            Write(need.DashOffset);
            Write('"');
        }
        if (need.Cap != has.Cap) {
            Write(need.Cap switch {
                StrokeCap.Butt => " stroke-linecap=\"butt\""u8,
                StrokeCap.Square => " stroke-linecap=\"square\""u8,
                _ => " stroke-linecap=\"round\""u8,
            });
        }
    }

    private void Dashes(in SvgShapePaint need) {
        Write(" stroke-dasharray=\""u8);
        if (need.DashOn == SvgShapePaint.Solid) {
            Write("none"u8);
        }
        else if (need.DashOn == SvgShapePaint.OwnDashes && _dashList is { } list) {
            for (int i = 0; i < list.Count; i++) {
                if (i > 0)
                    Write(' ');
                Write(list[i]);
            }
        }
        else {
            Write(need.DashOn);
            Write(' ');
            Write(need.DashOff);
        }
        Write('"');
    }

    private void PaintColor(int color, SvgPaint paint) {
        if (color == SvgShapePaint.None) {
            Write("none"u8);
        }
        else if (color == SvgShapePaint.Outline) {
            Write("url(#"u8);
            WriteOutlineId(_outlineGradient!);
            Write(')');
        }
        else {
            Color(color, paint);
        }

        Write('"');
    }

    /// <summary>Writes the geometry group's start where it is still to come, for a content without a paint.</summary>
    private void BeginGeometry() {
        if (_pending && _part == Part.Geometry)
            BeginGeometry(Around);
    }

    /// <summary>What the geometry group inherits: in the label group no fill a shape could go by, but its labels' opacity.</summary>
    private readonly SvgShapePaint Around => _inLabels ? SvgShapePaint.Root with { FillAlpha = _texts.Current.Alpha } : SvgShapePaint.Root;

    private void BeginGeometry(in SvgShapePaint paint) {
        _pending = false;
        Write("<g"u8);
        if (_masked) {
            Write(" mask=\"url(#"u8);
            WriteMaskId();
            Write(")\""u8);
        }
        // Round is the drawing's own cap.
        Write(" fill-rule=\"evenodd\" stroke-linecap=\"round\""u8);
        Paint(paint, Around);
        Write(">\n"u8);
        _shapes.Start(paint);
    }

    private void LeaveShapes() {
        if (_shapes.Leave())
            Write("</g>\n"u8);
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

    /// <summary>As a gradient's, the mask's id says what is in it, so that SVGs in one page share it only for the same.</summary>
    private void WriteMaskId() {
        WriteScope();
        Write("-labels-"u8);
        WriteHex(Reserve(8), _frame.ClearedKey);
        _used += 8;
    }

    private void WriteOutlineId(OutlineGradient gradient) {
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
