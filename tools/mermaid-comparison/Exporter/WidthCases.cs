using System.Text.Json;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

/// <summary>
/// The SVG of each case in the light and the dark theme at each available width, for render-faults.mjs: reads
/// <c>[{ "id", "source" }]</c> and writes one JSON line per different drawing, in the order of the cases:
/// <c>{ "n", "theme", "widths": [0, 1200], "svg" }</c> (n is the case's index, a width of 0 is none), or
/// <c>{ "n", "theme", "width", "crash" }</c>. A case that does not arrange writes nothing. The word
/// <c>places</c> among the widths adds the place of every part (<c>data-part</c>), which look.mjs reads.
/// </summary>
static class WidthCases {
    public static int Run(string input, string output, string widthList, int threads) {
        List<float> widths = [];
        bool places = false;
        foreach (string part in widthList.Split(',')) {
            if (part == "places") {
                places = true;
                continue;
            }
            if (!float.TryParse(part, System.Globalization.CultureInfo.InvariantCulture, out float width) || !float.IsFinite(width) || width < 0) {
                Console.Error.WriteLine($"Not a width: {part}.");
                return 2;
            }
            widths.Add(width);
        }
        using var stream = File.OpenRead(input);
        using var cases = JsonDocument.Parse(stream);
        string[] sources = [.. cases.RootElement.EnumerateArray().Select(entry => entry.GetProperty("source").GetString() ?? string.Empty)];
        string[] lines = new string[sources.Length];
        Parallel.For(0, sources.Length, new ParallelOptions { MaxDegreeOfParallelism = threads },
            () => (Context: new MermaidParserContext(), Renderer: new ImageRenderer()),
            (n, _, state) => {
                lines[n] = Draw(n, sources[n], widths, places, state.Context, state.Renderer);
                return state;
            },
            state => state.Context.Dispose());
        using var writer = new StreamWriter(output);
        foreach (string line in lines)
            writer.Write(line);
        return 0;
    }

    private static string Draw(int n, string source, List<float> widths, bool places, MermaidParserContext context, ImageRenderer renderer) {
        var result = new System.Text.StringBuilder();
        foreach (var (name, theme) in ((string, DiagramTheme)[])[("light", DiagramTheme.Mermaid13), ("dark", DiagramTheme.Mermaid13Dark)]) {
            List<(string Svg, List<float> Widths)> drawn = [];
            foreach (float width in widths) {
                try {
                    MermaidDocument document = context.Parse(source);
                    PixelScene? scene = document.HasErrors ? null : MermaidDiagram.Arrange(document,
                        new PixelLayoutOptions { Theme = theme, Now = Clock.Now, AvailableWidth = width > 0 ? width : null });
                    if (scene is null || scene.Cells is not null)
                        continue;
                    string svg = renderer.RenderSvg(scene, new ImageOptions { Svg = new() { DataAst = places } });
                    if (drawn.Find(entry => entry.Svg == svg).Widths is { } same)
                        same.Add(width);
                    else
                        drawn.Add((svg, [width]));
                } catch (Exception exception) {
                    result.Append(JsonSerializer.Serialize(new { n, theme = name, width, crash = exception.GetType().Name + ": " + exception.Message })).Append('\n');
                }
            }
            foreach (var (svg, at) in drawn)
                result.Append(JsonSerializer.Serialize(new { n, theme = name, widths = at, svg })).Append('\n');
        }
        return result.ToString();
    }
}
