using System.Globalization;
using System.Text;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Layout;

/// <summary>
/// The search steps a render under <c>layout: compass</c> may take (<see cref="CompassWork"/>), counted rather than timed: 1,500 nodes in
/// groups with 2,000 links took over 20 seconds to route.
/// </summary>
public sealed class CompassWorkTests {
    private static string Source(string header, int nodes, int groups, int links, Func<int, int, string> link) {
        var source = new StringBuilder("---\nconfig:\n  layout: compass\n---\n").Append(header).Append('\n');
        (string open, string close) = header.StartsWith("state", StringComparison.Ordinal) ? ("state g{0} {{", "}") : ("subgraph g{0}", "end");
        for (int g = 0; g < groups; g++) {
            source.AppendFormat(CultureInfo.InvariantCulture, open, g).Append('\n');
            for (int i = 0; i < nodes / groups; i++)
                source.Append(header.StartsWith("state", StringComparison.Ordinal) ? "state n" : "n").Append(CultureInfo.InvariantCulture, $"{(g * (nodes / groups)) + i}\n");
            source.Append(close).Append('\n');
        }
        uint seed = 1;
        // The high bits: the low ones of this generator repeat every few numbers.
        int Next(int n) => (int)((seed = (seed * 1103515245) + 12345) >> 16) % n;
        for (int i = 0; i < links; i++) {
            int a = Next(nodes), b = Next(nodes);
            source.Append(link(a, a == b ? (b + 1) % nodes : b)).Append('\n');
        }
        return source.ToString();
    }

    private static string Flow(int nodes, int groups, int links) => Source("flowchart TD", nodes, groups, links, static (a, b) => string.Create(CultureInfo.InvariantCulture, $"n{a} --> n{b}"));

    private static (long Steps, bool Warned, int Edges) Draw(string source, float? width = null, SecurityProfile? security = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelRouter.SearchWork.t_taken = 0;
        PixelScene? scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { AvailableWidth = width, Security = security });
        Assert.NotNull(scene);
        int edges = 0;
        foreach (ScenePart part in scene.Parts)
            edges += part.Kind == ScenePartKind.Edge ? 1 : 0;
        return (PixelRouter.SearchWork.t_taken, document.Diagnostics.ToArray().Any(static diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes), edges);
    }

    // At 380 the drawing is arranged again, tighter: both arrangements take from one budget.
    [Theory]
    [InlineData(null)]
    [InlineData(380f)]
    public void MoreLinksThanTheStepsRoute_AreAllDrawnWithAWarning(float? width) {
        long before = GraphLayout.Router.t_renderSteps;
        GraphLayout.Router.t_renderSteps = GraphLayout.Router.RenderSteps / 20;
        try {
            (long steps, bool warned, int edges) = Draw(Flow(300, 6, 600), width);
            Assert.Equal(PixelRouter.SearchWork.Limit, steps);
            Assert.True(warned);
            Assert.Equal(600, edges);
        }
        finally {
            GraphLayout.Router.t_renderSteps = before;
        }
    }

    [Fact]
    public void StatesInComposites_ShareTheBudget() {
        long before = GraphLayout.Router.t_renderSteps;
        GraphLayout.Router.t_renderSteps = GraphLayout.Router.RenderSteps / 20;
        try {
            (long steps, bool warned, _) = Draw(Source("stateDiagram-v2", 300, 6, 600, static (a, b) => string.Create(CultureInfo.InvariantCulture, $"n{a} --> n{b}")));
            Assert.Equal(PixelRouter.SearchWork.Limit, steps);
            Assert.True(warned);
        }
        finally {
            GraphLayout.Router.t_renderSteps = before;
        }
    }

    [Fact]
    public void OrdinaryDrawing_TakesFewStepsAndNoWarning() {
        (long steps, bool warned, _) = Draw(Flow(60, 4, 80));
        Assert.InRange(steps, 1, PixelRouter.SearchWork.Limit / 20);
        Assert.False(warned);
    }

    [Fact]
    public void ProfileWithADeadline_HasTheSmallerShare() {
        // Strict's share of the steps without its two seconds, which a loaded machine may take.
        (long steps, bool warned, _) = Draw(Flow(300, 6, 900), security: SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) });
        Assert.InRange(steps, PixelRouter.SearchWork.Limit / 4, PixelRouter.SearchWork.Limit / 3);
        Assert.True(warned);
    }
}
