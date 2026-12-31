using System.Globalization;
using System.Text.Json;
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

/// <summary>
/// The two outputs of one arranged diagram, for png-check.mjs: reads <c>[{ "id", "source" }]</c> and writes, per case
/// that arranges, <c>&lt;n&gt;.svg</c> and <c>&lt;n&gt;.png</c> (n is the case's index) from the same pixel scene with
/// the same raster options, plus <c>cases.json</c>: <c>[{ "id", "n", "width", "height", "background", "svgBytes",
/// "pngBytes" }]</c>, or <c>"skipped"</c> with the reason. The theme decides the background, as in every other mode.
/// </summary>
internal static class PngCases {
    public static int Run(string input, string output, int scale, DiagramTheme theme) {
        using FileStream stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        Directory.CreateDirectory(output);
        using var context = new MermaidParserContext();
        using FileStream file = File.Create(Path.Combine(output, "cases.json"));
        using var writer = new Utf8JsonWriter(file);
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Raster = new RasterOptions { Scale = scale } };
        PixelLayoutOptions layout = Clock.Layout with { DefaultTheme = theme };
        writer.WriteStartArray();
        int n = -1;
        foreach (JsonElement entry in cases.RootElement.EnumerateArray()) {
            n++;
            writer.WriteStartObject();
            writer.WriteString("id"u8, entry.GetProperty("id").GetString());
            writer.WriteNumber("n"u8, n);
            try {
                MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString() ?? string.Empty);
                _ = MermaidDiagram.TryArrange(document, out PixelScene? scene, layout);
                if (scene is null) {
                    writer.WriteString("skipped"u8, document.HasErrors ? "errors" : "no pixel scene");
                }
                else if (scene.Cells is not null) {
                    writer.WriteString("skipped"u8, "cell scene");
                }
                else if (!renderer.TryRenderPng(scene, out byte[]? png, options)) {
                    writer.WriteString("skipped"u8, "raster too large");
                }
                else {
                    string svg = renderer.RenderSvg(scene, options);
                    string name = n.ToString(CultureInfo.InvariantCulture);
                    File.WriteAllText(Path.Combine(output, name + ".svg"), svg);
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), png);
                    (int width, int height) = scene.GetSize(options.Raster);
                    writer.WriteNumber("width"u8, width);
                    writer.WriteNumber("height"u8, height);
                    writer.WriteNumber("background"u8, scene.Theme?.Background.Rgb ?? options.Raster.Background?.Rgb ?? -1);
                    writer.WriteNumber("svgBytes"u8, System.Text.Encoding.UTF8.GetByteCount(svg));
                    writer.WriteNumber("pngBytes"u8, png.Length);
                }
            }
            catch (Exception exception) {
                writer.WriteString("crash"u8, exception.GetType().Name + ": " + exception.Message);
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        return 0;
    }
}
