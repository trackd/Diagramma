using System.Numerics;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

public sealed class JsonChainAlignmentTests {
    [Theory]
    [InlineData("json\ndirection LR\n{\"child\":{\"first\":1,\"second\":2}}", false)]
    [InlineData("json\ndirection RL\n{\"child\":{\"first\":1,\"second\":2}}", true)]
    [InlineData("yaml\ndirection LR\nchild: {first: 1, second: 2}", false)]
    [InlineData("yaml\ndirection RL\nchild: {first: 1, second: 2}", true)]
    [InlineData("json\n{\"before\":0,\"child\":{\"before\":0,\"nested\":{\"leaf\":42},\"after\":1},\"after\":1}", false)]
    public void HorizontalChains_JoinOwningRowsToHeadersWithOneStraightSegment(string source, bool reverse) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
        Assert.NotEmpty(routes);
        foreach (SceneArea route in routes) {
            Vector2[] points = route.Points!;
            Assert.Equal(2, points.Length);
            Assert.Equal(points[0].Y, points[1].Y, 3);
            Assert.True(reverse ? points[1].X < points[0].X : points[1].X > points[0].X);
            ScenePart edge = scene.Parts[route.Part];
            (Vector2 Min, Vector2 Max) sourceBounds = scene.PartBounds(edge.From);
            Assert.Equal((sourceBounds.Min.Y + sourceBounds.Max.Y) / 2, points[0].Y, 3);
            // The part is named by its path; its header by its key, as in Mermaid 13.
            string path = scene.Parts[edge.To].Text!, key = path[(path.LastIndexOf('.') + 1)..];
            GeometryLabel header = builder.Labels.Last(l => l.Value == key); // the key in its row, then the header
            Assert.Equal(header.Y, points[1].Y, 3);
        }
    }

    [Theory]
    [InlineData("LR")]
    [InlineData("RL")]
    public void TallStyledChains_NormalizeBoundsWithoutClippingTablesOrLabels(string direction) {
        string source = "%%{init: {\"themeVariables\":{\"dropShadow\":\"drop-shadow(4px 5px 0px #123456)\"}}}%%\njson\ndirection " + direction
            + "\n{\"before\":\"top\",\"child\":{\"nested\":{\"leaf\":42},\"after\":\"bottom\"},\"after\":\"last\"}\nstyle child font-size:24px,line-height:2";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        (int Width, int Height) size = scene.GetSize();
        foreach (SceneArea area in scene.PartAreas) {
            Assert.InRange(area.Min.X, 0, size.Width);
            Assert.InRange(area.Min.Y, 0, size.Height);
            Assert.InRange(area.Max.X, 0, size.Width);
            Assert.InRange(area.Max.Y, 0, size.Height);
        }
        foreach (GeometryLabel label in builder.Labels.Where(l => !string.IsNullOrEmpty(l.Value))) {
            Assert.InRange(label.Left, 0, size.Width);
            Assert.InRange(label.Left + label.Width, 0, size.Width);
            Assert.InRange(label.Y - (label.LineHeight / 2), 0, size.Height);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Height);
        }
        Assert.All(scene.PartAreas.ToArray().Where(area => area.Line), area => Assert.Equal(2, area.Points!.Length));
    }

    [Fact]
    public void LongChain_PooledPlacementKeepsEveryLinkStraight() {
        string source = "json\n" + string.Concat(Enumerable.Repeat("{\"n\":", 130)) + "1" + new string('}', 130);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { MaxDepth = 160 }));
        SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
        Assert.Equal(129, routes.Length);
        Assert.All(routes, area => {
            Assert.Equal(2, area.Points!.Length);
            // Some thousand pixels down, a float has no third decimal.
            Assert.Equal(area.Points[0].Y, area.Points[1].Y, 2);
        });
    }

    [Fact]
    public void BranchesAndAliasCycles_KeepTheirRelationshipsAndNonOverlappingTables() {
        foreach (string source in new[] {
            "json\n{\"a\":{\"nested\":{\"leaf\":1}},\"b\":{\"leaf\":2}}",
            "yaml\nroot: &r\n  child:\n    leaf: 1\n    back: *r",
        }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(3, scene.PartAreas.ToArray().Count(area => area.Line));
            SceneArea[] tables = scene.PartAreas.ToArray().Where(area => !area.Line && scene.Parts[area.Part].From < 0).ToArray();
            Assert.True(tables.Length >= 3);
            for (int i = 0; i < tables.Length; i++) {
                for (int j = i + 1; j < tables.Length; j++) {
                    Assert.False(Vector2.Min(tables[i].Max, tables[j].Max).X > Vector2.Max(tables[i].Min, tables[j].Min).X &&
                        Vector2.Min(tables[i].Max, tables[j].Max).Y > Vector2.Max(tables[i].Min, tables[j].Min).Y);
                }
            }

            foreach (ScenePart? edge in scene.Parts.Where(p => p.Kind == ScenePartKind.Edge)) {
                Assert.InRange(edge.From, 0, scene.Parts.Count - 1);
                Assert.InRange(edge.To, 0, scene.Parts.Count - 1);
                Assert.NotNull(edge.SourceSpan);
            }
        }
    }
}
