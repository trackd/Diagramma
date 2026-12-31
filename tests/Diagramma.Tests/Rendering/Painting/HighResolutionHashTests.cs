using Diagramma.Mermaid;
using System.Security.Cryptography;
using System.Text;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Painting;

/// <summary>
/// Pins high-resolution output for every fixture diagram: a SHA-256 of the pixels per fixture and option set,
/// recorded before the geometry layer was split out of the rasterizer. Any change to a pixel fails. Set
/// <c>DIAGRAMMA_UPDATE_HASHES=1</c> to rewrite <c>Fixtures/high-resolution-hashes.txt</c> after an intended change.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class HighResolutionHashTests {
    private static readonly (string Name, RasterOptions Options)[] OptionSets = [
        ("reserve", new RasterOptions()),
        ("overlay-background", new RasterOptions { Labels = RasterLabels.Overlay, Background = 0x1e1e1e, Foreground = 0xffffff }),
        ("bake-scale2", new RasterOptions { Labels = RasterLabels.Bake, CellWidth = 7, CellHeight = 14, Scale = 2 }),
        ("overlay-wide", new RasterOptions { Labels = RasterLabels.Overlay, CellWidth = 12, CellHeight = 24, LineWidth = 2.5f }),
    ];

    private static string FilePath => Path.Combine(AppContext.BaseDirectory, "Fixtures", "high-resolution-hashes.txt");

    private static IEnumerable<(string Name, TextScene Scene)> Scenes() {
        int index = 0;
        foreach (string block in ImagingSamples.FixtureBlocks()) {
            if (MermaidDiagram.TryArrangeText(block, out TextScene? scene))
                yield return ($"fixture-{index:D2}", scene);
            index++;
        }
        yield return ("flowchart-200", ImagingSamples.Parse(ImagingSamples.LargeFlowchart()));
    }

    internal static string Compute() {
        var builder = new StringBuilder();
        var raster = new RgbaRaster();
        foreach ((string name, TextScene scene) in Scenes()) {
            foreach ((string optionName, RasterOptions options) in OptionSets) {
                scene.Rasterize(raster, options);
                string hash = Convert.ToHexString(SHA256.HashData(raster.Pixels.Span))[..32];
                builder.Append(name).Append(' ').Append(optionName).Append(' ')
                    .Append(raster.Width).Append('x').Append(raster.Height).Append(' ').Append(hash).Append('\n');
            }
        }
        return builder.ToString();
    }

    [Fact]
    public void EveryFixture_MatchesTheRecordedPixels() {
        string actual = Compute();
        if (Environment.GetEnvironmentVariable("DIAGRAMMA_UPDATE_HASHES") == "1") {
            string source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures", "high-resolution-hashes.txt"));
            File.WriteAllText(source, actual);
            return;
        }
        string expected = File.ReadAllText(FilePath).ReplaceLineEndings("\n");
        Assert.Equal(expected, actual);
    }
}
