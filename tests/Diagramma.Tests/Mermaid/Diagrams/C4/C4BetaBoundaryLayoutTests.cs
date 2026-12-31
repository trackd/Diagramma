using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4BetaBoundaryLayoutTests {
    /// <summary>
    /// The pages of 13.0.0: 12 px beside an arrowhead next to a gap's outer line, relation labels on one line unless the source
    /// asks for wrapping, and a run of spaces as one.
    /// </summary>
    [Theory]
    [InlineData("c4-beta\ncontainer e2 \"A\"\ncontainer e7 \"A\"\ngroup e8 \"A\"\nsoftwareSystem e13 \"A\" {\ngroup e20 \"A\"\nperson e21 \"A\"\n}\ndeploymentNode e22 \"A\"\ne22 --> e20\ne7 <--> e13\ne21 <-- e2", 916, 591)]
    [InlineData("c4-beta\ncontainer a \"A\"\ncontainer b \"B\"\na --> b : \"LABEL\"", 541, 305)]
    [InlineData("c4-beta\ngroup a \"A\"\na --> a : \"LABEL\"", 684, 113)]
    [InlineData("---\nconfig:\n  wrap: true\n---\nc4-beta\ncontainer a \"A\"\ncontainer b \"B\"\na --> b : \"LABEL\" \"LABEL\"", 236, 401)]
    [InlineData("c4-beta\ngroup a \"spaced     out\" \"spaced     out\" \"spaced     out\"", 205, 168)]
    public void Pages_AreMermaid13s(string source, int width, int height) {
        const string label = "A label long enough that it has to wrap somewhere, or run past the box it was written for";
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source.Replace("LABEL", label, StringComparison.Ordinal))));
        Assert.Contains($"viewBox=\"0 0 {width} {height}\"", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    /// <summary>A relation's label wraps to a narrow host, and at a host's own wrap width.</summary>
    [Fact]
    public void RelationLabels_WrapForTheHost() {
        const string source = "c4-beta\ncontainer a \"A\"\ncontainer b \"B\"\na --> b : \"A label long enough that it has to wrap somewhere, or run past the box it was written for\"";
        using var context = new MermaidParserContext();
        Assert.True(Width(new PixelLayoutOptions { Width = 300 }) <= 300);
        Assert.True(Width(new PixelLayoutOptions { WrapWidth = 200 }) < 541);

        float Width(PixelLayoutOptions options) {
            return Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), options)).GetSize().Width;
        }
    }

    private static PixelGraph Drawn(string source) {
        using var context = new MermaidParserContext();
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref title));
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        return graph;
    }

    /// <summary>A relation between an element and the boundary around it reaches the frame beside the title, and moves no other element of the row.</summary>
    [Theory]
    [InlineData("a --> s : \"Report\"", true)]
    [InlineData("s --> a : \"Report\"", false)]
    public void ARelationToTheOwnBoundary_ReachesItsFrame(string relation, bool toFrame) {
        PixelGraph graph = Drawn("c4-beta container\nsoftwareSystem s \"Shop\" {\nperson a \"Anna\"\nsoftwareSystem b \"Bee\"\n}\n" + relation);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        Assert.Equal(items[0].Top, route[toFrame ? ^1 : 0].Y, 0.6f);
        Assert.Equal(items[1].Y, items[2].Y, 0.1f);
    }

    [Fact]
    public void ATitleWiderThanItsContent_StandsBesideTheLineThroughIt() {
        PixelGraph graph = Drawn("c4-beta dynamic\ngroup g \"Billing\" \"Averyveryverylongwordwithoutanyplacetobreakitanywhere\" {\ncomponent a \"Users\"\n}\ngroup b \"Audit\"\nb --> a");
        PixelGraph.Box header = graph.Boxes[0];
        float line = Assert.Single(graph.Drawn).Route[0].X;
        Assert.True(MathF.Abs(header.LabelCenter.X - line) > (header.LabelSize.X / 2) + 4, $"{header.LabelCenter.X} {header.LabelSize.X} {line}");
        Assert.True(header.LabelCenter.X - (header.LabelSize.X / 2) > graph.Graph.Items[0].Left);
    }

    [Fact]
    public void ARelationThatLeavesAtTheFoot_DoesNotWidenTheFrame() {
        const string group = "c4-beta dynamic\ngroup g \"Billing\" \"Averyveryverylongwordwithoutanyplacetobreakitanywhere\" {\ncomponent a \"Users\"\n}\ngroup b \"Audit\"\n";
        Assert.Equal(Drawn(group).Graph.Items[0].Width, Drawn(group + "a --> b").Graph.Items[0].Width);
    }

    [Fact]
    public void ALoopOnTheFrameAround_LeavesATitleInTheMiddle() {
        PixelGraph graph = Drawn("c4-beta deployment\ngroup g \"Outer\" {\ngroup a \"Billing\"\n}\na --> g\ng <--> g");
        Assert.Equal(graph.Graph.Items[1].Center.X, graph.Boxes[1].LabelCenter.X, 0.01f);
    }

    [Theory]
    [InlineData("c4-beta\ngroup g \"Work\" {\ncomponent a \"Task\"\n}\ng --> a : \"Users\"\ng --> a : \"API gateway\"")]
    [InlineData("c4-beta\ngroup g \"Work\" {\ncomponent a \"Task\"\n}\ng --> a : \"one label\"\na --> g : \"back\"")]
    public void LabelsOfRelationsWithTheOwnGroup_CoverTheirOwnLineOnly(string source) {
        LayeredGraph graph = Drawn(source).Graph;
        for (int e = 0; e < 2; e++) {
            LayeredGraph.Edge edge = graph.Edges[e];
            float own = graph.Route(e)[0].X, other = graph.Route(1 - e)[0].X, half = edge.LabelWidth / 2;
            Assert.InRange(own, edge.Label.X - half, edge.Label.X + half);
            Assert.True(MathF.Abs(other - edge.Label.X) > half, $"{edge.Label.X} {half} {other}");
        }
    }

    /// <summary>
    /// 13.0.0's own sizes: 60 px between ranks and 80 px between elements in one rank, then 24 px under the drawing a legend with a
    /// 14 px heading, 12 px rows and 12 px swatches (diagram-c4 beta/metrics.ts, beta/legend.ts).
    /// </summary>
    [Theory]
    [InlineData("---\nconfig:\n  theme: classic\n  c4beta:\n    diagramPadding: 40\n---\nc4-beta context\ntitle Ledger - System Context\nperson clerk \"Ledger Clerk\" \"Posts journal entries.\"\nsoftwareSystem ledger \"Ledger\" \"Keeps the books.\"\nclerk --> ledger : \"Posts entries using\" \"HTTPS\"", 296, 619)]
    [InlineData("c4-beta container\ncontainer 3ds \"3-D Secure\"\ncontainer api \"API\"\napi --> 3ds : \"Verifies with\"", 236, 305)]
    [InlineData("c4-beta context\nsoftwareSystem a \"Alpha\"", 236, 152)]
    [InlineData("c4-beta context\nsoftwareSystem a \"A\"\nsoftwareSystem b \"B\"", 532, 152)]
    [InlineData("c4-beta container\n  title Internet Banking\n  person customer \"Customer\" \"A customer of the bank.\"\n  softwareSystem banking \"Banking System\" {\n    container web \"Web Application\" \"Delivers the content.\" \"Java\"\n  }\n  customer --> web : \"Uses\" \"HTTPS\"", 336, 671)]
    public void SpacingAndLegend_AreMermaid13s(string source, int width, int height) => Assert.Equal((width, height), MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).GetSize());

    [Theory]
    [InlineData(0, false)]
    [InlineData(40, false)]
    [InlineData(0, true)]
    [InlineData(40, true)]
    public void ShapeMargin_PadsTheBoundarySidesAndBottomWithoutRemovingHeaderClearance(int margin, bool modern) {
        string source = "%%{init:{\"c4\":{\"c4ShapeMargin\":" + margin.ToString(CultureInfo.InvariantCulture) + "}}}%%\nc4-beta\nlegend off\ngroup g \"G\" {\ncontainer app \"App\"\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
        LayeredGraph.Item group = graph.Graph.Items[0];
        LayeredGraph.Item child = graph.Graph.Items[1];
        Assert.Equal(margin, child.Left - group.Left, 3);
        Assert.Equal(margin, group.Right - child.Right, 3);
        Assert.Equal(margin, group.Bottom - child.Bottom, 3);
        Assert.True(child.Top - group.Top > graph.Boxes[0].LabelSize.Y + 8);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Fact]
    public void EmptyBoundaries_KeepTheirHeadersInstancesAndSourceParts() {
        const string source = "c4-beta deployment\nlegend off\ngroup g \"Group\" {}\ndeploymentNode host \"Host\" \"Region\" \"Linux\" instances \"2\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(2, scene.Parts.Count);
        Assert.All(scene.Parts, part => Assert.Equal(ScenePartKind.Group, part.Kind));
        Assert.Contains(scene.Parts, part => part.Id == "g" && part.Text == "Group");
        Assert.Contains(scene.Parts, part => part.Id == "host" && part.Text == "Host\n[Linux] x2\nRegion");
        Assert.All(scene.Parts, part => Assert.Contains(part.Id, document.Text(part.SourceSpan!.Value).ToString(), StringComparison.Ordinal));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RelationWithoutALabel_HasNoTag() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("c4-beta\ncontainer a \"A\"\ncontainer b \"B\"\na <--> b", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(4, SvgEncoder.EncodeToString(scene, new RasterOptions()).Split(" rx=\"").Length - 1); // Two elements, filled and outlined.
    }

    [Theory]
    [InlineData("person", 0x08427b, 0x073b6f)]
    [InlineData("softwareSystem", 0x1168bd, 0x3c7fc0)]
    [InlineData("container", 0x296eb8, 0x3c7fc0)]
    [InlineData("component", 0x216ec8, 0x5591ce)]
    [InlineData("infrastructureNode", 0x6b6b6b, 0x5a5a5a)]
    public void LightTheme_HasMermaid13sColours(string kind, int text, int border) {
        using var context = new MermaidParserContext();
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4BetaLayout.Arrange(context.ParseReused($"c4-beta deployment\n{kind} a \"A\""), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref title));
        PixelGraph.Box box = Assert.Single(graph.Boxes);
        Assert.Equal((text, border), (box.Color, box.Stroke));
    }
}
