using System.Text;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using static Diagramma.Layout.GraphLayout;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>
/// The search steps an architecture drawing may take (<see cref="PixelRouter.SearchWork"/>): 4,000 random edges took minutes to route.
/// Counted, not timed, so that these pass or fail alike on every machine.
/// </summary>
public class ArchitectureRouteBudgetTests {
    private static string Source(int services, int edges, string label = "") {
        var source = new StringBuilder("architecture-beta\n");
        for (int i = 0; i < services; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"service s{i}(server)[S]\n");
        uint seed = 1;
        // The high bits: the low ones of this generator repeat every few numbers.
        int Next(int n) => (int)((seed = (seed * 1103515245) + 12345) >> 16) % n;
        for (int i = 0; i < edges; i++) {
            int a = Next(services), b = Next(services);
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"s{a}:{"LRTB"[Next(4)]} -{label}- {"LRTB"[Next(4)]}:s{(a == b ? (b + 1) % services : b)}\n");
        }
        return source.ToString();
    }

    private static (long Steps, long Limit, bool Warned, int Edges) Draw(string source, SecurityProfile? security = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelRouter.SearchWork.t_taken = 0;
        PixelScene? scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { Security = security ?? SecurityProfile.Standard });
        Assert.NotNull(scene);
        int edges = 0;
        foreach (ScenePart part in scene.Parts)
            edges += part.Kind == ScenePartKind.Edge ? 1 : 0;
        return (PixelRouter.SearchWork.t_taken, PixelRouter.SearchWork.Limit, document.Diagnostics.ToArray().Any(static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes), edges);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[label]")]
    public void MoreEdgesThanTheStepsRoute_AreAllDrawnWithAWarning(string label) {
        long before = Router.t_renderSteps;
        Router.t_renderSteps = Router.RenderSteps / 20;
        try {
            (long steps, long limit, bool warned, int edges) = Draw(Source(100, 1000, label));
            Assert.Equal(limit, steps);
            Assert.True(warned);
            Assert.Equal(1000, edges);
        }
        finally {
            Router.t_renderSteps = before;
        }
    }

    [Fact]
    public void OrdinaryDrawing_TakesFewStepsAndNoWarning() {
        (long steps, long limit, bool warned, _) = Draw(Source(40, 40));
        Assert.InRange(steps, 1, limit / 20);
        Assert.False(warned);
    }

    [Fact]
    public void ProfileWithADeadline_HasTheSmallerShare() {
        // Strict's share of the steps without its two seconds, which a loaded machine may take.
        (long steps, long limit, bool warned, int edges) = Draw(Source(100, 2400), SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) });
        Assert.InRange(steps, limit / 4, limit / 3);
        Assert.True(warned);
        Assert.Equal(2400, edges);
    }

    private static string Swimlane() {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 6; lane++) {
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"subgraph L{lane}\n");
            for (int i = lane; i < 90; i += 6)
                source.Append(System.Globalization.CultureInfo.InvariantCulture, $"s{i}[S]\n");
            source.Append("end\n");
        }
        for (int i = 0; i < 200; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"s{i * 7 % 90} --> s{((i * 13) + 5) % 90}\n");
        return source.ToString();
    }

    private static string Block(int blocks, int edges, string link = "-->") {
        var source = new StringBuilder("block-beta\ncolumns 8\n");
        for (int i = 0; i < blocks; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"b{i}[\"B\"]\n");
        for (int i = 0; i < edges; i++)
            source.Append(System.Globalization.CultureInfo.InvariantCulture, $"b{i * 7 % blocks} {link} b{((i * 13) + 5) % blocks}\n");
        return source.ToString();
    }

    /// <summary>The same share for a block diagram, which has twice the steps.</summary>
    [Fact]
    public void BlockUnderADeadline_HasTheSmallerShare() {
        // Labelled links, whose labels take most of the steps.
        (long steps, long limit, bool warned, int edges) = Draw(Block(1000, 250, "-- \"a label\" -->"), SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) });
        Assert.Equal(2 * limit / 13 * 4, steps);
        Assert.True(warned);
        Assert.Equal(250, edges);
    }

    /// <summary>Text: the links of a swimlane and a block diagram are searched for in the cells, within the steps of every text render.</summary>
    [Theory]
    [InlineData("swimlane")]
    [InlineData("block")]
    public void TextUnderADeadline_HasFewerSteps(string type) {
        string source = type == "block" ? Block(400, 250) : Swimlane();
        using var context = new MermaidParserContext();
        MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 160 });
        Assert.InRange(Router.Spent, Router.StrictRenderSteps + 1, Router.RenderSteps);
        MermaidDiagram.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = 160, Security = SecurityProfile.Standard with { Deadline = TimeSpan.FromMinutes(5) } });
        // The searches' own are gone; the last layout, with plain links, may leave some of what is held back for it, which is up to a third.
        Assert.InRange(Router.Spent, Router.StrictRenderSteps * 2 / 3, Router.StrictRenderSteps);
    }

    /// <summary>An architecture diagram in text searches for nothing: its links take the free lanes between the services, so no budget applies.</summary>
    [Fact]
    public void ArchitectureText_TakesNoSteps() {
        using var context = new MermaidParserContext();
        Assert.NotNull(MermaidDiagram.ArrangeText(context.Parse(Source(12, 20)), new TextLayoutOptions { Width = 160 }));
        Assert.Equal(0, Router.Spent);
    }
}
