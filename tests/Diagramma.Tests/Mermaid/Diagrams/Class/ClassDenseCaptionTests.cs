using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassDenseCaptionTests {
    [Theory]
    [InlineData(false, false, "BT")]
    [InlineData(true, false, "BT")]
    [InlineData(false, true, "BT")]
    [InlineData(true, true, "BT")]
    [InlineData(false, false, "TB")]
    [InlineData(true, false, "TB")]
    [InlineData(false, true, "TB")]
    [InlineData(true, true, "TB")]
    // Mermaid 13 moves a crossed title along its band inside the namespace's side padding, never widening the namespace for it
    // (core/src/layout/layered/titles.ts clearTitles: "Routes and sizes do not change").
    public void OccupiedTitleBand_KeepsTheNamespaceItsMembersWidth(bool modern, bool nested, string direction) {
        const string title = "Application Services";
        const string group = "namespace N[\"" + title + "\"] { class A\nclass B\nclass C }";
        string edges = direction == "BT" ? "A --> X\nB --> Y\nC --> Z" : "X --> A\nY --> B\nZ --> C";
        string source = "classDiagram\ndirection " + direction + "\n" + (nested ? "namespace Outer { " + group + " }" : group) + "\n" + edges;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        GeometryLabel[] captions = builder.Labels.Where(label => label.Value is title or "Application" or "Services").ToArray();
        Assert.Equal(title, string.Join(' ', captions.Select(label => label.Value)));
        foreach ((Vector2[] Route, Vector2[] Curve) drawing in graph.Drawn)
            Assert.All(drawing.Route, point => Assert.InRange(MathF.Abs(point.X - drawing.Route[0].X), 0, 0.01f));
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == title);
        Assert.Equal(group, document.Text(part.SourceSpan!.Value).ToString());
        // class.padding's 16 on each side of the members, the title no wider: nothing is reserved beside them.
        (Vector2 Min, Vector2 Max) frame = scene.PartBounds(scene.Parts.ToList().IndexOf(part));
        float left = float.MaxValue, right = float.MinValue;
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind == ScenePartKind.Node && scene.Parts[i].Text is "A" or "B" or "C") {
                (Vector2 Min, Vector2 Max) member = scene.PartBounds(i);
                left = MathF.Min(left, member.Min.X);
                right = MathF.Max(right, member.Max.X);
            }
        }
        Assert.InRange(left - frame.Min.X, 15, 17);
        Assert.InRange(frame.Max.X - right, 15, 17);
        Assert.All(captions, caption => Assert.True(caption.Left >= frame.Min.X && caption.Left + caption.Width <= frame.Max.X));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrossingRelationships_UseAnInteriorCaptionGap(bool modern) {
        const string group = "namespace N[\"Core\"] { class A\nclass B\nclass C }";
        const string source = "classDiagram\ndirection BT\n" + group + "\nA --> X\nB --> Y\nC --> Z";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        GeometryLabel caption = Assert.Single(builder.Labels, label => label.Value == "Core");
        Vector2 min = new(caption.Left, caption.Y - (caption.LineHeight / 2)), max = min + new Vector2(caption.Width, caption.LineHeight);
        // Include the caption backing, which must not erase a clear relationship.
        min.X -= 4;
        max.X += 4;
        Assert.True(graph.Drawn.Min(drawing => drawing.Route[0].X) < min.X);
        Assert.True(graph.Drawn.Max(drawing => drawing.Route[0].X) > max.X);
        foreach ((Vector2[] Route, Vector2[] Curve) drawing in graph.Drawn) {
            Assert.All(drawing.Route, point => Assert.InRange(MathF.Abs(point.X - drawing.Route[0].X), 0, 0.01f));
            for (int segment = 1; segment < drawing.Route.Length; segment++) {
                Vector2 start = drawing.Route[segment - 1], end = drawing.Route[segment];
                if (MathF.Max(start.Y, end.Y) > min.Y && MathF.Min(start.Y, end.Y) < max.Y) {
                    Assert.True(start.X < min.X || start.X > max.X,
                        $"Caption backing {min}..{max} intersects vertical route at X={start.X}.");
                }
            }
        }
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal(group, document.Text(part.SourceSpan!.Value).ToString());
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge))
            Assert.Contains(document.Text(edge.SourceSpan!.Value).ToString(), new[] { "A --> X", "B --> Y", "C --> Z" });
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
