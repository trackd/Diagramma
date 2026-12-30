using System.Buffers;
using Diagramma.Imaging;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Mermaid;

/// <summary>Draws and writes the diagram that a builder holds. Every builder has these calls. Text given to one is literal: it can never become Mermaid syntax.</summary>
/// <remarks>
/// Builders are mutable and belong to one thread at a time, like <see cref="StringBuilder"/>. Every output can be asked for more
/// than once, and the diagram can grow in between.
/// </remarks>
/// <example><code>
/// MermaidBuilder diagram = MermaidDiagram.Flowchart().Title("Order").Path("Cart", "Pay");
/// File.WriteAllText("order.mmd", diagram.ToMermaid());
/// File.WriteAllText("order.svg", diagram.ToSvg());
/// </code></example>
public abstract class MermaidBuilder {
    [ThreadStatic] private static MermaidParserContext? t_context;

    private protected MermaidBuilder(string keyword, SourceSyntax syntax) : this(new MermaidSource(keyword, syntax)) { }

    /// <summary>A second view of the same diagram, with other methods.</summary>
    private protected MermaidBuilder(MermaidSource source) => Source = source;

    private protected MermaidSource Source { get; }

    /// <summary>The container that elements added here stand in; zero for the diagram itself.</summary>
    private protected int Container { get; init; }

    /// <summary>The end of the sentence that says how to add an element that is used but missing.</summary>
    private protected virtual string Missing => "first.";

    /// <summary>Why the diagram cannot be written yet; null if it can.</summary>
    private protected virtual string? Incomplete => null;

    /// <summary>Writes what stands before the first element.</summary>
    private protected virtual void Start() { }

    /// <summary>Writes the end of the innermost block.</summary>
    private protected virtual void Close(byte kind) { }

    /// <summary>
    /// Sets the title drawn with the diagram. In C#, <see cref="MermaidBuilderExtensions.Title"/> does the same and keeps a chain going.
    /// </summary>
    /// <param name="title">The title.</param>
    public void SetTitle(string title) {
        ArgumentNullException.ThrowIfNull(title);
        Source.SetTitle(title);
    }

    /// <summary>
    /// Replaces the diagram's Mermaid settings, which are written as the <c>config</c> of its front matter. In C#,
    /// <see cref="MermaidBuilderExtensions.Settings"/> does the same and keeps a chain going.
    /// </summary>
    /// <param name="settings">The settings, or null for none.</param>
    public void SetSettings(MermaidSettings? settings) => Source.SetSettings(settings);

    /// <summary>
    /// Adds Mermaid source as written, for a feature the builder does not have. It is not checked or escaped, so never pass
    /// untrusted text. A sequence diagram gets it at this point of the script, the other diagrams after their last statement.
    /// In C#, <see cref="MermaidBuilderExtensions.Raw"/> does the same and keeps a chain going.
    /// </summary>
    /// <param name="source">The Mermaid source.</param>
    public void AddRaw(string source) {
        ArgumentNullException.ThrowIfNull(source);
        WriteRaw(source);
    }

    private protected virtual void WriteRaw(string source) => SourceWriter.Raw(Source.Tail, source);

    internal void CloseScope(int depth, byte kind) {
        if (Source.Depth != depth)
            throw new InvalidOperationException("End each block once, the innermost first.");
        Close(kind);
    }

    /// <summary>Empties the builder and keeps its memory, so that the next diagram of about the same size needs no more.</summary>
    /// <remarks>The settings stay. Parts of the diagram, such as a subgraph kept in a variable, are gone with it.</remarks>
    /// <exception cref="InvalidOperationException">This is only a part of a diagram.</exception>
    public void Clear() {
        if (Container != 0)
            throw new InvalidOperationException("Clear the diagram itself, not a part of it.");
        Source.Clear();
        Start();
    }

    /// <summary>Writes the diagram as Mermaid text.</summary>
    /// <returns>The Mermaid text.</returns>
    /// <exception cref="InvalidOperationException">An edge, a link or a style names something that was never added, a group is empty, or a block is still open. The message says which.</exception>
    public string ToMermaid() {
        ThrowIfIncomplete();
        return Source.ToText(Missing);
    }

    /// <summary>The Mermaid source, as <see cref="ToMermaid"/> gives it.</summary>
    /// <inheritdoc cref="ToMermaid" path="/exception"/>
    public override string ToString() => ToMermaid();

    /// <summary>Writes the Mermaid source to a buffer, without creating a string.</summary>
    /// <param name="destination">Where to write.</param>
    /// <inheritdoc cref="ToMermaid" path="/exception"/>
    public void WriteTo(IBufferWriter<char> destination) {
        ArgumentNullException.ThrowIfNull(destination);
        TextBufferWriter output = Write();
        try {
            destination.Write(output.WrittenSpan);
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Writes the Mermaid source to a file, the console or another writer, without creating a string.</summary>
    /// <param name="destination">Where to write.</param>
    /// <inheritdoc cref="ToMermaid" path="/exception"/>
    public void WriteTo(TextWriter destination) {
        ArgumentNullException.ThrowIfNull(destination);
        TextBufferWriter output = Write();
        try {
            destination.Write(output.WrittenSpan);
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Lays out the diagram for images and SVG, to draw it more than once or to find its parts.</summary>
    /// <param name="theme">
    /// The colours and fonts. They win over a theme in the diagram's settings; when null, the settings' theme is used, or else
    /// that of <paramref name="layout"/>, or else Mermaid's own look.
    /// </param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The laid out drawing, which an <see cref="ImageRenderer"/> writes as a file.</returns>
    /// <exception cref="MermaidException">Raw source is invalid, or the diagram exceeds a layout limit. The message quotes the line of the written source.</exception>
    /// <exception cref="InvalidOperationException">An edge, a link or a style names something that was never added, a group is empty, or a block is still open. The message says which.</exception>
    public PixelScene Arrange(DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) =>
        ArrangeWith(Options(theme, width, layout), cancellationToken);

    private PixelScene ArrangeWith(in LayoutSettings options, CancellationToken cancellationToken) {
        using Layout.WorkWatch.Scope watch = Layout.WorkWatch.Begin(cancellationToken);
        TextBufferWriter output = Write();
        try {
            if (SceneParser.RefusedForPixels(output.WrittenSpan.Length, options.Security))
                throw MermaidException.From(output.ToString(), [SceneParser.Refusal(DiagnosticCode.SourceOverSecurityLimit, output.WrittenSpan.Length, options.Security)]);
            MermaidDocument document = (t_context ??= new MermaidParserContext()).Parse(output.WrittenSpan);
            return SceneParser.Arrange(document, options)
                ?? throw MermaidException.From(output.ToString(), document.Diagnostics);
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>Draws the diagram as an SVG document, within the links and the length that the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <inheritdoc cref="Arrange" path="/param"/>
    /// <returns>The SVG document.</returns>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    public string ToSvg(DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using PixelScene.Once once = new(ArrangeWith(Options(theme, width, layout) with { DrawnOnce = true }, cancellationToken));
        return new ImageRenderer().RenderSvg(once.Scene, new ImageOptions { Security = layout?.Security }, cancellationToken);
    }

    /// <summary>
    /// Writes the SVG of <see cref="ToSvg"/> as UTF-8 to a buffer, such as an <see cref="ArrayBufferWriter{T}"/>, without a string in between. A diagram that
    /// cannot be drawn throws before anything is written, but an SVG that turns out longer than the profile allows, or a cancellation, throws halfway: the
    /// output then holds a part of the SVG. A buffer can be cleared. The pipe of a web response can't take it back, so fill a buffer first there.
    /// </summary>
    /// <param name="output">Where to write.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="Arrange"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    public void WriteSvg(IBufferWriter<byte> output, DiagramTheme? theme = null, float? width = null, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(output);
        using PixelScene.Once once = new(ArrangeWith(Options(theme, width, layout) with { DrawnOnce = true }, cancellationToken));
        new ImageRenderer().WriteSvg(once.Scene, output, new ImageOptions { Security = layout?.Security }, cancellationToken);
    }

    /// <summary>Draws the diagram as a PNG image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="theme">The colours and fonts, as for <see cref="Arrange"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="scale">How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. The limits on its size hold for the picture at this scale.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The bytes of the PNG file.</returns>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not above 0 and at most 8.</exception>
    public byte[] ToPng(DiagramTheme? theme = null, float? width = null, float scale = 1, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        var options = new ImageOptions { Raster = RasterOptions.At(scale), Security = layout?.Security };
        using PixelScene.Once once = new(ArrangeWith(Options(theme, width, layout) with { DrawnOnce = true, ForPicture = true }, cancellationToken));
        return new ImageRenderer().RenderPng(once.Scene, options, cancellationToken);
    }

    /// <summary>Writes the PNG of <see cref="ToPng"/> to a buffer, as <see cref="WriteSvg"/> writes an SVG.</summary>
    /// <param name="output">Where to write.</param>
    /// <param name="theme">The colours and fonts, as for <see cref="Arrange"/>.</param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="scale">How many times larger the picture is: above 0 and at most 8, where 2 is right for a screen of high resolution. The limits on its size hold for the picture at this scale.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <inheritdoc cref="ToPng" path="/exception"/>
    public void WritePng(IBufferWriter<byte> output, DiagramTheme? theme = null, float? width = null, float scale = 1, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(output);
        var options = new ImageOptions { Raster = RasterOptions.At(scale), Security = layout?.Security };
        using PixelScene.Once once = new(ArrangeWith(Options(theme, width, layout) with { DrawnOnce = true, ForPicture = true }, cancellationToken));
        new ImageRenderer().WritePng(once.Scene, output, options, cancellationToken);
    }

    /// <summary>Draws the diagram as text that a terminal shows as an image, no larger than the <see cref="PixelLayoutOptions.Security"/> of <paramref name="layout"/> allows.</summary>
    /// <param name="theme">
    /// The colours and fonts. They win over a theme in the diagram's settings; when null, the settings' theme is used, or else
    /// that of <paramref name="layout"/>, or else Mermaid's own look.
    /// </param>
    /// <param name="width">The width in pixels to fit into, above 0, for the types that can; when null, that of <paramref name="layout"/>.</param>
    /// <param name="protocol">What the terminal supports: sixel, kitty or iTerm2.</param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The text to write to the terminal as it is.</returns>
    /// <inheritdoc cref="Arrange" path="/exception"/>
    public string ToTerminal(DiagramTheme? theme = null, float? width = null, ImageProtocol protocol = ImageProtocol.Sixel, PixelLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using PixelScene.Once once = new(ArrangeWith(Options(theme, width, layout) with { DrawnOnce = true, ForPicture = true }, cancellationToken));
        return new ImageRenderer().RenderTerminal(once.Scene, new ImageOptions { Protocol = protocol, Security = layout?.Security }, cancellationToken);
    }

    /// <summary>Draws the diagram as terminal text: box drawing in cells, as Mermaid 13's text output.</summary>
    /// <param name="width">The columns to fit into, at least 8; when null, those of <paramref name="layout"/>, 80 by default.</param>
    /// <param name="charset">
    /// The glyphs: Unicode box drawing or ASCII. When null, the diagram's own <c>ascii.charset</c> setting, or else Unicode.
    /// </param>
    /// <param name="layout">Everything else about the layout; the defaults when null.</param>
    /// <param name="cancellationToken">Stops the work while it runs, which then throws an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The drawing, its rows separated by <c>\n</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The width is less than 8.</exception>
    /// <exception cref="MermaidException">Raw source is invalid, over a limit, or Diagramma cannot draw it as cells.</exception>
    /// <inheritdoc cref="ToMermaid" path="/exception"/>
    public string ToText(int? width = null, CellCharset? charset = null, TextLayoutOptions? layout = null, CancellationToken cancellationToken = default) {
        using Layout.WorkWatch.Scope watch = Layout.WorkWatch.Begin(cancellationToken);
        layout ??= TextLayoutOptions.Default;
        int columns = width ?? layout.Width;
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 8, nameof(width));
        TextBufferWriter output = Write();
        try {
            if (SceneParser.Refused(output.WrittenSpan.Length, layout.Security) is { } limit)
                throw MermaidException.From(output.ToString(), [SceneParser.Refusal(limit, output.WrittenSpan.Length, layout.Security)]);
            MermaidDocument document = (t_context ??= new MermaidParserContext()).Parse(output.WrittenSpan);
            if (!SceneParser.TryArrange(document, columns, layout.Culture, layout.Now, layout.Security, out TextScene? scene))
                throw MermaidException.From(output.ToString(), document.Diagnostics);
            return charset is { } chosen ? scene!.ToText(chosen) : scene!.ToText();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    /// <summary>The layout for an output: the theme and the width given here go before the options' own.</summary>
    internal static LayoutSettings Options(DiagramTheme? theme, float? width, PixelLayoutOptions? layout) {
        if (width is { } pixels && !(float.IsFinite(pixels) && pixels > 0))
            throw new ArgumentOutOfRangeException(nameof(width), width, LayoutSettings.WidthRule);
        LayoutSettings options = layout;
        options = options with { Width = width ?? options.Width };
        // A theme given here wins over one in the source; otherwise the source's own theme still replaces the default.
        return theme is not null ? options with { Theme = DiagramTheme.ForLayout(theme), ReadsSourceTheme = false } : options;
    }

    private void ThrowIfIncomplete() {
        if (Incomplete is { } message)
            throw new InvalidOperationException(message);
    }

    private TextBufferWriter Write() {
        ThrowIfIncomplete();
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Source.WriteTo(output, Missing);
            return output;
        }
        catch {
            TextBufferWriter.Return(output);
            throw;
        }
    }
}

/// <summary>What every diagram builder can be given. These are extension methods so that a chain keeps the builder's own type.</summary>
public static class MermaidBuilderExtensions {
    /// <summary>Sets the title drawn with the diagram.</summary>
    public static TBuilder Title<TBuilder>(this TBuilder builder, string title) where TBuilder : MermaidBuilder {
        ArgumentNullException.ThrowIfNull(builder);
        builder.SetTitle(title);
        return builder;
    }

    /// <summary>Replaces the diagram's Mermaid settings, which are written as the <c>config</c> of its front matter.</summary>
    /// <param name="builder">The diagram.</param>
    /// <param name="settings">The settings, or null for none.</param>
    public static TBuilder Settings<TBuilder>(this TBuilder builder, MermaidSettings? settings) where TBuilder : MermaidBuilder {
        ArgumentNullException.ThrowIfNull(builder);
        builder.SetSettings(settings);
        return builder;
    }

    /// <summary>
    /// Adds Mermaid source as written, for a feature the builder does not have. It is not checked or escaped, so never pass
    /// untrusted text. A sequence diagram gets it at this point of the script, the other diagrams after their last statement.
    /// </summary>
    public static TBuilder Raw<TBuilder>(this TBuilder builder, string source) where TBuilder : MermaidBuilder {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddRaw(source);
        return builder;
    }
}
