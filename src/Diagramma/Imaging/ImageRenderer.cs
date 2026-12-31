using Diagramma.Imaging;
namespace Diagramma;

/// <summary>How a terminal is told to show an image. SVG and PNG files have calls of their own: <see cref="ImageRenderer.WriteSvg(PixelScene, IBufferWriter{byte}, ImageOptions?, CancellationToken)"/> and <see cref="ImageRenderer.WritePng(PixelScene, IBufferWriter{byte}, ImageOptions?, CancellationToken)"/>.</summary>
public enum ImageProtocol : byte {
    /// <summary>DEC sixel (at most 256 colors; high-resolution output is quantized).</summary>
    Sixel,
    /// <summary>Kitty graphics protocol with raw RGBA or RGB pixels.</summary>
    Kitty,
    /// <summary>iTerm2 inline image (OSC 1337) around a PNG.</summary>
    ITerm2,
}

/// <summary>
/// How an <see cref="ImageRenderer"/> writes an image: the terminal's protocol, the scale and colours, the compression and the limits. New options
/// have the defaults: sixel, high-resolution rasterizer, optimal PNG compression.
/// </summary>
/// <example><code>
/// var options = new ImageOptions { Raster = RasterOptions.At(2), IndexedPng = true };
/// PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nCart --&gt; Pay");
/// File.WriteAllBytes("small.png", new ImageRenderer().RenderPng(scene, options));
/// </code></example>
public sealed record ImageOptions {
    /// <summary>What a call without options writes with.</summary>
    internal static readonly ImageOptions Default = new();

    /// <summary>What the terminal supports; SVG and PNG files do not read it.</summary>
    public ImageProtocol Protocol { get; init; }
    /// <summary>Rasterizer mode, cell size, scale, labels and colors.</summary>
    public RasterOptions Raster { get; init; } = RasterOptions.Default;
    /// <summary>PNG deflate strategy (PNG and iTerm2). <see cref="PngCompression.Stored"/> allocates nothing.</summary>
    public PngCompression Compression { get; init; }
    /// <summary>PNG scanline filters (PNG and iTerm2).</summary>
    public PngFilter Filter { get; init; }
    /// <summary>Quantize high-resolution PNGs to color type 3 instead of writing RGBA. Cell rasters are always indexed unless labels are baked.</summary>
    public bool IndexedPng { get; init; }
    /// <summary>
    /// Kitty command fields. Zero <see cref="KittyOptions.Columns"/> and <see cref="KittyOptions.Rows"/> become the scene's
    /// size in cells. Explicit dimensions scale the displayed image in the terminal; they do not reflow the scene or
    /// reduce its encoded raster dimensions. Fitting a wide diagram this way also shrinks its baked text.
    /// </summary>
    public KittyOptions Kitty { get; init; }
    /// <summary>
    /// iTerm2 fields. When width and height are both <c>auto</c>, they become the scene's size in cells. Explicit display
    /// dimensions scale the encoded image, including its baked text; they do not request another layout.
    /// </summary>
    public ITerm2Options ITerm2 { get; init; }
    /// <summary>SVG fields (the label font).</summary>
    public SvgOptions Svg { get; init; } = new();
    /// <summary>
    /// What is written: the links SVG keeps, the longest SVG (<see cref="ImageRenderer.TryRenderSvg"/>) and the largest raster
    /// (<see cref="ImageRenderer.TryRenderPng"/>). Null is <see cref="SecurityProfile.Standard"/>.
    /// </summary>
    public SecurityProfile? Security { get; init; }
}

/// <summary>
/// Writes a laid out diagram as SVG, PNG or a terminal image (sixel, kitty, iTerm2). Lay one out with
/// <see cref="MermaidDiagram.Arrange(string, PixelLayoutOptions?, CancellationToken)"/> first. A renderer keeps its memory for the next
/// drawing, so use one again where you draw often, on one thread at a time.
/// </summary>
/// <example><code>
/// var renderer = new ImageRenderer();
/// foreach (string name in new[] { "Cart", "Order" }) {
///     PixelScene scene = MermaidDiagram.Arrange($"flowchart LR\n{name} --&gt; Mail");
///     File.WriteAllBytes($"{name}.png", renderer.RenderPng(scene));
/// }
/// </code></example>
public sealed class ImageRenderer {
    private readonly Raster _cells = new();
    private readonly RgbaRaster _rgba = new();
    private readonly ColorQuantizer _quantizer = new();
    private readonly ByteBuffer _png = new(0);

    /// <summary>The RGBA raster of the last high-resolution or RGBA render; overwritten by the next one.</summary>
    internal RgbaRaster LastRgba => _rgba;

    /// <summary>
    /// Writes a drawing for a terminal, in the protocol <see cref="ImageOptions.Protocol"/> names. A drawing with no cells (a
    /// diagram that holds only a title, say) writes nothing: no protocol has an image without pixels.
    /// </summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    public void WriteTerminal(TextScene scene, IBufferWriter<char> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        Terminal(scene, output, options, options.Raster);
    }

    private void Terminal(TextScene scene, IBufferWriter<char> output, ImageOptions options, in RasterSettings raster) {
        raster.Validate();
        ThrowIfOverProfileCap(scene, options, raster);
        ThrowIfUnknown(options.Protocol);
        if (scene.Width == 0 || scene.Height == 0)
            return;
        if (UsesCellRaster(raster) && options.Protocol != ImageProtocol.Kitty) {
            // The established path, byte-identical to Raster.ToSixel; iTerm2 wraps the indexed PNG of the same cells.
            scene.Rasterize(raster.PixelCellWidth, raster.PixelCellHeight, _cells, raster.Background);
            if (options.Protocol == ImageProtocol.Sixel) {
                SixelRenderer.WriteSixel(output, _cells, raster.Foreground);
                return;
            }
            WriteCellITerm2(output, options, raster, _cells, _png, scene.Width, scene.Height);
            return;
        }
        scene.Paint(raster, _rgba);
        Encode(output, options, raster, _rgba, _quantizer, _png, scene.Width, scene.Height);
    }

    /// <summary>Writes an SVG document (UTF-8): the high-resolution geometry as vector shapes and labels as text.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    /// <exception cref="MermaidException">
    /// The SVG is longer than the <see cref="SecurityProfile.MaxOutputLength"/> of <see cref="ImageOptions.Security"/> or of the profile
    /// the scene was laid out under. The output then holds a part of the document: discard it.
    /// </exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "A renderer's calls are all instance calls.")]
    public void WriteSvg(TextScene scene, IBufferWriter<byte> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        EncodeSvg(scene, options, options.Raster, Limited(output, scene.Security, options.Security));
    }

    /// <summary>Writes a PNG file.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scene has no cells: there is nothing to draw, and a PNG has at least one pixel.</exception>
    public void WritePng(TextScene scene, IBufferWriter<byte> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        Png(scene, output, options, options.Raster);
    }

    private void Png(TextScene scene, IBufferWriter<byte> output, ImageOptions options, in RasterSettings raster, string? source = null) {
        raster.Validate();
        ThrowIfOverProfileCap(scene, options, raster);
        if (scene.Width == 0 || scene.Height == 0)
            throw new ArgumentOutOfRangeException(nameof(scene), "The diagram has nothing to draw, and a PNG has at least one pixel.");
        if (UsesCellRaster(raster)) {
            scene.Rasterize(raster.PixelCellWidth, raster.PixelCellHeight, _cells, raster.Background);
            PngEncoder.Encode(output, _cells, PngOptions(options, raster, source));
            return;
        }
        scene.Paint(raster, _rgba);
        EncodePng(options, raster, _rgba, _quantizer, output, source);
    }

    /// <summary>Renders a terminal protocol to a new string.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The text to write to the terminal as it is.</returns>
    public string RenderTerminal(TextScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            WriteTerminal(scene, output, options, cancellationToken);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Renders a PNG file to a new array.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scene has no cells: there is nothing to draw, and a PNG has at least one pixel.</exception>
    public byte[] RenderPng(TextScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        var output = new ByteBuffer(4096);
        WritePng(scene, output, options, cancellationToken);
        return output.ToArray();
    }

    /// <summary>Renders an SVG document to a new string.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The SVG document.</returns>
    public string RenderSvg(TextScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using var output = new Utf8Chunks();
        WriteSvg(scene, output, options, cancellationToken);
        return output.ToString();
    }

    /// <summary>
    /// Writes an arranged diagram for a terminal, in the protocol <see cref="ImageOptions.Protocol"/> names. Pixel layouts are always high resolution with baked labels, and
    /// by default take the columns they cover, keeping their proportions.
    /// </summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    public void WriteTerminal(PixelScene scene, IBufferWriter<char> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        RasterSettings host = options.Raster, raster = scene.Themed(host);
        if (scene.Cells is not null) {
            // As every other path of an arranged diagram: with its theme's colors, if it has a theme.
            Terminal(scene.Cells, output, options, raster);
            return;
        }
        host.Validate();
        ThrowIfOverProfileCap(scene, options, host);
        ThrowIfUnknown(options.Protocol);
        int columns = (scene.GetSize(raster).Width + raster.PixelCellWidth - 1) / raster.PixelCellWidth;
        scene.Paint(raster, _rgba);
        Encode(output, options, raster, _rgba, _quantizer, _png, columns, 0);
    }

    /// <summary>
    /// Writes an image that is drawn already as sixel, kitty or iTerm2: the one place a protocol is chosen. Kitty and iTerm2
    /// take <paramref name="columns"/> when the options name no size of their own, and <paramref name="rows"/> when it is
    /// not zero; with zero rows the terminal keeps the image's proportions.
    /// </summary>
    internal static void Encode(IBufferWriter<char> output, ImageOptions options, in RasterSettings raster, RgbaRaster image, ColorQuantizer quantizer, ByteBuffer png,
        int columns, int rows) {
        switch (options.Protocol) {
            case ImageProtocol.Sixel:
                SixelRenderer.WriteSixel(output, quantizer.Quantize(image, raster.QuantizerMatte), raster.Foreground);
                return;
            case ImageProtocol.Kitty: {
                KittyOptions kitty = options.Kitty;
                if (kitty.Columns == 0 && kitty.Rows == 0)
                    kitty = kitty with { Columns = columns, Rows = rows };
                KittyEncoder.Write(output, image, kitty);
                return;
            }
            case ImageProtocol.ITerm2:
                png.Clear();
                EncodePng(options, raster, image, quantizer, png);
                WriteITerm2(output, png.Span, options.ITerm2, columns, rows);
                return;
            default:
                ThrowIfUnknown(options.Protocol);
                return;
        }
    }

    private static void WriteITerm2(IBufferWriter<char> output, ReadOnlySpan<byte> png, ITerm2Options iterm, int columns, int rows) {
        if (iterm.Width.Unit == ITerm2Unit.Auto && iterm.Height.Unit == ITerm2Unit.Auto)
            iterm = iterm with { Width = ITerm2Size.Cells(columns), Height = rows == 0 ? iterm.Height : ITerm2Size.Cells(rows) };
        ITerm2Encoder.Write(output, png, iterm);
    }

    internal static void ThrowIfUnknown(ImageProtocol protocol) {
        if (protocol > ImageProtocol.ITerm2)
            throw new ArgumentOutOfRangeException(nameof(protocol));
    }

    /// <summary>Writes an arranged diagram as an SVG document (UTF-8).</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    /// <exception cref="MermaidException">
    /// The SVG is longer than the <see cref="SecurityProfile.MaxOutputLength"/> of <see cref="ImageOptions.Security"/> or of the profile
    /// the scene was laid out under. The output then holds a part of the document: discard it.
    /// </exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "A renderer's calls are all instance calls.")]
    public void WriteSvg(PixelScene scene, IBufferWriter<byte> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        if (scene.Cells is { } cells) {
            // As every other path of an arranged diagram: with its theme's colors, if it has a theme.
            EncodeSvg(cells, options, scene.Themed(options.Raster), Limited(output, cells.Security, options.Security), scene.IdPrefix, scene.Source);
            return;
        }
        EncodeSvg(scene, options, options.Raster, Limited(output, scene.Security, options.Security));
    }

    /// <summary>Writes an arranged diagram as a PNG file.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="output">Where to write.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>. An output then holds a part of the drawing: discard it.</param>
    /// <inheritdoc cref="RenderPng(PixelScene, ImageOptions?, CancellationToken)" path="/exception"/>
    public void WritePng(PixelScene scene, IBufferWriter<byte> output, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(output);
        options ??= ImageOptions.Default;
        RasterSettings host = options.Raster, raster = scene.Themed(host);
        if (scene.Cells is { } cells) {
            Png(cells, output, options, raster, scene.Source);
            return;
        }
        host.Validate();
        ThrowIfOverProfileCap(scene, options, host);
        scene.Paint(raster, _rgba);
        EncodePng(options, raster, _rgba, _quantizer, output, scene.Source);
    }

    /// <summary>Renders an arranged diagram as a terminal protocol to a new string.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The text to write to the terminal as it is.</returns>
    public string RenderTerminal(PixelScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            WriteTerminal(scene, output, options, cancellationToken);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Renders an arranged diagram as a PNG file to a new array.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <exception cref="MermaidException">
    /// The raster would exceed <see cref="PixelScene.MaxRasterPixels"/>. A diagram from text a host does not trust can ask for that
    /// (its arrange reports <see cref="DiagnosticCode.RasterTooLarge"/>); <see cref="TryRenderPng"/> does not throw.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A cell layout has nothing to draw, and a PNG has at least one pixel.</exception>
    public byte[] RenderPng(PixelScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        var output = new ByteBuffer(4096);
        WritePng(scene, output, options, cancellationToken);
        return output.ToArray();
    }

    /// <summary>
    /// Renders an arranged diagram as a PNG file, or returns false with no PNG when the raster would exceed
    /// <see cref="PixelScene.MaxRasterPixels"/> (<see cref="PixelScene.CanRasterize(out int, out int, RasterOptions?)"/>), or when a cell layout has nothing to draw: a
    /// PNG has at least one pixel. The SVG of such a diagram is still drawn.
    /// </summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="png">The PNG file.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether there is a PNG.</returns>
    public bool TryRenderPng(PixelScene scene, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out byte[]? png, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        options ??= ImageOptions.Default;
        if (scene.Cells is { } cells && (cells.Width == 0 || cells.Height == 0) || !scene.CanRasterize(out int width, out int height, options.Raster) || (long)width * height > SecurityProfile.RasterCap(scene.Security, options.Security)) {
            png = null;
            return false;
        }
        png = RenderPng(scene, options, cancellationToken);
        return true;
    }

    /// <summary>Renders an arranged diagram as an SVG document to a new string.</summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The SVG document.</returns>
    /// <exception cref="MermaidException">
    /// The SVG is longer than <see cref="ImageOptions.Security"/>'s <see cref="SecurityProfile.MaxOutputLength"/>; <see cref="TryRenderSvg"/>
    /// returns false instead.
    /// </exception>
    public string RenderSvg(PixelScene scene, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        return TryRenderSvg(scene, out string? svg, options, cancellationToken) ? svg : throw MermaidException.TooLarge(SecurityProfile.SvgTooLong);
    }

    /// <summary>
    /// Renders an arranged diagram as an SVG document, or returns false with none when it is longer, in UTF-8 bytes, than
    /// <see cref="ImageOptions.Security"/>'s <see cref="SecurityProfile.MaxOutputLength"/>.
    /// </summary>
    /// <param name="scene">The arranged diagram.</param>
    /// <param name="svg">The document.</param>
    /// <param name="options">The size, the colours and the rest of the image; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>Whether there is an SVG.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "A renderer's calls are all instance calls.")]
    public bool TryRenderSvg(PixelScene scene, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? svg, ImageOptions? options = null, CancellationToken cancellationToken = default) {
        using WorkWatch.Scope watch = WorkWatch.Begin(cancellationToken);
        ArgumentNullException.ThrowIfNull(scene);
        options ??= ImageOptions.Default;
        using var output = new Utf8Chunks();
        if (scene.Cells is { } cells)
            EncodeSvg(cells, options, scene.Themed(options.Raster), output, scene.IdPrefix, scene.Source);
        else
            EncodeSvg(scene, options, options.Raster, output);
        if (output.Length > SecurityProfile.OutputCap(scene.Security, options.Security)) {
            svg = null;
            return false;
        }
        svg = output.ToString();
        return true;
    }

    private static void EncodeSvg(TextScene scene, ImageOptions options, in RasterSettings raster, IBufferWriter<byte> output, string? id = null, string? source = null) =>
        SvgEncoder.Encode(output, scene, raster, Svg(options, id), source);

    private static void EncodeSvg(PixelScene scene, ImageOptions options, in RasterSettings raster, IBufferWriter<byte> output) =>
        SvgEncoder.Encode(output, scene, raster, Svg(options, scene.IdPrefix));

    /// <summary>The SVG options under the writer's profile, with the id that the layout named when they name none.</summary>
    private static SvgOptions Svg(ImageOptions options, string? id) {
        SvgOptions svg = options.Security is { } security ? security.Apply(options.Svg) : options.Svg;
        return id is null || !string.IsNullOrEmpty(svg.IdPrefix) ? svg : svg with { IdPrefix = id };
    }

    /// <summary>The host's writer itself when no profile limits the SVG, so that an unlimited one costs nothing more.</summary>
    private static IBufferWriter<byte> Limited(IBufferWriter<byte> output, SecurityProfile? scene, SecurityProfile? writer) =>
        SecurityProfile.OutputCap(scene, writer) is var cap and < long.MaxValue ? new LimitedBufferWriter(output, cap) : output;

    /// <summary>A raster over the profile's cap, which may be lower than <see cref="PixelScene.MaxRasterPixels"/>, is refused as one over that is.</summary>
    internal static void ThrowIfOverProfileCap(PixelScene scene, ImageOptions options, in RasterSettings raster) {
        if (options.Security is not { } security || security.MaxRasterPixels >= PixelScene.MaxRasterPixels)
            return;
        if (scene.CanRasterize(raster, out int width, out int height) && (long)width * height > security.MaxRasterPixels)
            throw MermaidException.TooLarge("Diagram raster exceeds the security profile's pixel cap.");
    }

    /// <summary>The same for a cell scene, whose raster is its cells times the cell size in every mode.</summary>
    private static void ThrowIfOverProfileCap(TextScene scene, ImageOptions options, in RasterSettings raster) {
        if (options.Security is not { } security || security.MaxRasterPixels >= PixelScene.MaxRasterPixels)
            return;
        if ((long)scene.Width * raster.PixelCellWidth * ((long)scene.Height * raster.PixelCellHeight) > security.MaxRasterPixels)
            throw MermaidException.TooLarge("Diagram raster exceeds the security profile's pixel cap.");
    }

    /// <summary>Writes a cell raster as iTerm2's image: its indexed PNG, on the scene's columns and rows unless the options name a size.</summary>
    internal static void WriteCellITerm2(IBufferWriter<char> output, ImageOptions options, in RasterSettings raster, Raster cells, ByteBuffer png, int columns, int rows) {
        png.Clear();
        PngEncoder.Encode(png, cells, PngOptions(options, raster));
        WriteITerm2(output, png.Span, options.ITerm2, columns, rows);
    }

    private static PngOptions PngOptions(ImageOptions options, in RasterSettings raster, string? source = null) => new() {
        Compression = options.Compression,
        Filter = options.Filter,
        Foreground = raster.Foreground,
        Background = raster.Background < 0 ? null : raster.Background,
        Source = source,
    };

    /// <summary>Writes an image that is drawn already.</summary>
    internal static void EncodePng(ImageOptions options, in RasterSettings raster, RgbaRaster image, ColorQuantizer quantizer, IBufferWriter<byte> output, string? source = null) {
        if (options.IndexedPng)
            PngEncoder.Encode(output, quantizer.Quantize(image, raster.QuantizerMatte), PngOptions(options, raster, source));
        else
            PngEncoder.Encode(output, image, PngOptions(options, raster, source));
    }

    /// <summary>Whether a cell scene is drawn by the cell rasterizer, whose image is indexed.</summary>
    internal static bool UsesCellRaster(in RasterSettings raster) =>
        raster.Mode == RasterMode.Cells && raster.Labels != RasterLabels.Bake;
}
