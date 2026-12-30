using Diagramma.Imaging;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// The layered types draw line hops where the author sets <c>lineHops</c> (Mermaid 13's shared key, off by default, D689), and
/// class laid out with <c>layout: swimlane</c> takes the swimlane engine's own default of arcs (core/src/layout/hops/style.ts).
/// </summary>
public sealed class LayeredLineHopsTests {
    private const string Edges = "  A --> D\n  A --> E\n  A --> F\n  B --> D\n  B --> E\n  B --> F\n";

    private static string Svg(string source) {
        using var context = new MermaidParserContext();
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return new ImageRenderer().RenderSvg(scene);
    }

    private static string With(string config, string header) => "---\nconfig:\n  " + config + "\n---\n" + header + "\n" + Edges;

    [Theory]
    [InlineData("flowchart TD")]
    [InlineData("stateDiagram-v2")]
    [InlineData("classDiagram")]
    public void LineHops_DrawHopsOnlyWhereTheAuthorSetsThem(string header) {
        string plain = Svg(header + "\n" + Edges);
        Assert.Equal(plain, Svg(With("lineHops: false", header)));
        string arcs = Svg(With("lineHops: true", header)), gaps = Svg(With("lineHops: gap", header));
        Assert.NotEqual(plain, arcs);
        Assert.NotEqual(plain, gaps);
        Assert.NotEqual(arcs, gaps);
    }

    [Fact]
    public void ClassLaidOutBySwimlane_HopsByDefault() {
        string plain = Svg("classDiagram\n" + Edges);
        string swimlane = Svg(With("layout: swimlane", "classDiagram"));
        // The swimlane engine lays it out, in lanes, and its default is arcs.
        Assert.NotEqual(plain, swimlane);
        Assert.Equal(swimlane, Svg("---\nconfig:\n  layout: swimlane\n  lineHops: true\n---\nclassDiagram\n" + Edges));
    }
}
