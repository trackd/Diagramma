using System.Reflection;
using System.Text;
using Diagramma.Mermaid.Syntax;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using SharpFuzz;

// libFuzzer hands raw bytes; they are read as UTF-8 with replacement, as a host reading a file would.
// Every stage a host runs: parse, cells, arrange, SVG and, within 4 MP, PNG. Any exception is a finding: libFuzzer
// records the input. Stack overflow and fail-fast end the process, which libFuzzer also records.
// A source with an image in it (`<img` or `![`) is arranged and drawn again with ImageLabels on, through a resolver that throws
// when a label image's URL that the image check (SvgLinks.CheckImage, Mermaid 13's checkImageUrl) refuses reaches it.
// Nothing from the instrumented library runs before Run: its coverage map is set up there, and instrumented code that runs
// earlier throws NullReferenceException. The renderer and the options are made on the first input.
ImageRenderer? renderer = null;
ImageOptions? options = null;
PixelLayoutOptions? layout = null, imageOptions = null;
Fuzzer.LibFuzzer.Run(bytes => {
    renderer ??= new ImageRenderer();
    if (imageOptions is null) {
        options = new ImageOptions { Svg = new SvgOptions { CssVariables = true } };
        layout = new PixelLayoutOptions { DataAst = true };
        imageOptions = layout with { ImageLabels = true, ImageResolver = new CheckingResolver() };
    }
    string source = Encoding.UTF8.GetString(bytes);
    using var context = new MermaidParserContext();
    var document = context.Parse(source);
    if (MermaidDiagram.TryArrangeText(document, out TextScene? text))
        _ = text.ToText();
    Draw(document, layout);
    if (source.Contains("<img", StringComparison.OrdinalIgnoreCase) || source.Contains("![", StringComparison.Ordinal))
        Draw(document, imageOptions);
});

void Draw(MermaidDocument document, PixelLayoutOptions? layout) {
    if (!MermaidDiagram.TryArrange(document, out PixelScene? scene, layout))
        return;
    _ = renderer!.RenderSvg(scene, options);
    if (scene.CanRasterize(out int width, out int height, options!.Raster) && (long)width * height <= 4_194_304)
        _ = renderer.RenderPng(scene, options);
}

/// <summary>
/// Answers a 1-pixel image for every other URL, so PNG draws label images, and throws when a label image's URL (asked for with an
/// empty span) is one the image check refuses or would change. Flowchart image metadata comes with its span, as written.
/// </summary>
sealed class CheckingResolver : IDiagramImageResolver {
    // SvgLinks.CheckImage(url, relativeOnly, hosts): the library's own type of a host list has no name here.
    private static readonly MethodInfo s_checkImage = typeof(PixelScene).Assembly.GetType("Diagramma.Imaging.Svg.SvgLinks", true)!
        .GetMethod("CheckImage", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly byte[] s_pixel = [0x20, 0x40, 0x80, 0xFF];
    private int _count;

    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
        image = default;
        if (span.Length == 0 && s_checkImage.Invoke(null, [reference.ToString(), false, null]) as string != reference.ToString())
            throw new InvalidOperationException($"A refused image URL reached the resolver: {reference.ToString()}");
        if (_count++ % 2 != 0)
            return false;
        image = new GeometryImage(1, 1, s_pixel);
        return true;
    }
}
