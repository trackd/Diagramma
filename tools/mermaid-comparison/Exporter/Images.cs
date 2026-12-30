using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

/// <summary>
/// Writes every diagram of a Markdown file (each <c>```mermaid</c> block) or of a folder (each <c>*.mmd</c>) as
/// images to look at: the pixel scene as SVG and PNG, and the cell scene (80 columns) as SVG, a baked high-resolution
/// PNG and a cell-mode PNG, all on a dark background. Replaces the test-suite dumps behind <c>DIAGRAMMA_IMAGING_DUMP</c>.
/// </summary>
static class Images {
    public static int Run(string input, string output) {
        List<(string Name, string Source)> diagrams = Read(input);
        if (diagrams.Count == 0) {
            Console.Error.WriteLine("No Mermaid diagrams found.");
            return 1;
        }
        Directory.CreateDirectory(output);
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Raster = new RasterOptions { Labels = RasterLabels.Bake, Background = 0x1e1e1e } };
        var cells = options with { Raster = options.Raster with { Mode = RasterMode.Cells } };
        bool failed = false;
        foreach ((string name, string source) in diagrams) {
            if (MermaidDiagram.TryArrange(source, out PixelScene? pixels, new PixelLayoutOptions { IncludeSource = false })) {
                File.WriteAllText(Path.Combine(output, name + ".svg"), renderer.RenderSvg(pixels, options));
                File.WriteAllBytes(Path.Combine(output, name + ".png"), renderer.RenderPng(pixels, options));
            } else {
                Console.Error.WriteLine($"{name}: no pixel scene");
                failed = true;
            }
            if (MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Width = 80, Now = Clock.Now })) {
                // A PNG has at least one pixel, so a diagram with no cells, as an empty `info`, has no pictures.
                if (scene.Width == 0 || scene.Height == 0)
                    continue;
                File.WriteAllText(Path.Combine(output, name + ".cells.svg"), renderer.RenderSvg(scene, options));
                File.WriteAllBytes(Path.Combine(output, name + ".cells-high.png"), renderer.RenderPng(scene, options));
                File.WriteAllBytes(Path.Combine(output, name + ".cells.png"), renderer.RenderPng(scene, cells));
            }
        }
        return failed ? 1 : 0;
    }

    private static List<(string, string)> Read(string input) {
        var diagrams = new List<(string, string)>();
        if (Directory.Exists(input)) {
            string[] files = Directory.GetFiles(input, "*.mmd");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files)
                diagrams.Add((Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)));
            return diagrams;
        }
        string text = File.ReadAllText(input).ReplaceLineEndings("\n");
        int index = 0;
        while ((index = text.IndexOf("```mermaid\n", index, StringComparison.Ordinal)) >= 0) {
            int start = index + "```mermaid\n".Length;
            int end = text.IndexOf("\n```", start, StringComparison.Ordinal);
            if (end < 0)
                break;
            diagrams.Add(($"{diagrams.Count:D2}", text[start..end]));
            index = end + 4;
        }
        return diagrams;
    }
}
