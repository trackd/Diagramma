using Diagramma.Mermaid;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Diagramma.Tests.Rendering.Painting;

/// <summary>The console redraw path: rasterize into a reused target, then Sixel-encode into a reused writer.</summary>
[Collection(SerialAllocations.Name)]
public sealed class RasterReuseTests {
    public static TheoryData<string> RedrawSources => new() {
        "flowchart TD\n A[Start] --> B{Choice}\n B -->|yes| C(Done)\n B -.-> D((Retry))",
        Flowchart(200, 4),
        "pie showData title Work\n \"Build\" : 40\n \"Test\" : 25\n \"Docs\" : 10",
        "sankey-beta\nA,B,6\nA,C,3\nB,D,2",
        "radar-beta\naxis A,B,C\ncurve a{1,2,3}\ncurve b{3,2,1}",
        "xychart\n x-axis [jan, feb, mar]\n bar [3, 5, 2]\n line [1, 4, 6]",
        "gantt\n dateFormat YYYY-MM-DD\n section Build\n Parse :a1, 2026-01-01, 3d\n Render :after a1, 2d",
        "sequenceDiagram\n Alice->>Bob: Hello\n Bob-->>Alice: Hi\n Note over Alice,Bob: done",
    };

    [Theory]
    [MemberData(nameof(RedrawSources))]
    public void RasterizeAndSixel_IntoReusedTargets_AllocatesNothing(string source) {
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        var raster = new Raster();
        using var writer = new TextBufferWriter(4096);
        Assert.Equal(0, Allocations.Measure(() => Redraw(scene, raster, writer), warmup: 256));
        Assert.Equal(scene.Rasterize(4, 8).ToSixel(0x123456), writer.ToString());
    }

    [Fact]
    public void ReusedTarget_MatchesConvenienceOverload_ForEveryPublishedExample() {
        var raster = new Raster();
        foreach (string block in PublishedBlocks()) {
            TextScene scene = MermaidDiagram.ArrangeText(block)!;
            Assert.NotNull(scene);
            foreach ((int cellWidth, int cellHeight) in (ReadOnlySpan<(int, int)>)[(4, 8), (2, 4), (10, 20)]) {
                Raster expected = scene.Rasterize(cellWidth, cellHeight);
                scene.Rasterize(cellWidth, cellHeight, raster);
                Assert.Equal(expected.Width, raster.Width);
                Assert.Equal(expected.Height, raster.Height);
                Assert.True(expected.Pixels.Span.SequenceEqual(raster.Pixels.Span), block);
                Assert.True(expected.Palette.Span.SequenceEqual(raster.Palette.Span), block);
            }
        }
    }

    [Fact]
    public void ReusedTarget_ShrinksAndDropsPaletteBetweenScenes() {
        TextScene styled = MermaidDiagram.ArrangeText("pie\n \"A\" : 1\n \"B\" : 2")!;
        TextScene plain = MermaidDiagram.ArrangeText("flowchart TD\n A --> B", new TextLayoutOptions { Width = 24 })!;
        var raster = new Raster();
        styled.Rasterize(4, 8, raster);
        Assert.False(raster.Palette.IsEmpty);
        plain.Rasterize(2, 4, raster);
        Raster expected = plain.Rasterize(2, 4);
        Assert.Equal(expected.Width * expected.Height, raster.Pixels.Length);
        Assert.True(expected.Pixels.Span.SequenceEqual(raster.Pixels.Span));
        Assert.True(raster.Palette.IsEmpty);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Redraw(TextScene scene, Raster raster, TextBufferWriter writer) {
        for (int index = 0; index < 8; index++) {
            scene.Rasterize(4, 8, raster);
            writer.Clear();
            SixelRenderer.WriteSixel(writer, raster, 0x123456);
        }
    }

    private static string Flowchart(int nodes, int perRank) {
        var builder = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i}[Node {i}]\n");
        for (int i = perRank; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i - perRank} --> N{i}\n");
        return builder.ToString();
    }

    private static IEnumerable<string> PublishedBlocks() {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n");
        int index = 0;
        while ((index = text.IndexOf("```mermaid\n", index, StringComparison.Ordinal)) >= 0) {
            int start = index + "```mermaid\n".Length;
            int end = text.IndexOf("\n```", start, StringComparison.Ordinal);
            yield return text[start..end];
            index = end + 4;
        }
    }
}
