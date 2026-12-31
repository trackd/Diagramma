using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4AutomaticPortTests {
    private static string Source(string title, bool explicitPorts = false) =>
        "%%{init: {\"c4\":{\"c4ShapeInRow\":4}}}%%\nC4Container\nSystem_Boundary(app, \"" + title + "\") {\nContainerDb(api, \"API\", \"C#\")\n}\nPerson(user, \"Customer\")\n"
        + (explicitPorts ? "Rel_D" : "Rel") + "(user, api, \"Calls\")";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AutomaticPorts_UseAClearStraightColumnAndAvoidTheBoundaryTitle(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("Application");
        if (horizontal)
            source = source.Replace("C4Container\n", "C4Container\ndirection LR\n", StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref caption));
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, caption, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.Length >= 2);
        Assert.True(route.All(point => MathF.Abs(horizontal ? point.Y - route[0].Y : point.X - route[0].X) <= 0.01f),
            "Rendered: " + string.Join("; ", route) + "; planned: " + string.Join("; ", graph.Graph.Route(0).ToArray()));
        Assert.True(horizontal ? route[0].X < route[^1].X : route[0].Y < route[^1].Y);
        int group = graph.Boxes.ToList().FindIndex(box => box.Id == "app");
        float left = graph.Graph.Items[group].Center.X - (graph.Boxes[group].LabelSize.X / 2);
        float right = left + graph.Boxes[group].LabelSize.X;
        if (!horizontal)
            Assert.True(route[0].X <= left || route[0].X >= right);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BlockedSharedColumns_KeepADetourAroundTheTitle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("A long application management title that occupies the shared columns"));
        string? caption = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption));
        graph.Draw(new PixelSceneBuilder(), caption, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.Length > 2);
        int group = graph.Boxes.ToList().FindIndex(box => box.Id == "app");
        Vector2 size = graph.Boxes[group].LabelSize;
        Vector2 min = new(graph.Graph.Items[group].Center.X - (size.X / 2), graph.Graph.Items[group].Top + 8);
        for (int i = 1; i < route.Length; i++)
            Assert.False(PixelRoutes.Crosses(route[i - 1], route[i], min, min + size));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    // 13.0.0 draws Rel_D here on Rel's straight column, clear of the title.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamedSides_TakeTheLineOfAPlainRelation(bool modern) {
        Vector2[] named = Route(Source("Application", explicitPorts: true)), plain = Route(Source("Application"));
        Assert.Equal(plain, named);
        Assert.Equal(named[0].X, named[^1].X, 2);

        Vector2[] Route(string source) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            string? caption = null;
            PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref caption));
            graph.Draw(new PixelSceneBuilder(), caption, keep: true);
            Assert.Empty(document.Diagnostics.ToArray());
            return Assert.Single(graph.Drawn).Route;
        }
    }
}
