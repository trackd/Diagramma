using System.Numerics;

namespace Diagramma.Rendering;

/// <summary>
/// A diagram arranged for pixel outputs, from <c>MermaidDiagram.Arrange</c>: ready to be drawn as
/// SVG, PNG or a terminal image. Drawing changes nothing in it and lays nothing out again, so keep it to draw it in another size or other
/// colors. For a drawing in text, use a <see cref="TextScene"/>.
/// </summary>
/// <remarks>
/// Any number of threads may draw a scene and ask it things at the same time, each with a renderer or raster of its own. Only
/// <see cref="MarkPart"/> and <see cref="MarkAt"/> change it: call them while no other thread uses the scene.
/// </remarks>
public sealed partial class PixelScene {
    /// <summary>Recorded colors resolved when drawn: the foreground, and whatever is behind the drawing.</summary>
    internal const int Foreground = -1, Backdrop = -2;
    /// <summary>
    /// A line one pixel wide, as a recorded stroke width: sinks widen every stroke by <see cref="RasterOptions.LineWidth"/>, 1.25 by
    /// default. <see cref="SceneStyle.LineWidth"/> applies it to a style's.
    /// </summary>
    internal const float LinePixel = 0.8f;
    /// <summary>
    /// The stroke colors of a theme with an <see cref="OutlineGradient"/>: the gradient, across the stroke's own box, and the plain
    /// color beside it. A fill in either takes the plain color. No author's color is one of these (<see cref="TextColor.Paint"/>).
    /// </summary>
    internal const int GradientOutline = -3, PlainOutline = -4;
    /// <summary>The points <see cref="Draw{TSink}"/> keeps on the stack: a <see cref="PointBuffer"/>.</summary>
    private const int StackPoints = PixelShapes.MaxPoints;
    private PixelCommand[] _commands;
    private Vector2[] _points;
    private GeometryLabel[] _labels;
    private GeometryImage[]? _images;
    private int _imageCount;
    // The images labels show (ImageLabels): an SVG sink writes their URLs, any other draws the host's pixels for them.
    private PixelLabelImage[]? _labelImages;
    private int _count, _labelCount;
    private float _width, _height;
    private bool _hasBackdrop;
    // Whether the arrays are ones a builder lent (Set with adopt).
    private bool _adopted;
    // Which of them the pool gets back when the scene is given up (Once).
    private bool _pooledCommands, _pooledPoints, _pooledLabels, _pooledAreas;
    // What a chart draws at a place of its own among the commands, and can draw again without them.
    private PixelCommand[] _marks = [];
    private Vector2[] _markPoints = [];
    // The lengths of the patterns a pair cannot hold (PixelCommand.DashList), the commands' and the marks'.
    private float[] _dashes = [], _markDashes = [];
    private int _markCount, _marksAt;

    internal PixelScene(TextScene cells) : this([], [], [], 0, 0) {
        Cells = cells;
    }

    internal PixelScene(PixelCommand[] commands, Vector2[] points, GeometryLabel[] labels, float width, float height) {
        _commands = commands;
        _points = points;
        _labels = labels;
        (_count, _labelCount) = (commands.Length, labels.Length);
        _width = width;
        _height = height;
        _hasBackdrop = Array.Exists(commands, static command => IsBackdrop(command));
    }

    /// <summary>Draws something else from now on, in the same arrays where it fits in them.</summary>
    internal void Set(RecordBuffer<PixelCommand> commands, RecordBuffer<Vector2> points, RecordBuffer<GeometryLabel> labels, float width, float height, int marksAt, bool adopt = false, RecordBuffer<float>? dashes = null) {
        // Few scenes have a pattern of more than a dash and a gap; theirs are copied, never lent.
        if (dashes is { Count: > 0 })
            Copy(dashes, ref _dashes);
        if (adopt) {
            // A new scene keeps what the builder recorded, the arrays themselves (see RecordBuffer.Lend).
            (_commands, _points, _labels, _labelCount, _adopted) = (commands.Lend(out _pooledCommands), points.Lend(out _pooledPoints), labels.Lend(out _pooledLabels), labels.Count, true);
        }
        else {
            // Arrays a builder lent are never written: another scene may have been built from them too.
            if (_adopted)
                (_commands, _points, _labels, _labelCount, _adopted) = ([], [], [], 0, false);
            Copy(commands, ref _commands);
            Copy(points, ref _points);
            Copy(labels, ref _labels);
        }
        if (_labelCount > labels.Count)
            Array.Clear(_labels, labels.Count, _labelCount - labels.Count);
        (_count, _labelCount, _width, _height) = (commands.Count, labels.Count, width, height);
        _hasBackdrop = false;
        // Marks have no place among text, which comes last.
        int text = _count;
        for (int i = _count - 1; i >= 0; i--) {
            _hasBackdrop |= IsBackdrop(_commands[i]);
            if (_commands[i].Kind == PixelCommandKind.Label)
                text = i;
        }
        _marksAt = marksAt < 0 ? text : marksAt;
    }

    internal void SetMarks(RecordBuffer<PixelCommand> commands, RecordBuffer<Vector2> points, RecordBuffer<float> dashes) {
        Copy(commands, ref _marks);
        Copy(points, ref _markPoints);
        if (dashes.Count > 0)
            Copy(dashes, ref _markDashes);
        _markCount = commands.Count;
    }

    internal void SetImages(List<GeometryImage>? images) {
        int count = images?.Count ?? 0;
        if (count > 0) {
            GeometryImage[] storage = _images ?? [];
            Copy(images!, ref storage);
            _images = storage;
        }
        if (_imageCount > count)
            Array.Clear(_images!, count, _imageCount - count);
        _imageCount = count;
    }

    internal void SetLabelImages(List<PixelLabelImage>? images) =>
        _labelImages = images is { Count: > 0 } ? [.. images] : null;

    private static void Copy<T>(RecordBuffer<T> from, ref T[] to) {
        if (to.Length < from.Count)
            to = new T[Math.Max(from.Count, to.Length + (to.Length / 2))];
        from.Span.CopyTo(to);
    }

    private static void Copy<T>(List<T> from, ref T[] to) {
        if (to.Length < from.Count)
            to = new T[Math.Max(from.Count, to.Length + (to.Length / 2))];
        from.CopyTo(to);
    }

    /// <summary>A scene that is drawn once and then given up: the pool gets its arrays back.</summary>
    internal readonly struct Once(PixelScene scene) : IDisposable {
        internal PixelScene Scene => scene;

        public void Dispose() => scene.GiveBack();
    }

    private void GiveBack() {
        if (_pooledCommands)
            RecordBuffer<PixelCommand>.GiveBack(ref _commands, _count);
        if (_pooledPoints)
            RecordBuffer<Vector2>.GiveBack(ref _points, 0);
        if (_pooledLabels)
            RecordBuffer<GeometryLabel>.GiveBack(ref _labels, _labelCount);
        if (_pooledAreas)
            RecordBuffer<SceneArea>.GiveBack(ref _areas, _areaCount);
        _pooledCommands = _pooledPoints = _pooledLabels = _pooledAreas = false;
        (_count, _labelCount, _areaCount) = (0, 0, 0);
    }

    /// <summary>The cell scene this draws, when the diagram was not laid out in pixels; null when it was.</summary>
    public TextScene? Cells { get; }
    /// <summary>The accessible title or the caption, if any, without the control characters that a terminal obeys.</summary>
    public string? AccessibleTitle => ControlText.Accessible(AuthoredTitle);
    /// <summary>The accessible description, if any, without the control characters that a terminal obeys.</summary>
    public string? AccessibleDescription => ControlText.Accessible(AuthoredDescription);
    /// <summary>The title as the source has it, for SVG, which keeps every character that XML may hold, as Mermaid 13 does.</summary>
    internal string? AuthoredTitle { get; set; }
    /// <summary>The description as the source has it, for SVG.</summary>
    internal string? AuthoredDescription { get; init; }
    /// <summary>The Mermaid source, for a file to hold; null unless <see cref="PixelLayoutOptions.IncludeSource"/> asks for it.</summary>
    internal string? Source { get; set; }

    /// <summary>Whether SVG output scales to its container up to the diagram's intrinsic width; null uses the encoder's default.</summary>
    public bool? UseMaxWidth { get; internal init; }

    /// <summary>The chart this is a drawing of, for hovering; null for other diagrams.</summary>
    internal Charts.ChartView? Chart { get; set; }
    /// <summary>The heading a chart draws: its own title, else the front matter's; null when none is drawn.</summary>
    public string? Heading { get; internal set; }
    /// <summary>The theme it was drawn with, which decides the background and text color; null for the host's colors (<see cref="DiagramTheme.Terminal"/>).</summary>
    public DiagramTheme? Theme => _hostTheme ??= Look is { } look ? look.Painted() with { } : null;
    private DiagramTheme? _hostTheme;
    /// <summary><see cref="Theme"/> with its colors that paint nothing.</summary>
    internal DiagramTheme? Look {
        get;
        set {
            field = value;
            _hostTheme = null;
        }
    }
    /// <summary>Mermaid 13's class names for the diagram's type, which <see cref="SvgOptions.CssVariables"/> writes.</summary>
    internal SvgClassNames? ClassNames { get; set; }

    /// <summary>Whether the theme's page is left out, so that what is behind the image shows.</summary>
    internal bool IsPageless { get; set; }

    /// <summary>The options with the theme's colors in place of the host's. Without its page the theme's color is still what soft edges blend onto.</summary>
    internal RasterSettings Themed(in RasterSettings options) {
        if (Look is null)
            return options;
        int page = RgbaColor.Painted(Look.Background.Rgb);
        return options with { Background = IsPageless ? -1 : page, Matte = options.Matte >= 0 ? options.Matte : page, Foreground = RgbaColor.Painted(Look.Text.Rgb) };
    }

    /// <summary>The most pixels a raster holds: 16 megapixels. A larger one is not drawn.</summary>
    public static long MaxRasterPixels => 16_777_216;

    /// <summary>
    /// Whether the scene can be drawn as pixels with <paramref name="options"/>, and how large the image is. It never throws, so ask it before you
    /// draw a diagram from text that you don't trust: a few settings in a diagram can ask for an enormous picture.
    /// </summary>
    /// <remarks>
    /// It is false when the image has more pixels than <see cref="MaxRasterPixels"/>, or when shapes such as very wide lines would paint over it too many
    /// times. <see cref="Rasterize"/> and <see cref="ImageRenderer.RenderPng(PixelScene, ImageOptions?, CancellationToken)"/> throw then, and
    /// <see cref="ImageRenderer.TryRenderPng(PixelScene, out byte[], ImageOptions?, CancellationToken)"/> returns false.
    /// </remarks>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="options">How the scene becomes pixels; the defaults when null.</param>
    public bool CanRasterize(out int width, out int height, RasterOptions? options = null) => CanRasterize((RasterSettings)options, out width, out height);

    internal bool CanRasterize(in RasterSettings options, out int width, out int height) {
        if (Cells is null && !(float.IsFinite(_width) && float.IsFinite(_height))) {
            (width, height) = (0, 0);
            return false;
        }
        double w = Cells is null ? Math.Max(1, Math.Ceiling((double)(_width * options.Scale))) : (double)Cells.Width * options.PixelCellWidth;
        double h = Cells is null ? Math.Max(1, Math.Ceiling((double)(_height * options.Scale))) : (double)Cells.Height * options.PixelCellHeight;
        if (!(w * h <= SecurityProfile.RasterCap(Security))) {
            (width, height) = (0, 0);
            return false;
        }
        (width, height) = ((int)w, (int)h);
        if (PaintsTooMuch(options, width, height)) {
            (width, height) = (0, 0);
            return false;
        }
        return true;
    }

    /// <summary>
    /// The most painting a drawing may ask for, in filled pixels, where a pixel under several shapes counts for each: about two seconds.
    /// A source may ask for lines a thousand pixels wide, and hundreds of those paint the whole image hundreds of times. Boxes nested as
    /// deep as the largest image holds need a third of it.
    /// </summary>
    internal const long MaxPaintWork = 1L << 32;

    // What a pixel takes in filled ones, as measured: a line's distance is worked out, a dash looked up among each of its pattern's lengths, more
    // often in a wide line, whose runs reach over each other at bends, and a group is copied out and blended back.
    private const int LineWork = 6, DashWork = 8, WideDashWork = 24, GroupWork = 24;

    private bool PaintsTooMuch(in RasterSettings options, int width, int height) => Cells is null
        // Most drawings have too few shapes for that, whatever their size.
        && (double)WideDashWork * (2 + _dashes.Length + _markDashes.Length) * (_count + _markCount) * width * height > MaxPaintWork && PaintWork(options, width, height) > MaxPaintWork;

    /// <summary>A hash of the boxes that <see cref="Erase"/> clears (<see cref="GeometryFrame.ClearedKey"/>).</summary>
    private uint ClearedKey(int width, int height, float scale) {
        uint key = Fnv.Add(Fnv.Add(Fnv.Add(Fnv.Start, (uint)width), (uint)height), BitConverter.SingleToUInt32Bits(scale));
        foreach (ref readonly PixelCommand command in _commands.AsSpan(0, _count)) {
            if (!IsBackdrop(command))
                continue;
            key = Fnv.Add(Fnv.Add(key, BitConverter.SingleToUInt32Bits(command.A.X)), BitConverter.SingleToUInt32Bits(command.A.Y));
            key = Fnv.Add(Fnv.Add(key, BitConverter.SingleToUInt32Bits(command.B.X)), BitConverter.SingleToUInt32Bits(command.B.Y));
        }
        return key;
    }

    private void ThrowIfPaintsTooMuch(in RasterSettings options, int width, int height) {
        if (PaintsTooMuch(options, width, height))
            throw MermaidException.TooLarge("The diagram paints too many pixels: its lines are too wide, or too many large shapes lie over each other.");
    }

    /// <summary>What painting the shapes and lines takes at most, inside the image, in filled pixels. Labels are not counted.</summary>
    internal double PaintWork(in RasterSettings options, int width, int height) {
        float line = Themed(options).LineWidth * options.Scale;
        return Work(_commands.AsSpan(0, _count), _points, options.Scale, line, new(width, height))
            + Work(_marks.AsSpan(0, _markCount), _markPoints, options.Scale, line, new(width, height));
    }

    private static double Work(ReadOnlySpan<PixelCommand> commands, Vector2[] points, float scale, float line, Vector2 size) {
        double work = 0;
        foreach (ref readonly PixelCommand command in commands) {
            if (!Extent(command, points, out Vector2 min, out Vector2 max))
                continue;
            bool group = command.Kind == PixelCommandKind.GroupStart;
            float wide = group ? 0 : command.Width * line;
            Vector2 reach = new(wide > 0 ? (wide / 2) + 1 : 0);
            var box = Vector2.Max(Vector2.Min((max * scale) + reach, size) - Vector2.Max((min * scale) - reach, Vector2.Zero), Vector2.Zero);
            double area = (double)box.X * box.Y;
            // A narrow line paints far less than its box.
            if (wide > 0)
                area = Math.Min(area, ((Length(command, points, max - min) * (double)scale) + wide) * (wide + 2));
            // So does a slanted band, as those of a sankey diagram: what is in its outline, and the pixels under that.
            else if (command.Kind is PixelCommandKind.FillPolygon or PixelCommandKind.FillGradientPolygon)
                area = Math.Min(area, (Inside(points.AsSpan(command.First, command.Count)) * scale * scale) + (2.0 * Length(command, points, default) * scale));
            work += area * (group ? GroupWork : wide <= 0 ? 1 : !command.Dotted ? LineWork
                : (wide < PixelPainter.ThickWidth ? DashWork : WideDashWork) * (command.DashList is { } list ? list.Count : 2));
        }
        return work;
    }

    /// <summary>
    /// The area an outline fills at most, also where it crosses itself: that of a strip of triangles to and fro between its two halves, which
    /// has every point inside it in one of them or more. It is the area itself for a convex shape and for a band.
    /// </summary>
    internal static double Inside(ReadOnlySpan<Vector2> outline) {
        double twice = 0;
        for (int first = 0, last = outline.Length - 1; first + 1 < last;) {
            Vector2 a = outline[first], b = outline[last];
            twice += Twice(a, b, outline[++first]);
            if (first + 1 < last)
                twice += Twice(outline[first], b, outline[--last]);
        }
        return twice / 2;

        static double Twice(Vector2 a, Vector2 b, Vector2 c) {
            return Math.Abs((((double)b.X - a.X) * ((double)c.Y - a.Y)) - (((double)c.X - a.X) * ((double)b.Y - a.Y)));
        }
    }

    /// <summary>How long a stroke or an outline is at most, at scale 1: a curve is no longer than the lines between its control points.</summary>
    private static float Length(in PixelCommand command, Vector2[] points, Vector2 box) {
        if (command.Kind == PixelCommandKind.StrokeLine)
            return box.Length();
        if (!command.HasPoints)
            return 2 * (box.X + box.Y);
        ReadOnlySpan<Vector2> path = points.AsSpan(command.First, command.Count);
        float length = command.Kind is PixelCommandKind.StrokePolygon or PixelCommandKind.FillPolygon or PixelCommandKind.FillGradientPolygon ? Vector2.Distance(path[^1], path[0]) : 0;
        for (int i = 1; i < path.Length; i++)
            length += Vector2.Distance(path[i - 1], path[i]);
        return length;
    }

    /// <summary>The image size in pixels under these options.</summary>
    /// <exception cref="MermaidException">A side is past what an <see cref="int"/> holds; <see cref="CanRasterize(out int, out int, RasterOptions?)"/> says so without throwing.</exception>
    public (int Width, int Height) GetSize(RasterOptions? options = null) => GetSize((RasterSettings)options);

    internal (int Width, int Height) GetSize(in RasterSettings options) => Cells is null
        ? (Pixels(_width * options.Scale), Pixels(_height * options.Scale))
        : (checked(Cells.Width * options.PixelCellWidth), checked(Cells.Height * options.PixelCellHeight));

    private static int Pixels(float length) => MathF.Ceiling(length) is var pixels and < 2147483648f ? Math.Max(1, (int)pixels)
        : throw MermaidException.TooLarge("The diagram is larger than any image can be.");

    /// <summary>
    /// Sends the drawing to <paramref name="sink"/>. A pixel layout uses the scale, line width and colors of
    /// <paramref name="host"/>, or of <see cref="Theme"/>; cells, mode and label treatment only matter to a cell scene.
    /// Sinks without native gradient support receive the documented solid midpoint fallback; query
    /// <see cref="IGeometrySink.SupportsGradientFills"/> when gradient fidelity matters. The fallback calls
    /// <see cref="IGeometrySink.FillPolygon"/> directly so mutable struct sinks retain their state. Sinks without
    /// <see cref="IGeometrySink.SupportsMultiplyBlend"/> use ordinary source-over painting for multiply commands.
    /// </summary>
    internal void Draw<TSink>(in RasterSettings host, ref TSink sink) where TSink : IGeometrySink, allows ref struct {
        RasterSettings options = Themed(host);
        options.Validate();
        if (Cells is not null) {
            Cells.Draw(options, ref sink);
            return;
        }
        (int width, int height) = GetSize(options);
        float scale = options.Scale, line = options.LineWidth * options.Scale;
        int foreground = options.Foreground, plain = (Look?.Line ?? foreground).Rgb;
        int backdrop = options.Background;
        // What is behind a transparent drawing is unknown, so a box in its color is erased instead: after all other
        // geometry and before the text, the only order in which every sink can erase.
        bool erase = backdrop < 0 && _hasBackdrop;
        bool? supportsGradientFills = null, supportsMultiplyBlend = null, supportsImages = null;
        sink.BeginFrame(new GeometryFrame(width, height, options.Background, erase, erase ? ClearedKey(width, height, scale) : 0));
        PointBuffer stackBuffer = default;
        Span<Vector2> stack = stackBuffer;
        // An SVG sink writes a shadow as Mermaid 13's filter on the shape after it, one element where its fill and outline agree.
        bool svg = typeof(TSink) == typeof(SvgWriter), shadowed = false, unwritten = false;
        Vector2 across = default;
        bool covered = false;
        // What a group keeps of its shapes, for a sink that cannot fade them as one.
        byte kept = 255;
        for (int n = 0; n < _count + _markCount; n++) {
            WorkWatch.Check();
            bool mark = n >= _marksAt && n < _marksAt + _markCount;
            ref readonly PixelCommand command = ref mark ? ref _marks[n - _marksAt] : ref _commands[n < _marksAt ? n : n - _markCount];
            Vector2[] source = mark ? _markPoints : _points;
            if (covered) {
                Unsafe.As<TSink, PixelSink>(ref sink).Cover(0, 0, 0, 0);
                covered = false;
            }
            if (erase && command.Kind == PixelCommandKind.Label) {
                Erase(scale, ref sink);
                erase = false;
            }
            if (backdrop < 0 && IsBackdrop(command))
                continue;
            if (svg && command.Shadow && !mark && ShadowTarget(n)) {
                Unsafe.As<TSink, SvgWriter>(ref sink).Shadow(Look?.Tokens.Family == ThemeFamily.Neo
                    ? Look.IsDark == true ? SvgShadow.NeoDark : SvgShadow.Neo
                    : command.Ink.Rgb == 0xffffff ? SvgShadow.White : SvgShadow.Black);
                shadowed = true;
                continue;
            }
            // A shape that is not painted lets its shadow show through, where SVG's filter shadows only what is painted.
            if (!svg && command.Shadow && !mark && command.Kind is not (PixelCommandKind.StrokePolygon or PixelCommandKind.StrokeRectangle) && ShadowTarget(n) && Unpainted(n + 1))
                continue;
            Vector2 a = command.A * scale, b = command.B * scale;
            RgbaColor ink = Ink(command.Ink, plain);
            // A shadow would show through its faded shape, so it is thinned twice.
            if (kept < 255)
                ink = ink with { Alpha = PixelSceneBuilder.Thin(command.Shadow ? PixelSceneBuilder.Thin(ink.Alpha, kept) : ink.Alpha, kept) };
            var stroke = new GeometryStroke(ink, command.Width * line, command.Dotted) {
                Pattern = command.PatternIn(mark ? _markDashes : _dashes, scale),
                Join = Joined(command),
                Ends = command.IsOpenLine ? command.Ends : null,
            };
            if (command.Ink.Rgb == GradientOutline && command.Width > 0)
                Grade(command, source, scale, ref across, ref stroke, ref sink);
            if (shadowed) {
                shadowed = false;
                unwritten = true;
                if (OutlineAfter(n) is int outline) {
                    unwritten = false;
                    ref readonly PixelCommand next = ref _commands[outline];
                    var edge = new GeometryStroke(Ink(next.Ink, plain), next.Width * line, next.Dotted) {
                        Pattern = next.PatternIn(_dashes, scale),
                        Join = Joined(next),
                    };
                    if (next.Ink.Rgb == GradientOutline && next.Width > 0)
                        Grade(next, _points, scale, ref across, ref edge, ref sink);
                    ref SvgWriter writer = ref Unsafe.As<TSink, SvgWriter>(ref sink);
                    if (command.Kind == PixelCommandKind.FillRectangle) {
                        writer.FillAndStrokeRectangle(a.X, a.Y, b.X, b.Y, command.Radius * scale, ink, edge);
                    }
                    else if (command.Kind == PixelCommandKind.FillEllipse) {
                        writer.FillAndStrokeEllipse(a, b, ink, edge);
                    }
                    else {
                        Vector2[]? lent = command.Count > StackPoints ? ArrayPool<Vector2>.Shared.Rent(command.Count) : null;
                        Span<Vector2> corners = lent is null ? stack[..command.Count] : lent.AsSpan(0, command.Count);
                        for (int i = 0; i < corners.Length; i++)
                            corners[i] = source[command.First + i] * scale;
                        if (command.A.X > 0)
                            writer.Arcs(new(a, (int)command.B.X, (int)command.B.Y));
                        writer.FillAndStrokePolygon(corners, ink, edge);
                        if (lent is not null)
                            ArrayPool<Vector2>.Shared.Return(lent);
                    }
                    n++;
                    continue;
                }
            }
            if (typeof(TSink) == typeof(PixelSink) && command.Shadow && !mark && ShadowTarget(n) && Ink(_commands[n + 1 < _marksAt ? n + 1 : n + 1 - _markCount].Ink, plain).Alpha == 255 && Covered(n + 1, scale, backdrop) is { } box) {
                Unsafe.As<TSink, PixelSink>(ref sink).Cover(box.Left, box.Top, box.Right, box.Bottom);
                covered = true;
            }
            // SVG's filter shadows the outline with the fill: a raster shadow takes in half the outline drawn on its shape.
            if (!svg && command.Shadow && !mark && OutlineAfter(n + 1) is int edgeAfter && _commands[edgeAfter].Width * line / 2 is var grow && grow > 0
                && GrownShadow(command, source, scale, grow, ink, stack, ref sink)) {
                continue;
            }

            switch (command.Kind) {
                case PixelCommandKind.GroupStart:
                    if (svg) {
                        Unsafe.As<TSink, SvgWriter>(ref sink).OpenGroup(command.Ink.Alpha);
                    }
                    else if (typeof(TSink) == typeof(PixelSink)) {
                        // A mitered corner reaches up to four half widths out.
                        Vector2 reach = new((command.Width * line * 2) + 2);
                        Unsafe.As<TSink, PixelSink>(ref sink).OpenGroup(a - reach, b + reach, command.Ink.Alpha);
                    }
                    else {
                        kept = command.Ink.Alpha;
                    }

                    break;
                case PixelCommandKind.GroupEnd:
                    if (svg)
                        Unsafe.As<TSink, SvgWriter>(ref sink).CloseGroup();
                    else if (typeof(TSink) == typeof(PixelSink))
                        Unsafe.As<TSink, PixelSink>(ref sink).CloseGroup();
                    kept = 255;
                    break;
                case PixelCommandKind.Image:
                    GeometryImage image = _images![command.First];
                    if (supportsImages ??= sink.SupportsImages)
                        sink.DrawImage(image, a, b);
                    else
                        GeometryImages.Draw(image, a, b, ref sink);
                    break;
                case PixelCommandKind.LabelImage:
                    DrawLabelImage(_labelImages![command.First], a, b, ref sink, ref supportsImages);
                    break;
                case PixelCommandKind.FillRectangle:
                    sink.FillRoundedRectangle(a.X, a.Y, b.X, b.Y, command.Radius * scale, ink);
                    break;
                case PixelCommandKind.StrokeRectangle:
                    sink.StrokeRoundedRectangle(a.X, a.Y, b.X, b.Y, command.Radius * scale, stroke);
                    break;
                case PixelCommandKind.FillEllipse:
                    sink.FillEllipse(a, b, ink);
                    break;
                case PixelCommandKind.StrokeEllipse:
                    sink.StrokeEllipse(a, b, stroke);
                    break;
                case PixelCommandKind.StrokeLine:
                    sink.StrokeLine(a, b, stroke);
                    break;
                case PixelCommandKind.FillSector:
                    sink.FillSector(a, b, command.Start, command.Sweep, ink);
                    break;
                case PixelCommandKind.StrokeArc:
                    sink.StrokeArc(a, b, command.Start, command.Sweep, stroke);
                    break;
                case PixelCommandKind.FillShadowShape:
                    Span<Vector2> shadow = stack[..ShadowOutline(command, stack)];
                    for (int i = 0; i < shadow.Length; i++)
                        shadow[i] *= scale;
                    sink.FillPolygon(shadow, ink);
                    break;
                case PixelCommandKind.FillRing: {
                    (double from, double to) = RingOutline.Kept(source.AsSpan(command.First, RingOutline.TurnPoints));
                    if (svg) {
                        Unsafe.As<TSink, SvgWriter>(ref sink).FillRing(command.A, command.B.X, command.B.Y, from, to, scale, ink);
                        break;
                    }
                    int count = RingOutline.PointCount(command.B.Y, from, to);
                    Vector2[]? lent = count > StackPoints ? ArrayPool<Vector2>.Shared.Rent(count) : null;
                    Span<Vector2> ring = lent is null ? stack[..count] : lent.AsSpan(0, count);
                    RingOutline.Fill(command.A, command.B.X, command.B.Y, from, to, ring);
                    for (int i = 0; i < ring.Length; i++)
                        ring[i] *= scale;
                    sink.FillPolygon(ring, ink);
                    if (lent is not null)
                        ArrayPool<Vector2>.Shared.Return(lent);
                    break;
                }
                case PixelCommandKind.Label:
                    GeometryLabel label = _labels[command.First];
                    RgbaColor letters = Ink(label.Color, foreground);
                    sink.DrawLabel(label with {
                        X = label.X * scale,
                        Y = label.Y * scale,
                        Width = label.Width * scale,
                        FontSize = label.FontSize * scale,
                        LineHeight = label.LineHeight * scale,
                        Color = letters,
                        // Only the SVG writer knows whether it keeps the link; every other sink draws a link underlined.
                        Decoration = svg || label.Link is null ? label.Decoration : label.Decoration | LabelDecoration.Underline,
                    });
                    break;
                default:
                    Vector2[]? rented = command.Count > StackPoints ? ArrayPool<Vector2>.Shared.Rent(command.Count) : null;
                    Span<Vector2> points = rented is null ? stack[..command.Count] : rented.AsSpan(0, command.Count);
                    for (int i = 0; i < points.Length; i++)
                        points[i] = source[command.First + i] * scale;
                    // The arcs a polygon was flattened from, which only an SVG sink writes.
                    if (svg && command.A.X > 0 && command.Kind is PixelCommandKind.FillPolygon or PixelCommandKind.StrokePolygon)
                        Unsafe.As<TSink, SvgWriter>(ref sink).Arcs(new(a, (int)command.B.X, (int)command.B.Y));
                    if (command.Kind == PixelCommandKind.FillPolygon) {
                        if (command.Multiply && (supportsMultiplyBlend ??= sink.SupportsMultiplyBlend))
                            sink.FillMultiplyPolygon(points, ink);
                        else
                            sink.FillPolygon(points, ink);
                    }
                    else if (command.Kind == PixelCommandKind.FillGradientPolygon) {
                        RgbaColor endInk = Ink(command.EndInk, plain);
                        GeometryGradient gradient = new(a, b, ink, kept == 255 ? endInk : endInk with { Alpha = PixelSceneBuilder.Thin(endInk.Alpha, kept) });
                        supportsGradientFills ??= sink.SupportsGradientFills;
                        if (command.Multiply && (supportsMultiplyBlend ??= sink.SupportsMultiplyBlend))
                            sink.FillMultiplyGradientPolygon(points, gradient);
                        else if (supportsGradientFills.Value)
                            sink.FillGradientPolygon(points, gradient);
                        else
                            sink.FillPolygon(points, gradient.MidpointInk);
                    }
                    else if (command.Kind == PixelCommandKind.StrokePolygon) {
                        sink.StrokePolyline(points, true, stroke);
                    }
                    else if (command.Kind == PixelCommandKind.StrokePolyline) {
                        sink.StrokePolyline(points, false, stroke);
                    }
                    else {
                        sink.StrokeBezier(points, stroke);
                    }

                    if (rented is not null)
                        ArrayPool<Vector2>.Shared.Return(rented);
                    break;
            }
            // A shape too small to write leaves its shadow pending; it must not fall on the next one.
            if (unwritten) {
                unwritten = false;
                Unsafe.As<TSink, SvgWriter>(ref sink).NoShadow();
            }
        }
        if (erase)
            Erase(scale, ref sink);
        sink.EndFrame();

        static StrokeJoin Joined(in PixelCommand command) {
            return command.Kind == PixelCommandKind.FillGradientPolygon ? default : command.Join;
        }

        // An author's color holds its transparency above its RGB (TextColor.Paint).
        RgbaColor Ink(RgbaColor ink, int own) {
            return ink.Rgb switch {
                Foreground => (ink with { Rgb = own }).Resolved,
                Backdrop => ink with { Rgb = backdrop },
                GradientOutline or PlainOutline => (ink with { Rgb = Look?.Gradient?.Plain ?? own }).Resolved,
                >= 0 and <= 0xffffff => ink,
                int paint => new(paint & 0xffffff, (byte)((((255 - (paint >>> 24)) * ink.Alpha) + 127) / 255)),
            };
        }
    }

    /// <summary>
    /// Readies the sink for a stroke in the theme's outline gradient, which runs across the stroke's own box
    /// (core/src/svg/allowlist.ts GRADIENT_FIXED: <c>objectBoundingBox</c>, left to right). A line straight down has no box to run
    /// across, so it takes the one color the gradient has there over the last outline. A sink without gradients gets the middle color.
    /// </summary>
    private void Grade<TSink>(in PixelCommand command, Vector2[] source, float scale, ref Vector2 across, ref GeometryStroke stroke, ref TSink sink)
        where TSink : IGeometrySink, allows ref struct {
        if (Look?.Gradient is not { } gradient)
            return;
        Vector2 span = command.Across(source) * scale;
        if (command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeEllipse or PixelCommandKind.StrokePolygon)
            across = span;
        if (!(span.Y > span.X)) {
            float at = across.Y > across.X ? Math.Clamp((span.X - across.X) / (across.Y - across.X), 0, 1) : 0;
            stroke = stroke with { Ink = Faded(gradient.At(at), stroke.Ink.Alpha) };
            return;
        }
        if (typeof(TSink) == typeof(SvgWriter)) {
            Unsafe.As<TSink, SvgWriter>(ref sink).OutlineWith(gradient);
        }
        else if (typeof(TSink) == typeof(PixelSink)) {
            Unsafe.As<TSink, PixelSink>(ref sink).OutlineWith(new(new(span.X, 0), new(span.Y, 0),
                Faded(gradient.From, stroke.Ink.Alpha), Faded(gradient.To, stroke.Ink.Alpha)));
        }
        else {
            stroke = stroke with { Ink = Faded(gradient.At(0.5f), stroke.Ink.Alpha) };
        }

        static RgbaColor Faded(RgbaColor ink, byte alpha) {
            return ink with { Alpha = (byte)(((ink.Alpha * alpha) + 127) / 255) };
        }
    }

    /// <summary>
    /// A shadow drawn <paramref name="grow"/> pixels wider on every side than its shape, as far as the outline drawn on that shape
    /// reaches; false for a kind it does not grow.
    /// </summary>
    private static bool GrownShadow<TSink>(in PixelCommand command, Vector2[] source, float scale, float grow, RgbaColor ink, scoped Span<Vector2> stack, ref TSink sink)
        where TSink : IGeometrySink, allows ref struct {
        Vector2 a = command.A * scale, b = command.B * scale;
        switch (command.Kind) {
            case PixelCommandKind.FillRectangle:
                sink.FillRoundedRectangle(a.X - grow, a.Y - grow, b.X + grow, b.Y + grow, command.Radius > 0 ? (command.Radius * scale) + grow : 0, ink);
                return true;
            case PixelCommandKind.FillEllipse:
                sink.FillEllipse(a, b + new Vector2(grow), ink);
                return true;
            case PixelCommandKind.FillShadowShape: {
                Span<Vector2> shadow = stack[..ShadowOutline(command, stack)];
                for (int i = 0; i < shadow.Length; i++)
                    shadow[i] *= scale;
                Grow(shadow, grow);
                sink.FillPolygon(shadow, ink);
                return true;
            }
            case PixelCommandKind.FillPolygon: {
                Vector2[]? lent = command.Count > StackPoints ? ArrayPool<Vector2>.Shared.Rent(command.Count) : null;
                Span<Vector2> points = lent is null ? stack[..command.Count] : lent.AsSpan(0, command.Count);
                for (int i = 0; i < points.Length; i++)
                    points[i] = source[command.First + i] * scale;
                Grow(points, grow);
                sink.FillPolygon(points, ink);
                if (lent is not null)
                    ArrayPool<Vector2>.Shared.Return(lent);
                return true;
            }
            default:
                return false;
        }
    }

    /// <summary>Moves each side of a closed polygon <paramref name="by"/> outward, its corners mitred (a sharp one bevelled to its next side).</summary>
    private static void Grow(Span<Vector2> points, float by) {
        int count = points.Length;
        if (count < 3)
            return;
        float area = 0;
        for (int i = 0, j = count - 1; i < count; j = i++)
            area += (points[j].X * points[i].Y) - (points[i].X * points[j].Y);
        float side = area > 0 ? by : -by;
        Vector2 previous = points[count - 1], first = points[0];
        for (int i = 0; i < count; i++) {
            Vector2 current = points[i], next = i + 1 < count ? points[i + 1] : first;
            Vector2 before = Normal(current - previous), after = Normal(next - current);
            float bend = 1 + (before.X * after.X) + (before.Y * after.Y);
            points[i] = current + (bend > 0.25f ? (before + after) * (side / bend) : after * side);
            previous = current;
        }

        static Vector2 Normal(Vector2 along) {
            float length = MathF.Sqrt((along.X * along.X) + (along.Y * along.Y));
            return length > 1e-6f ? new Vector2(along.Y / length, -along.X / length) : default;
        }
    }

    /// <summary>
    /// Whether the command after a shadow at <paramref name="n"/> is a shape among the recorded commands, which the shadow falls
    /// under; a shadow with none after it is drawn as recorded.
    /// </summary>
    private bool ShadowTarget(int n) {
        int next = n + 1;
        if (next >= _count + _markCount || (next >= _marksAt && next < _marksAt + _markCount))
            return false;
        return _commands[next < _marksAt ? next : next - _markCount] is { Shadow: false, Kind: not (PixelCommandKind.Label or PixelCommandKind.Image or PixelCommandKind.LabelImage or PixelCommandKind.GroupStart or PixelCommandKind.GroupEnd) };
    }

    /// <summary>
    /// The whole pixels the fill drawn at <paramref name="n"/> paints over for certain: those between the upright sides of a box, over
    /// the rows that only the two sides are in. Null where there are none or something shows through.
    /// </summary>
    internal (int Left, int Top, int Right, int Bottom)? Covered(int n, float scale, int background) {
        ref readonly PixelCommand fill = ref _commands[n < _marksAt ? n : n - _markCount];
        if (fill.Multiply || (background < 0 && IsBackdrop(fill)))
            return null;
        float left, top, right, bottom;
        if (fill.Kind == PixelCommandKind.FillRectangle) {
            (left, top, right, bottom) = (fill.A.X, fill.A.Y + fill.Radius, fill.B.X, fill.B.Y - fill.Radius);
        }
        else if (fill.Kind == PixelCommandKind.FillPolygon && fill.Count > 3) {
            ReadOnlySpan<Vector2> points = _points.AsSpan(fill.First, fill.Count);
            (left, right) = (float.PositiveInfinity, float.NegativeInfinity);
            foreach (Vector2 point in points)
                (left, right) = (MathF.Min(left, point.X), MathF.Max(right, point.X));
            (float Low, float High) atLeft = default, atRight = default;
            Vector2 before = points[^1];
            foreach (Vector2 point in points) {
                if (point.X == before.X) {
                    (float Low, float High) side = (MathF.Min(point.Y, before.Y), MathF.Max(point.Y, before.Y));
                    if (point.X == left && side.High - side.Low > atLeft.High - atLeft.Low)
                        atLeft = side;
                    else if (point.X == right && side.High - side.Low > atRight.High - atRight.Low)
                        atRight = side;
                }
                before = point;
            }
            (top, bottom) = (MathF.Max(atLeft.Low, atRight.Low), MathF.Min(atLeft.High, atRight.High));
            if (top >= bottom)
                return null;
            // Every point is above these rows or below them, and the sides are all that joins the two.
            int crossings = 0;
            before = points[^1];
            foreach (Vector2 point in points) {
                if (point.Y > top && point.Y < bottom)
                    return null;
                crossings += (point.Y <= top) != (before.Y <= top) ? 1 : 0;
                before = point;
            }
            if (crossings != 2)
                return null;
        }
        else {
            return null;
        }

        (int Left, int Top, int Right, int Bottom) box = ((int)MathF.Ceiling(left * scale) + 1, (int)MathF.Ceiling(top * scale) + 1, (int)MathF.Floor(right * scale) - 1, (int)MathF.Floor(bottom * scale) - 1);
        return box.Left < box.Right && box.Top < box.Bottom ? box : null;
    }

    /// <summary>Whether the shape drawn at <paramref name="n"/> has no fill, or one that paints nothing.</summary>
    private bool Unpainted(int n) => _commands[n < _marksAt ? n : n - _markCount] is { Kind: PixelCommandKind.FillPolygon or PixelCommandKind.FillRectangle or PixelCommandKind.FillEllipse, Ink: { Alpha: 0 } or { Rgb: unchecked((int)0xff000000) } }
            or { Kind: PixelCommandKind.StrokePolygon or PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeEllipse };

    /// <summary>
    /// The outline drawn right after a shadowed fill at <paramref name="n"/> along the very same edge (a rectangle's, an ellipse's or
    /// a polygon's), which SVG writes on the fill's element; null when there is none.
    /// </summary>
    private int? OutlineAfter(int n) {
        int next = n + 1;
        if ((n >= _marksAt && n < _marksAt + _markCount) || next >= _count + _markCount || (next >= _marksAt && next < _marksAt + _markCount))
            return null;
        int after = next < _marksAt ? next : next - _markCount;
        ref readonly PixelCommand fill = ref _commands[n < _marksAt ? n : n - _markCount], outline = ref _commands[after];
        bool same = (fill.Kind, outline.Kind) switch {
            (PixelCommandKind.FillRectangle, PixelCommandKind.StrokeRectangle) => fill.A == outline.A && fill.B == outline.B && fill.Radius == outline.Radius,
            (PixelCommandKind.FillEllipse, PixelCommandKind.StrokeEllipse) => fill.A == outline.A && fill.B == outline.B,
            (PixelCommandKind.FillPolygon, PixelCommandKind.StrokePolygon) => !fill.Multiply && fill.Count >= 3 && fill.Count == outline.Count && fill.A == outline.A && fill.B == outline.B
                && _points.AsSpan(fill.First, fill.Count).SequenceEqual(_points.AsSpan(outline.First, outline.Count)),
            _ => false,
        };
        return same && !outline.Shadow ? after : null;
    }

    /// <summary>
    /// Rasterizes into a caller-owned RGBA target. Pixel layouts are always drawn anti-aliased with their labels baked: there
    /// are no label cells for a host's own text. A cell scene follows <paramref name="options"/> as <see cref="TextScene"/> does.
    /// </summary>
    /// <exception cref="MermaidException">The raster would exceed <see cref="MaxRasterPixels"/>, or the cap of the profile this was laid out under, or its shapes would paint too many pixels; <see cref="CanRasterize(out int, out int, RasterOptions?)"/> tells first.</exception>
    public void Rasterize(RgbaRaster target, RasterOptions? options = null) => Paint(options, target);

    internal void Paint(in RasterSettings host, RgbaRaster target) {
        RasterSettings options = Themed(host);
        ArgumentNullException.ThrowIfNull(target);
        if (Cells is not null) {
            Cells.Paint(options, target);
            return;
        }
        options.Validate();
        (int width, int height) = GetSize(options);
        if ((long)width * height > SecurityProfile.RasterCap(Security))
            throw MermaidException.TooLarge("Diagram raster exceeds 16 megapixels, or the security profile's pixel cap.");
        ThrowIfPaintsTooMuch(options, width, height);
        Span<Vector2> scratch = stackalloc Vector2[512];
        var painter = new PixelPainter(target.Reset(width, height, options.Background), width, height, target.Coverage);
        var sink = new PixelSink(painter, scratch, true, options.Background);
        Draw(options, ref sink);
    }

    private void Erase<TSink>(float scale, ref TSink sink) where TSink : IGeometrySink, allows ref struct {
        foreach (ref readonly PixelCommand command in _commands.AsSpan(0, _count)) {
            if (!IsBackdrop(command))
                continue;
            Vector2 low = Vector2.Max(Vector2.Zero, command.A * scale), high = command.B * scale;
            sink.ClearRectangle(MathF.Round(low.X), MathF.Round(low.Y), MathF.Round(high.X), MathF.Round(high.Y), -1);
        }
    }

    /// <summary>
    /// An image a label shows: an SVG sink writes its checked URL as Mermaid 13 does; any other sink draws the host's pixels for
    /// it, fitted in its box keeping their aspect (<c>xMidYMid meet</c>), and nothing when the host had none.
    /// </summary>
    private static void DrawLabelImage<TSink>(PixelLabelImage image, Vector2 min, Vector2 max, ref TSink sink, ref bool? supportsImages)
        where TSink : IGeometrySink, allows ref struct {
        if (typeof(TSink) == typeof(SvgWriter)) {
            Unsafe.As<TSink, SvgWriter>(ref sink).DrawLabelImage(image, min, max);
            return;
        }
        GeometryImage pixels = image.Pixels;
        if (!pixels.Available || max.X <= min.X || max.Y <= min.Y)
            return;
        float scale = MathF.Min((max.X - min.X) / pixels.Width, (max.Y - min.Y) / pixels.Height);
        var size = new Vector2(pixels.Width * scale, pixels.Height * scale);
        Vector2 from = ((min + max) / 2) - (size / 2), to = from + size;
        if (supportsImages ??= sink.SupportsImages)
            sink.DrawImage(pixels, from, to);
        else
            GeometryImages.Draw(pixels, from, to, ref sink);
    }

    private static bool IsBackdrop(in PixelCommand command) => command is { Kind: PixelCommandKind.FillRectangle, Ink.Rgb: Backdrop };

    /// <summary>
    /// A <see cref="PixelCommandKind.FillShadowShape"/>'s points, written to <paramref name="points"/> (room for
    /// <see cref="PixelShapes.MaxPoints"/>) as <see cref="PixelSceneBuilder.FillShadow"/> would have recorded
    /// them; returns their count.
    /// </summary>
    internal static int ShadowOutline(in PixelCommand command, Span<Vector2> points) {
        int count = PixelShapes.Outline((ShapeKind)command.First, command.A, command.B, points, float.IsNaN(command.Radius) ? null : command.Radius);
        Vector2 offset = command.Offset;
        for (int i = 0; i < count; i++)
            points[i] = points[i] + offset;
        return count;
    }
}

internal enum PixelCommandKind : byte {
    FillRectangle, StrokeRectangle, FillEllipse, StrokeEllipse, FillPolygon, StrokePolygon, StrokeLine, StrokeBezier, StrokeArc, FillSector, StrokePolyline, Label, FillGradientPolygon, Image, LabelImage,
    /// <summary>
    /// A drop shadow filled as a shape's outline (<see cref="PixelShapes.Outline"/>) moved by an offset, its
    /// points worked out where a sink needs them (<see cref="PixelScene.ShadowOutline"/>): <see cref="PixelCommand.A"/> is the
    /// center, <see cref="PixelCommand.B"/> the size, <see cref="PixelCommand.First"/> the <see cref="ShapeKind"/>,
    /// <see cref="PixelCommand.Radius"/> the corner radius or NaN, and <see cref="PixelCommand.Offset"/> the offset. An SVG sink writes it as a filter and never needs them.
    /// </summary>
    FillShadowShape,
    /// <summary>
    /// A part of a ring, a donut's slice or a radial bar, kept as its arcs: <see cref="PixelCommand.A"/> is the center,
    /// <see cref="PixelCommand.B"/> the inner and the outer radius, and <see cref="PixelCommand.First"/> where its turn is
    /// among the points (<see cref="RingOutline.Keep"/>). An SVG sink writes it as arc commands; any other fills the outline
    /// <see cref="RingOutline.Fill"/> gives, worked out where it is drawn.
    /// </summary>
    FillRing,
    /// <summary>
    /// Shapes that an authored CSS <c>opacity</c> fades as one picture start here, up to <see cref="GroupEnd"/>: the ink's alpha is the
    /// share kept, <see cref="PixelCommand.A"/> and <see cref="PixelCommand.B"/> what the shapes reach over and
    /// <see cref="PixelCommand.Width"/> their widest stroke. Only shapes lie between the two, and no other group.
    /// </summary>
    GroupStart,
    GroupEnd,
}

/// <summary>
/// The arcs a polygon's points were flattened from, kept on its <see cref="PixelCommandKind.FillPolygon"/> or
/// <see cref="PixelCommandKind.StrokePolygon"/> command in <see cref="PixelCommand.A"/> and <see cref="PixelCommand.B"/>,
/// which a polygon has no other use for and which do not move with it. The first <see cref="First"/> points are one arc
/// of the ellipse of <see cref="Radii"/>, clockwise on screen and at most half a turn; the <see cref="Second"/> points
/// after them are another, a line between the two, and any points after those are corners. All of the points as one arc
/// and no second is the whole ellipse, an even number of points around it. An SVG sink writes arc commands between the
/// arcs' own end points; every other sink draws the points.
/// </summary>
internal readonly record struct ArcRuns(Vector2 Radii, int First, int Second = 0);

/// <summary>One recorded drawing command, in pixels at scale 1. Stroke widths are multiples of the line width.</summary>
internal readonly record struct PixelCommand {
    // A large drawing records tens of thousands, so a command is 44 bytes, not 72: the kind, the flags and the inks' alphas
    // share one word, and no kind uses every member, so members no kind uses together share a slot:
    //   slot 0: First (points, labels, images; a shadow shape's ShapeKind) or Start (arcs and sectors)
    //   slot 1: Count (points) or Sweep (arcs and sectors) or Radius (rectangles and shadow shapes)
    //   slot 2: Width (strokes; zero for every fill)
    //   slot 3: the dash (strokes), where a longer pattern's lengths start (strokes), the end ink's color (gradients) or a
    //           shadow shape's offset across
    //   slot 4: the gap (strokes), how many lengths a longer pattern has (strokes) or a shadow shape's offset down
    // A member read on a kind that does not set it may answer another's value: ask HasPoints before First and Count,
    // and WithoutFirst for a comparison that leaves out where the points are. The numbers are kept as floats, so equality
    // compares them as before; an int is kept as its bits, which as a float compare equal only when the bits are.
    private const byte DottedFlag = 1, MultiplyFlag = 2, ShadowFlag = 4, PatternedFlag = 8, ListedFlag = 16, RoundCapFlag = 32, SquareCapFlag = 64, AnimatedFlag = 128;

    internal PixelCommand(PixelCommandKind kind, Vector2 a, Vector2 b, RgbaColor ink) {
        _kind = kind;
        A = a;
        B = b;
        ink = ink.Resolved;
        _rgb = ink.Rgb;
        _alpha = ink.Alpha;
    }

    private readonly PixelCommandKind _kind;
    private readonly byte _flags, _alpha, _endAlpha;
    internal Vector2 A { get; init; }
    internal Vector2 B { get; init; }
    private readonly int _rgb;
    private readonly float _slot0, _slot1, _slot2, _slot3, _slot4;

    internal PixelCommandKind Kind { get => _kind; init => _kind = value; }
    internal bool Dotted { get => (_flags & DottedFlag) != 0; init => _flags = Flag(DottedFlag, value); }
    internal bool Multiply { get => (_flags & MultiplyFlag) != 0; init => _flags = Flag(MultiplyFlag, value); }
    /// <summary>
    /// A theme's drop shadow under the shape drawn next: raster, cell and geometry sinks draw it as recorded; an SVG sink writes the
    /// theme's <c>drop-shadow(…)</c> filter on that shape instead, as Mermaid 13 does.
    /// </summary>
    internal bool Shadow { get => (_flags & ShadowFlag) != 0; init => _flags = Flag(ShadowFlag, value); }
    internal RgbaColor Ink { get => new(_rgb, _alpha); init => (_rgb, _alpha) = (value.Rgb, value.Alpha); }
    /// <summary>A gradient's end color (<see cref="PixelCommandKind.FillGradientPolygon"/>).</summary>
    internal RgbaColor EndInk {
        get => new(BitConverter.SingleToInt32Bits(_slot3), _endAlpha);
        init => (_slot3, _endAlpha) = (BitConverter.Int32BitsToSingle(value.Rgb), value.Alpha);
    }
    /// <summary>A rectangle's or a shadow shape's corner radius.</summary>
    /// <summary>The least and the greatest x of a stroke's path, its width apart; a curve's are its control points'.</summary>
    internal Vector2 Across(Vector2[] source) {
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        switch (Kind) {
            case PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeLine:
                return new(MathF.Min(A.X, B.X), MathF.Max(A.X, B.X));
            case PixelCommandKind.StrokeEllipse:
                return new(A.X - B.X, A.X + B.X);
            case PixelCommandKind.StrokeArc:
                Reach(this, Start, ref low, ref high);
                Reach(this, Start + Sweep, ref low, ref high);
                // The arc's leftmost and rightmost points where it passes them.
                float first = MathF.Min(Start, Start + Sweep), last = MathF.Max(Start, Start + Sweep);
                for (float turn = MathF.Ceiling(first / MathF.PI) * MathF.PI; turn < last; turn += MathF.PI)
                    Reach(this, turn, ref low, ref high);
                return new(low, high);
            default:
                foreach (Vector2 point in source.AsSpan(First, Count)) {
                    low = MathF.Min(low, point.X);
                    high = MathF.Max(high, point.X);
                }
                return new(low, high);
        }

        static void Reach(in PixelCommand arc, float angle, ref float low, ref float high) {
            float x = arc.A.X + (arc.B.X * Angle.Cos(angle));
            low = MathF.Min(low, x);
            high = MathF.Max(high, x);
        }
    }
    internal float Radius { get => _slot1; init => _slot1 = value; }
    internal float Width { get => _slot2; init => _slot2 = value; }
    /// <summary>An arc's or a sector's start.</summary>
    internal float Start { get => _slot0; init => _slot0 = value; }
    /// <summary>An arc's or a sector's sweep.</summary>
    internal float Sweep { get => _slot1; init => _slot1 = value; }
    internal int First { get => BitConverter.SingleToInt32Bits(_slot0); init => _slot0 = BitConverter.Int32BitsToSingle(value); }
    internal int Count { get => BitConverter.SingleToInt32Bits(_slot1); init => _slot1 = BitConverter.Int32BitsToSingle(value); }
    /// <summary>A <see cref="PixelCommandKind.FillShadowShape"/>'s offset from its shape.</summary>
    internal Vector2 Offset { get => new(_slot3, _slot4); init => (_slot3, _slot4) = (value.X, value.Y); }
    /// <summary>A dash pattern of one dash and one gap (any other is <see cref="DashList"/>); kept as two floats and a flag, as a nullable tuple would lay the whole command out automatically.</summary>
    internal (float Dash, float Gap)? Pattern {
        get => (_flags & PatternedFlag) != 0 ? (_slot3, _slot4) : null;
        init {
            _flags = Flag(PatternedFlag, value is not null);
            if (value is { } pattern)
                (_slot3, _slot4) = (pattern.Dash, pattern.Gap);
        }
    }

    /// <summary>
    /// A pattern a dash and a gap cannot hold (more lengths, or an offset), as the scene keeps it: <c>Count</c> lengths
    /// after its offset, from <c>First</c> in the scene's dash lengths (<see cref="PixelSceneBuilder.Dashes"/>).
    /// </summary>
    internal (int First, int Count)? DashList {
        get => (_flags & ListedFlag) != 0 ? (BitConverter.SingleToInt32Bits(_slot3), BitConverter.SingleToInt32Bits(_slot4)) : null;
        init {
            _flags = Flag(ListedFlag, value is not null);
            if (value is { } list)
                (_slot3, _slot4) = (BitConverter.Int32BitsToSingle(list.First), BitConverter.Int32BitsToSingle(list.Count));
        }
    }

    /// <summary>How an authored pattern's dashes end (<see cref="StrokePattern.Cap"/>), kept in two flags.</summary>
    internal StrokeCap Cap {
        get => (_flags & RoundCapFlag) != 0 ? StrokeCap.Round : (_flags & SquareCapFlag) != 0 ? StrokeCap.Square : StrokeCap.Butt;
        init => _flags = (byte)((_flags & ~(RoundCapFlag | SquareCapFlag)) | (value switch { StrokeCap.Round => RoundCapFlag, StrokeCap.Square => SquareCapFlag, _ => 0 }));
    }

    /// <summary>How a stroke turns a corner, kept where a gradient has its end's alpha.</summary>
    internal StrokeJoin Join { get => (StrokeJoin)(_endAlpha & 3); init => _endAlpha = (byte)((_endAlpha & ~3) | (int)value); }

    /// <summary>How an open line without dashes ends where its author says so, beside its <see cref="Join"/>; null for round.</summary>
    internal StrokeCap? Ends {
        get => (_endAlpha >> 2) switch { 1 => StrokeCap.Butt, 2 => StrokeCap.Square, _ => null };
        init => _endAlpha = (byte)((_endAlpha & 3) | (value switch { StrokeCap.Butt => 4, StrokeCap.Square => 8, _ => 0 }));
    }

    /// <summary>An animated pattern (<see cref="StrokePattern.AnimationSeconds"/>): kept as a list, its seconds after its lengths.</summary>
    internal bool Animated { get => (_flags & AnimatedFlag) != 0; init => _flags = Flag(AnimatedFlag, value); }

    /// <summary>The command's dash pattern at <paramref name="scale"/>, its lengths in <paramref name="dashes"/> when they are a list; null for none.</summary>
    internal StrokePattern? PatternIn(float[] dashes, float scale) => Pattern is { } pair
        ? new StrokePattern(pair.Dash * scale, pair.Gap * scale) { Cap = Cap }
        : DashList is { } list ? new StrokePattern(dashes, list.First + 1, list.Count, scale, dashes[list.First] * scale) {
            Cap = Cap,
            AnimationSeconds = Animated ? (byte)dashes[list.First + 1 + list.Count] : (byte)0,
        } : null;

    /// <summary>Whether <see cref="First"/> and <see cref="Count"/> are where this command's points are.</summary>
    internal bool HasPoints => _kind is PixelCommandKind.FillPolygon or PixelCommandKind.StrokePolygon or PixelCommandKind.StrokeBezier
        or PixelCommandKind.StrokePolyline or PixelCommandKind.FillGradientPolygon or PixelCommandKind.FillRing;

    /// <summary>Whether the command strokes a line with two ends.</summary>
    internal bool IsOpenLine => _kind is PixelCommandKind.StrokeLine or PixelCommandKind.StrokeBezier or PixelCommandKind.StrokeArc or PixelCommandKind.StrokePolyline;

    /// <summary>The command with <see cref="First"/> as zero where it has one, to compare two that differ only in where their points or label are.</summary>
    internal PixelCommand WithoutFirst() => _kind is PixelCommandKind.StrokeArc or PixelCommandKind.FillSector ? this : this with { First = 0 };

    private byte Flag(byte flag, bool value) => (byte)(value ? _flags | flag : _flags & ~flag);
}

/// <summary>Records a <see cref="PixelScene"/>. Colors are RGB, or <see cref="PixelScene.Foreground"/> or <see cref="PixelScene.Backdrop"/>.</summary>
internal sealed partial class PixelSceneBuilder(bool once = false) {
    private readonly RecordBuffer<PixelCommand> _commands = new(once);
    private readonly RecordBuffer<Vector2> _points = new(once);
    private readonly RecordBuffer<GeometryLabel> _labels = new(once);
    // The patterns a dash and a gap cannot hold, each its offset and then its lengths (PixelCommand.DashList).
    private readonly RecordBuffer<float> _dashes = new();
    private List<GeometryImage>? _images;
    private List<PixelLabelImage>? _labelImages;

    internal RecordBuffer<GeometryLabel> Labels => _labels;
    /// <summary>Where a chart's marks come, or -1 for before the text.</summary>
    internal int MarksAt { get; set; } = -1;
    internal int Count => _commands.Count;
    internal RecordBuffer<PixelCommand> Commands => _commands;
    internal RecordBuffer<Vector2> Points => _points;
    internal RecordBuffer<float> Dashes => _dashes;

    /// <summary>How much is recorded, for <c>Fade</c>.</summary>
    internal (int Commands, int Labels) Recorded => (_commands.Count, _labels.Count);

    /// <summary>Fades the shapes and texts recorded after <paramref name="since"/>, as an authored CSS <c>opacity</c> does; nothing without one.</summary>
    internal void Fade((int Commands, int Labels) since, in SceneStyle style, bool line = false) {
        if (style.FillOpacity is not null || style.More is not null || style.LineCap is not null)
            Restyle(since.Commands, style, line);
        Fade(since, style.Opacity, line);
    }

    /// <summary>
    /// Gives what was recorded since the authored <c>fill-opacity</c>, <c>stroke-opacity</c>, <c>stroke-linejoin</c>, <c>stroke-linecap</c>, <c>rx</c> and <c>ry</c>. The ends of a <paramref name="line"/> are filled, and as strong as it (Mermaid 13's markers).
    /// </summary>
    private void Restyle(int since, in SceneStyle style, bool line) {
        StyleExtras? more = style.More;
        byte stroke = more?.StrokeOpacity ?? 255, fill = line ? stroke : style.FillOpacity ?? 255;
        bool corners = !line && more is { HasRadius: true };
        PixelCommand frame = default;
        // The lines inside an outline end at it, where their ends cannot be seen; an actor has none.
        bool open = style.LineCap is not null && (line || !Outlined(since));
        // The box's shadow is recorded before it, in the box's own corners.
        ref PixelCommand shadow = ref Unsafe.NullRef<PixelCommand>();
        foreach (ref PixelCommand recorded in _commands.Tail(_commands.Count - since)) {
            PixelCommand command = recorded;
            bool fills = command.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillEllipse or PixelCommandKind.FillPolygon or PixelCommandKind.FillSector
                or PixelCommandKind.FillRing or PixelCommandKind.FillGradientPolygon or PixelCommandKind.FillShadowShape;
            bool strokes = command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeEllipse or PixelCommandKind.StrokePolygon or PixelCommandKind.StrokeLine
                or PixelCommandKind.StrokeBezier or PixelCommandKind.StrokeArc or PixelCommandKind.StrokePolyline;
            if (!fills && !strokes)
                continue;
            byte share = fills ? fill : stroke;
            if (share < 255) {
                command = command with { Ink = command.Ink with { Alpha = Thin(command.Ink.Alpha, share) } };
                if (command.Kind == PixelCommandKind.FillGradientPolygon)
                    command = command with { EndInk = command.EndInk with { Alpha = Thin(command.EndInk.Alpha, share) } };
            }
            if (strokes && more is { Join: { } join })
                command = command with { Join = join };
            // A line's own pattern has its cap already (SceneStyle.Dashes); a box's takes it here.
            if (strokes && style.LineCap is { } cap) {
                if (command.Pattern is null && command.DashList is null)
                    command = open && command.IsOpenLine ? command with { Ends = cap } : command;
                else if (!line)
                    command = command with { Cap = cap };
            }
            if (corners && command.Shadow && frame.B == default) {
                shadow = ref recorded;
            }
            else if (corners && command.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.StrokeRectangle) {
                // The box is the first rectangle, and its fill and outline are one size; a rule or a row inside it keeps its corners.
                bool first = frame.B == default;
                if (first)
                    frame = command;
                if (command.B - command.A == frame.B - frame.A) {
                    Vector2 radii = more!.Radii(command.B - command.A, command.Radius);
                    if (first && command.Kind == PixelCommandKind.FillRectangle && !Unsafe.IsNullRef(ref shadow) && shadow.Kind != PixelCommandKind.StrokeRectangle) {
                        Vector2 offset = ShadowOffset(shadow, frame.A);
                        shadow = Cornered(new(PixelCommandKind.FillRectangle, frame.A + offset, frame.B + offset, shadow.Ink) { Shadow = true }, radii);
                    }
                    command = Cornered(command, radii);
                }
            }
            recorded = command;
        }
    }

    private bool Outlined(int since) {
        foreach (ref readonly PixelCommand command in _commands.Tail(_commands.Count - since)) {
            if (command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokePolygon)
                return true;
        }
        return false;
    }

    /// <summary>How far a shadow lies from the box at <paramref name="min"/> that casts it.</summary>
    private Vector2 ShadowOffset(in PixelCommand shadow, Vector2 min) {
        if (shadow.Kind == PixelCommandKind.FillShadowShape)
            return shadow.Offset;
        if (shadow.Kind != PixelCommandKind.FillPolygon)
            return shadow.A - min;
        Vector2 least = new(float.PositiveInfinity);
        foreach (Vector2 point in _points.Tail(_points.Count - shadow.First)[..shadow.Count])
            least = Vector2.Min(least, point);
        return least - min;
    }

    private PixelCommand Cornered(in PixelCommand rectangle, Vector2 radii) =>
        radii.X == radii.Y || radii.X * radii.Y == 0 ? rectangle with { Radius = MathF.Min(radii.X, radii.Y) } : Rounded(rectangle, radii);

    /// <summary>A rectangle whose corners are parts of an ellipse, as the polygon every sink draws.</summary>
    private PixelCommand Rounded(in PixelCommand rectangle, Vector2 radii) {
        const int steps = 8;
        Buffer128<Vector2> buffer = default;
        Span<Vector2> points = ((Span<Vector2>)buffer)[..(4 * (steps + 1))];
        Vector2 low = rectangle.A + radii, high = rectangle.B - radii;
        for (int i = 0; i < points.Length; i++) {
            int corner = i / (steps + 1);
            (float sin, float cos) = Angle.SinCos((corner + (i % (steps + 1) / (float)steps)) * MathF.PI / 2);
            // From the left end of the top side, clockwise.
            points[i] = new Vector2(corner is 1 or 2 ? high.X : low.X, corner is 2 or 3 ? high.Y : low.Y) + new Vector2(-cos * radii.X, -sin * radii.Y);
        }
        int first = _points.Count;
        _points.AddRange(points);
        return rectangle with {
            Kind = rectangle.Kind == PixelCommandKind.FillRectangle ? PixelCommandKind.FillPolygon : PixelCommandKind.StrokePolygon,
            A = default,
            B = default,
            First = first,
            Count = points.Length,
        };
    }

    internal static byte Thin(byte alpha, byte share) => (byte)(((alpha * share) + 127) / 255);

    /// <summary>
    /// Shapes recorded one after another are one group, as CSS fades an element with its outline and shadow (Mermaid 13 writes
    /// <c>opacity</c> on the shape and on its text); a lone shape, a text and the parts of a <paramref name="line"/>, which are elements
    /// of their own there, take the opacity in their ink, where it is the same.
    /// </summary>
    private void Fade((int Commands, int Labels) since, byte? opacity, bool line) {
        if (opacity is not { } share || share == 255)
            return;
        for (int i = since.Commands; i < _commands.Count; i++) {
            int end = i;
            while (!line && end < _commands.Count && Groups(_commands[end].Kind))
                end++;
            if (end - i > 1) {
                Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
                float width = 0;
                foreach (ref readonly PixelCommand command in _commands.Span[i..end]) {
                    if (!PixelScene.Extent(command, _points.Span, out Vector2 low, out Vector2 high))
                        continue;
                    (min, max) = (Vector2.Min(min, low), Vector2.Max(max, high));
                    width = MathF.Max(width, command.Kind is PixelCommandKind.FillGradientPolygon ? 0 : command.Width);
                }
                _commands.Insert(end, new(PixelCommandKind.GroupEnd, default, default, default));
                _commands.Insert(i, new(PixelCommandKind.GroupStart, min, max, new(0, share)) { Width = width });
                i = end + 1;
                continue;
            }
            ref PixelCommand lone = ref _commands.Tail(_commands.Count - i)[0];
            lone = lone with { Ink = lone.Ink with { Alpha = Thin(lone.Ink.Alpha, share) } };
            // A group faded already is faded further, as one.
            while (_commands[i].Kind != PixelCommandKind.GroupEnd && lone.Kind == PixelCommandKind.GroupStart)
                i++;
            if (lone.Kind == PixelCommandKind.FillGradientPolygon)
                lone = lone with { EndInk = lone.EndInk with { Alpha = Thin(lone.EndInk.Alpha, share) } };
        }
        foreach (ref GeometryLabel label in _labels.Tail(_labels.Count - since.Labels))
            label = label with { Color = label.Color with { Alpha = Thin(label.Color.Alpha, share) } };
    }

    private static bool Groups(PixelCommandKind kind) => kind is not (PixelCommandKind.Label or PixelCommandKind.Image or PixelCommandKind.LabelImage
        or PixelCommandKind.GroupStart or PixelCommandKind.GroupEnd);

    internal void Clear() {
        KeepCurves();
        _commands.Clear();
        _points.Clear();
        _labels.Clear();
        _dashes.Clear();
        _images?.Clear();
        _labelImages?.Clear();
        MarksAt = -1;
        UseMaxWidth = null;
    }

    /// <summary>Puts what was recorded in a scene there already is.</summary>
    internal void BuildInto(PixelScene scene, float width, float height, bool adopt = false) {
        foreach (ref float length in _dashes.Tail(_dashes.Count))
            length = StrokePattern.Resolve(length, width, height);
        scene.Set(_commands, _points, _labels, width, height, MarksAt, adopt, _dashes);
        scene.SetImages(_images);
        scene.SetLabelImages(_labelImages);
    }

    /// <summary>Room for this many more commands, points and labels without growing.</summary>
    internal void Reserve(int commands, int points, int labels) {
        _commands.Reserve(commands);
        _points.Reserve(points);
        _labels.Reserve(labels);
    }

    /// <summary>Shows a label's image in the box from <paramref name="min"/> to <paramref name="max"/>.</summary>
    internal void LabelImage(PixelLabelImage image, Vector2 min, Vector2 max) {
        (_labelImages ??= []).Add(image);
        _commands.Add(new(PixelCommandKind.LabelImage, min, max, default) { First = _labelImages.Count - 1 });
    }

    internal void Image(in GeometryImage image, Vector2 min, Vector2 max) {
        if (!image.Available)
            throw new ArgumentException("Image pixels are unavailable.", nameof(image));
        _images ??= [];
        int index = _images.IndexOf(image);
        if (index < 0) {
            index = _images.Count;
            _images.Add(image);
        }
        _commands.Add(new(PixelCommandKind.Image, min, max, default) { First = index });
    }
    /// <summary>The chart drawn here, if any.</summary>
    internal Charts.ChartView? Chart { get; set; }
    internal string? Heading { get; set; }
    internal bool? UseMaxWidth { get; set; }

    internal void FillRectangle(Vector2 min, Vector2 max, float radius, int rgb) =>
        _commands.Add(new(PixelCommandKind.FillRectangle, min, max, new(rgb)) { Radius = radius });

    internal void FillRectangle(Vector2 min, Vector2 max, float radius, RgbaColor ink) =>
        _commands.Add(new(PixelCommandKind.FillRectangle, min, max, ink) { Radius = radius });

    internal void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) =>
        _commands.Add(new(PixelCommandKind.FillSector, center, radii, ink) { Start = (float)start, Sweep = (float)sweep });

    internal void StrokeLine(Vector2 start, Vector2 finish, RgbaColor ink, float width) =>
        _commands.Add(new(PixelCommandKind.StrokeLine, start, finish, ink) { Width = width });

    internal void StrokeEllipse(Vector2 center, Vector2 radii, RgbaColor ink, float width) =>
        _commands.Add(new(PixelCommandKind.StrokeEllipse, center, radii, ink) { Width = width });

    internal void FillPolygon(ReadOnlySpan<Vector2> points, RgbaColor ink, bool multiply = false) => Add(PixelCommandKind.FillPolygon, points, ink, 0, false, multiply: multiply);

    /// <summary>
    /// Fills a polygon whose points are arcs flattened (<see cref="ArcRuns"/>). An SVG sink writes the arcs as arc commands;
    /// every other sink, the snapshot and the hit areas get the very points given here, as from <see cref="FillPolygon(ReadOnlySpan{Vector2}, RgbaColor, bool)"/>.
    /// </summary>
    internal void FillPolygon(ReadOnlySpan<Vector2> points, in ArcRuns arcs, RgbaColor ink) {
        _commands.Add(new(PixelCommandKind.FillPolygon, arcs.Radii, new(arcs.First, arcs.Second), ink) { First = _points.Count, Count = points.Length });
        _points.AddRange(points);
    }

    /// <summary>Outlines a polygon whose points are arcs flattened, as <see cref="FillPolygon(ReadOnlySpan{Vector2}, in ArcRuns, RgbaColor)"/> fills one.</summary>
    internal void StrokePolygon(ReadOnlySpan<Vector2> points, in ArcRuns arcs, RgbaColor ink, float width, StrokePattern? pattern = null) {
        Add(new(PixelCommandKind.StrokePolygon, arcs.Radii, new(arcs.First, arcs.Second), ink) {
            First = _points.Count,
            Count = points.Length,
            Width = width,
            Dotted = pattern is { IsSolid: false },
        }, pattern);
        _points.AddRange(points);
    }

    /// <summary>
    /// A part of a ring about <paramref name="center"/>, between two radii and two parts of a turn clockwise from the top
    /// (see <see cref="PixelCommandKind.FillRing"/>).
    /// </summary>
    internal void FillRing(Vector2 center, float inner, float outer, double start, double end, RgbaColor ink) {
        int first = _points.Count;
        if (RingOutline.Keep(start, end, _points.Append(RingOutline.TurnPoints))) {
            _commands.Add(new(PixelCommandKind.FillRing, center, new(inner, outer), ink) { First = first, Count = RingOutline.TurnPoints });
            return;
        }
        // A turn no command keeps: its outline, as points.
        int count = RingOutline.PointCount(outer, start, end);
        _commands.Add(new(PixelCommandKind.FillPolygon, default, default, ink) { First = first, Count = count });
        _points.Append(count - RingOutline.TurnPoints);
        RingOutline.Fill(center, inner, outer, start, end, _points.Tail(count));
    }

    /// <summary>A drop shadow under the shape drawn next: <paramref name="outline"/> moved by <paramref name="offset"/>, written straight into the points (see <see cref="PixelCommand.Shadow"/>).</summary>
    /// <summary>The shadow of an outline drawn without a fill: the closed outline stroked <paramref name="width"/> wide, moved by <paramref name="offset"/>.</summary>
    internal void StrokeShadow(ReadOnlySpan<Vector2> outline, Vector2 offset, RgbaColor ink, float width) {
        _commands.Add(new(PixelCommandKind.StrokePolygon, default, default, ink) { First = _points.Count, Count = outline.Length, Width = width, Shadow = true });
        Span<Vector2> shadow = _points.Append(outline.Length);
        for (int i = 0; i < shadow.Length; i++)
            shadow[i] = outline[i] + offset;
    }

    internal void FillShadow(ReadOnlySpan<Vector2> outline, Vector2 offset, RgbaColor ink) {
        _commands.Add(new(PixelCommandKind.FillPolygon, default, default, ink) { First = _points.Count, Count = outline.Length, Shadow = true });
        Span<Vector2> shadow = _points.Append(outline.Length);
        for (int i = 0; i < shadow.Length; i++)
            shadow[i] = outline[i] + offset;
    }

    /// <summary>
    /// A drop shadow under the shape drawn next: the outline of <paramref name="kind"/> at <paramref name="center"/> moved by
    /// <paramref name="offset"/>, as <see cref="FillShadow"/> fills it, kept as the shape until a sink needs its points.
    /// </summary>
    internal void FillShadowShape(ShapeKind kind, Vector2 center, Vector2 size, float? cornerRadius, Vector2 offset, RgbaColor ink) =>
        _commands.Add(new(PixelCommandKind.FillShadowShape, center, size, ink) {
            First = (int)kind,
            Radius = cornerRadius ?? float.NaN,
            Offset = offset,
            Shadow = true,
        });

    /// <summary>A drop shadow under the shape drawn next, filled as an offset rectangle (see <see cref="PixelCommand.Shadow"/>).</summary>
    internal void FillShadowRectangle(Vector2 min, Vector2 max, float radius, RgbaColor ink) =>
        _commands.Add(new(PixelCommandKind.FillRectangle, min, max, ink) { Radius = radius, Shadow = true });

    /// <summary>The drop shadow of an outline with no fill, under the rectangle drawn next (see <see cref="PixelCommand.Shadow"/>).</summary>
    internal void StrokeShadowRectangle(Vector2 min, Vector2 max, RgbaColor ink, float width) =>
        _commands.Add(new(PixelCommandKind.StrokeRectangle, min, max, ink) { Width = width, Shadow = true });

    internal void FillGradientPolygon(ReadOnlySpan<Vector2> points, in GeometryGradient gradient, bool multiply = false) {
        _commands.Add(new(PixelCommandKind.FillGradientPolygon, gradient.Start, gradient.End, gradient.From) { First = _points.Count, Count = points.Length, EndInk = gradient.To.Resolved, Multiply = multiply });
        _points.AddRange(points);
    }

    internal void StrokePolygon(ReadOnlySpan<Vector2> points, RgbaColor ink, float width, StrokePattern? pattern = null) =>
        Add(PixelCommandKind.StrokePolygon, points, ink, width, pattern is { IsSolid: false }, pattern);

    internal void StrokeRectangle(Vector2 min, Vector2 max, float radius, int rgb, float width, StrokePattern? pattern = null) =>
        StrokeRectangle(min, max, radius, new RgbaColor(rgb), width, pattern);

    internal void StrokeRectangle(Vector2 min, Vector2 max, float radius, RgbaColor ink, float width, StrokePattern? pattern = null) =>
        Add(new(PixelCommandKind.StrokeRectangle, min, max, ink) { Radius = radius, Width = width, Dotted = pattern is { IsSolid: false } }, pattern);

    internal void FillEllipse(Vector2 center, Vector2 radii, int rgb) => _commands.Add(new(PixelCommandKind.FillEllipse, center, radii, new(rgb)));

    internal void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) => _commands.Add(new(PixelCommandKind.FillEllipse, center, radii, ink));

    internal void StrokeEllipse(Vector2 center, Vector2 radii, int rgb, float width, StrokePattern? pattern = null) =>
        Add(new(PixelCommandKind.StrokeEllipse, center, radii, new(rgb)) { Width = width, Dotted = pattern is { IsSolid: false } }, pattern);

    internal void StrokeLine(Vector2 start, Vector2 finish, int rgb, float width, StrokePattern? pattern = null) =>
        Add(new(PixelCommandKind.StrokeLine, start, finish, new(rgb)) { Width = width, Dotted = pattern is { IsSolid: false } }, pattern);

    internal void StrokeArc(Vector2 center, Vector2 radii, float start, float sweep, int rgb, float width, StrokePattern? pattern = null) =>
        StrokeArc(center, radii, start, sweep, new RgbaColor(rgb), width, pattern);

    internal void StrokeArc(Vector2 center, Vector2 radii, float start, float sweep, RgbaColor ink, float width, StrokePattern? pattern = null) =>
        Add(new(PixelCommandKind.StrokeArc, center, radii, ink) { Start = start, Sweep = sweep, Width = width, Dotted = pattern is { IsSolid: false } }, pattern);

    internal void FillPolygon(ReadOnlySpan<Vector2> points, int rgb) => Add(PixelCommandKind.FillPolygon, points, rgb, 0, false);

    internal void StrokePolygon(ReadOnlySpan<Vector2> points, int rgb, float width, StrokePattern? pattern = null) => Add(PixelCommandKind.StrokePolygon, points, rgb, width, pattern is { IsSolid: false }, pattern);

    internal void StrokePolyline(ReadOnlySpan<Vector2> points, RgbaColor ink, float width, bool dotted, StrokePattern? pattern = null) =>
        Add(PixelCommandKind.StrokePolyline, points, ink, width, dotted, pattern);

    internal void StrokePolyline(ReadOnlySpan<Vector2> points, int rgb, float width, bool dotted) => Add(PixelCommandKind.StrokePolyline, points, rgb, width, dotted);

    /// <summary>Gives the stroke recorded last a round join, where Mermaid 13's own drawing code asks for one.</summary>
    internal void RoundLast() {
        ref PixelCommand last = ref _commands.Tail(1)[0];
        last = last with { Join = StrokeJoin.Round };
    }

    internal void StrokeBezier(ReadOnlySpan<Vector2> points, int rgb, float width, bool dotted, StrokePattern? pattern = null) =>
        Add(PixelCommandKind.StrokeBezier, points, rgb, width, dotted, pattern);

    internal void StrokeBezier(ReadOnlySpan<Vector2> points, RgbaColor ink, float width) =>
        Add(PixelCommandKind.StrokeBezier, points, ink, width, false);

    private void Add(PixelCommandKind kind, ReadOnlySpan<Vector2> points, int rgb, float width, bool dotted, StrokePattern? pattern = null) => Add(kind, points, new RgbaColor(rgb), width, dotted, pattern);

    private void Add(PixelCommandKind kind, ReadOnlySpan<Vector2> points, RgbaColor ink, float width, bool dotted, StrokePattern? pattern = null, bool multiply = false) {
        Add(new(kind, default, default, ink) { First = _points.Count, Count = points.Length, Width = width, Dotted = dotted, Multiply = multiply }, pattern);
        _points.AddRange(points);
    }

    /// <summary>
    /// Records a stroke with its pattern: none for a solid one, a pair on the command, any other in <see cref="Dashes"/>
    /// (its offset, then its lengths).
    /// </summary>
    private void Add(in PixelCommand command, StrokePattern? pattern) {
        WorkWatch.Check();
        if (pattern is not { IsSolid: false } given) {
            _commands.Add(command);
            return;
        }
        if (given.IsPair && given.Offset == 0 && given[0] >= 0 && given[1] >= 0 && given.AnimationSeconds == 0) {
            _commands.Add(command with { Pattern = (given[0], given[1]), Cap = given.Cap });
            return;
        }
        int first = _dashes.Count;
        _dashes.Add(given.Offset);
        for (int i = 0; i < given.Count; i++)
            _dashes.Add(given[i]);
        if (given.AnimationSeconds != 0)
            _dashes.Add(given.AnimationSeconds);
        _commands.Add(command with { DashList = (first, given.Count), Cap = given.Cap, Animated = given.AnimationSeconds != 0 });
    }

    /// <summary>Draws what <paramref name="inner"/> recorded here, its origin at <paramref name="offset"/>.</summary>
    internal void Include(PixelSceneBuilder inner, Vector2 offset) {
        int points = _points.Count, labels = _labels.Count, dashes = _dashes.Count;
        foreach (Vector2 point in inner._points)
            _points.Add(point + offset);
        _dashes.AddRange(inner._dashes.Span);
        foreach (GeometryLabel label in inner._labels)
            _labels.Add(label with { X = label.X + offset.X, Y = label.Y + offset.Y });
        Span<Vector2> outline = stackalloc Vector2[PixelShapes.MaxPoints];
        foreach (PixelCommand recorded in inner._commands) {
            PixelCommand command = recorded.DashList is { } list ? recorded with { DashList = (list.First + dashes, list.Count) } : recorded;
            switch (command.Kind) {
                // Its points, moved as the inner ones are.
                case PixelCommandKind.FillShadowShape:
                    Span<Vector2> shadow = outline[..PixelScene.ShadowOutline(command, outline)];
                    _commands.Add(new(PixelCommandKind.FillPolygon, default, default, command.Ink) { First = _points.Count, Count = shadow.Length, Shadow = true });
                    foreach (Vector2 point in shadow)
                        _points.Add(point + offset);
                    break;
                // Its outline, moved as the inner points are.
                case PixelCommandKind.FillRing: {
                    (double from, double to) = RingOutline.Kept(inner._points.Span.Slice(command.First, RingOutline.TurnPoints));
                    int count = RingOutline.PointCount(command.B.Y, from, to);
                    _commands.Add(new(PixelCommandKind.FillPolygon, default, default, command.Ink) { First = _points.Count, Count = count });
                    Span<Vector2> ring = _points.Append(count);
                    RingOutline.Fill(command.A, command.B.X, command.B.Y, from, to, ring);
                    for (int i = 0; i < ring.Length; i++)
                        ring[i] += offset;
                    break;
                }
                case PixelCommandKind.FillPolygon or PixelCommandKind.StrokePolygon or PixelCommandKind.StrokeBezier or PixelCommandKind.StrokePolyline:
                    _commands.Add(command with { First = command.First + points });
                    break;
                case PixelCommandKind.FillGradientPolygon:
                    _commands.Add(command with { A = command.A + offset, B = command.B + offset, First = command.First + points });
                    break;
                case PixelCommandKind.Label:
                    _commands.Add(command with { First = command.First + labels });
                    break;
                case PixelCommandKind.Image:
                    GeometryImage image = inner._images![command.First];
                    _images ??= [];
                    int index = _images.IndexOf(image);
                    if (index < 0) {
                        index = _images.Count;
                        _images.Add(image);
                    }
                    _commands.Add(command with { A = command.A + offset, B = command.B + offset, First = index });
                    break;
                case PixelCommandKind.LabelImage:
                    (_labelImages ??= []).Add(inner._labelImages![command.First]);
                    _commands.Add(command with { A = command.A + offset, B = command.B + offset, First = _labelImages.Count - 1 });
                    break;
                // A center and radii.
                case PixelCommandKind.FillEllipse or PixelCommandKind.StrokeEllipse or PixelCommandKind.StrokeArc or PixelCommandKind.FillSector:
                    _commands.Add(command with { A = command.A + offset });
                    break;
                default:
                    _commands.Add(command with { A = command.A + offset, B = command.B + offset });
                    break;
            }
        }
    }

    /// <summary>Fills the whole drawing under everything drawn so far, as a diagram's own canvas color.</summary>
    internal void Backdrop(Vector2 size, int rgb) => _commands.Insert(0, new(PixelCommandKind.FillRectangle, Vector2.Zero, size, new RgbaColor(rgb).Resolved));

    internal void Label(in GeometryLabel label) {
        _commands.Add(new(PixelCommandKind.Label, default, default, default) { First = _labels.Count });
        _labels.Add(label.Color.Rgb >> 24 == 1 ? label with { Color = label.Color with { Rgb = RgbaColor.Painted(label.Color.Rgb) } } : label);
    }

    internal PixelScene Build(float width, float height, string? title = null, string? description = null, DiagramTheme? theme = null) {
        var scene = new PixelScene([], [], [], width, height) { AuthoredTitle = title, AuthoredDescription = description, Look = theme, Chart = Chart, UseMaxWidth = UseMaxWidth, Heading = Heading };
        BuildInto(scene, width, height, adopt: true);
        scene.SetParts(this);
        return scene;
    }
}
