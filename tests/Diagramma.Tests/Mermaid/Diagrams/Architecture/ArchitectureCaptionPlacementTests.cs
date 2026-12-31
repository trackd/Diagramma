using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureCaptionPlacementTests {
    [Theory]
    [InlineData("")]
    [InlineData("\nalign column a b")]
    public void TightHeadingClearance_DoesNotFallBackThroughServiceBodies(string alignment) {
        string source = "architecture-beta\ngroup g1(cloud)[Left]\ngroup g2(cloud)[Right]\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g2\na:T -- T:b" + alignment;
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line)
                continue;
            for (int part = 0; part < scene.Parts.Count; part++) {
                if (scene.Parts[part].Kind != ScenePartKind.Node)
                    continue;
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(part);
                for (int i = 1; i < area.Points!.Length; i++)
                    Assert.False(PixelRoutes.Crosses(area.Points[i - 1], area.Points[i], bounds.Min, bounds.Max));
            }
        }
    }

    [Fact]
    public void SameSideLoop_AvoidsItsOwningGroupHeadingAndIcon() {
        const string source = "architecture-beta\ngroup g(cloud)[Root]\nservice a(server)[Alpha] in g\nservice b(database)[Beta] in g\na:L -[Flow]- L:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel heading = Assert.Single(builder.Labels, label => label.Value == "Root");
        PixelScene scene = builder.Build(size.X, size.Y);
        (ScenePart Part, int Index) group = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == "g");
        Vector2 min = scene.PartBounds(group.Index).Min + new Vector2(10, 6);
        Vector2 max = new(heading.Left + heading.Width, min.Y + 30.4f);
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line)
                continue;
            for (int i = 1; i < area.Points!.Length; i++)
                Assert.False(PixelRoutes.Crosses(area.Points[i - 1], area.Points[i], min, max));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<string> Sources() => new() {
        "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\na:L -[\"Read \\\"record\\\"\"]- R:b\nalign column a b\n",
        "architecture-beta\ngroup g1(cloud)[Root]\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g1\na  : L  -[Flow]-  L : b \n",
        "architecture-beta\ngroup g1(cloud)[Left]\ngroup g2(cloud)[Right]\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g2\na {group} : L  -[Flow]-  L : b \n",
        "architecture-beta\ngroup g1(cloud)[Left]\ngroup g2(cloud)[Right]\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g2\na{group}:B -[\"Read \\\"record\\\"\"]- B:b{group}\n",
        "architecture-beta\ngroup root(cloud)[Root]\ngroup g1(cloud)[Left] in root\nservice a(server)[Alpha] in g1\nservice b(database)[Beta]\na  : T  -[\"Read\nrecord\"]-  L : b \n",
        "architecture-beta\ngroup root(cloud)[Root]\ngroup g1(cloud)[Left] in root\nservice a(server)[Alpha] in g1\nservice b(database)[Beta]\na  : T  -[\"Read\nrecord\"]-  T : b \n",
    };

    [Theory]
    [MemberData(nameof(Sources))]
    public void EdgeCaptions_AvoidServiceAndGroupTextWithoutLosingOwnership(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size));
            for (int i = 0; i < builder.Labels.Count; i++) {
                GeometryLabel label = builder.Labels[i];
                Vector2 min = new(label.Left, label.Y - (label.FontSize / 2));
                Vector2 max = new(label.Left + label.Width, label.Y + (label.FontSize / 2));
                for (int j = i + 1; j < builder.Labels.Count; j++) {
                    GeometryLabel other = builder.Labels[j];
                    Vector2 otherMin = new(other.Left, other.Y - (other.FontSize / 2));
                    Vector2 otherMax = new(other.Left + other.Width, other.Y + (other.FontSize / 2));
                    Assert.False(MathF.Min(max.X, otherMax.X) - MathF.Max(min.X, otherMin.X) > 1
                        && MathF.Min(max.Y, otherMax.Y) - MathF.Max(min.Y, otherMin.Y) > 1,
                        label.Value + " overlaps " + other.Value);
                }
            }
            PixelScene scene = builder.Build(size.X, size.Y);
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal("a", scene.Parts[edge.From].Id);
            Assert.Equal("b", scene.Parts[edge.To].Id);
            Assert.StartsWith("a", document.Text(edge.SourceSpan!.Value).ToString());
            SceneArea route = default, caption = default;
            foreach (SceneArea area in scene.PartAreas) {
                if (scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                    continue;
                if (area.Line)
                    route = area;
                else
                    caption = area;
            }
            Assert.NotNull(route.Points);
            Vector2 center = (caption.Min + caption.Max) / 2;
            Assert.True(float.IsFinite(route.Distance(center, 0.01f)));
            Assert.Equal(ScenePartKind.Edge, scene.Parts[scene.HitTest(center)].Kind);
        }
        Assert.Empty(document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Code != DiagnosticCode.MultilineString));
    }

    /// <summary>A word wider than a level line is broken, as in 13.0.0 (D507), so the label hangs under the line and not over the services at its ends.</summary>
    [Fact]
    public void WordWiderThanALevelLine_IsBroken() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("architecture-beta\n  service a(server)[A]\n  service b(database)[B]\n  a:R -[this is a very long edge label that must wrap somewhere]- L:b"));
        Assert.DoesNotContain("this is a very long", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.Equal(300, scene.GetSize().Width);
    }

    /// <summary>An empty text icon is no icon, so the service has its dashed box; one of a blank is a text icon.</summary>
    [Fact]
    public void EmptyTextIcon_IsNoIcon() {
        static string Svg(string service) {
            return SvgEncoder.EncodeToString(MermaidDiagram.Arrange("architecture-beta\n  service a" + service + "[Name]"), new RasterOptions());
        }

        Assert.Equal(Svg(""), Svg("\"\""));
        Assert.NotEqual(Svg(""), Svg("\" \""));
    }
}
