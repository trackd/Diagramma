using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

/// <summary>The titles of composite blocks, and the equal rows of a grid.</summary>
public sealed class BlockTitleTests {
    private static (PixelScene Scene, PixelSceneBuilder Builder) Arrange(string source, bool modern, float? available = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(BlockLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = available }, null, out PixelSceneBuilder? builder, out Vector2 size),
            string.Join("; ", document.Diagnostics.ToArray().Select(static d => d.Code.ToString())));
        return (builder.Build(size.X, size.Y), builder);
    }

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) =>
        scene.PartBounds(Assert.Single(scene.Parts.Select(static (part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index);

    private static (Vector2 Min, Vector2 Max) Bounds(GeometryLabel label) =>
        (new(label.Left, label.Y - (label.LineHeight / 2)), new(label.Left + label.Width, label.Y + (label.LineHeight / 2)));

    private static bool Overlaps((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) =>
        a.Min.X < b.Max.X && a.Max.X > b.Min.X && a.Min.Y < b.Max.Y && a.Max.Y > b.Min.Y;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Titles_StandCenteredAboveTheBlocks_NestedOnesToo(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder) actual = Arrange("block-beta\nblock:outer[\"Outer title\"]\ncolumns 2\na[\"A\"]\nblock:inner[\"Inner title\"]\nb[\"B\"] c[\"C\"]\nend\nend\na --> inner\na --> c", modern);
        foreach ((string title, string group, string[] blocks) in new[] { ("Outer title", "outer", new[] { "a", "inner" }), ("Inner title", "inner", ["b", "c"]) }) {
            (Vector2 Min, Vector2 Max) label = Bounds(Assert.Single(actual.Builder.Labels, label => label.Value == title));
            (Vector2 Min, Vector2 Max) box = Bounds(actual.Scene, group);
            Assert.Equal((box.Min.X + box.Max.X) / 2, (label.Min.X + label.Max.X) / 2, 1);
            Assert.True(label.Min.Y >= box.Min.Y && label.Min.X >= box.Min.X && label.Max.X <= box.Max.X);
            Assert.All(blocks, id => Assert.True(label.Max.Y <= Bounds(actual.Scene, id).Min.Y));
            // No connection runs through the title.
            foreach (SceneArea area in actual.Scene.PartAreas.ToArray().Where(area => area.Line && actual.Scene.Parts[area.Part].Kind == ScenePartKind.Edge))
                Assert.False(float.IsFinite(area.Distance((label.Min + label.Max) / 2, (label.Max.Y - label.Min.Y) / 2)), $"{title} is crossed");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WideTitle_WidensItsBlockAndKeepsEveryWord(bool modern) {
        const string title = "A title that is a great deal wider than the single small block below it and must wrap";
        foreach (float? available in (float?[])[null, 160]) {
            (PixelScene Scene, PixelSceneBuilder Builder) actual = Arrange($"block-beta\ncolumns 2\nblock:g[\"{title}\"]\na\nend\nx", modern, available);
            GeometryLabel[] lines = [.. actual.Builder.Labels.Where(static label => label.Value is not "a" and not "x")];
            Assert.Equal(title, string.Join(' ', lines.Select(static line => line.Value)));
            (Vector2 Min, Vector2 Max) box = Bounds(actual.Scene, "g");
            foreach (GeometryLabel line in lines) {
                (Vector2 Min, Vector2 Max) bounds = Bounds(line);
                Assert.True(bounds.Min.X >= box.Min.X && bounds.Max.X <= box.Max.X && bounds.Min.Y >= box.Min.Y);
                Assert.False(Overlaps(bounds, Bounds(actual.Scene, "a")) || Overlaps(bounds, Bounds(actual.Scene, "x")));
            }
        }
    }

    [Fact]
    public void BlocksWithoutATitle_GetNoRoomForOne() {
        (PixelScene Scene, PixelSceneBuilder Builder) plain = Arrange("block-beta\nblock:g\na\nend", true);
        (PixelScene Scene, PixelSceneBuilder Builder) titled = Arrange("block-beta\nblock:g[\"T\"]\na\nend", true);
        Assert.Single(plain.Builder.Labels);
        Assert.True(Bounds(plain.Scene, "g").Max.Y - Bounds(plain.Scene, "g").Min.Y < Bounds(titled.Scene, "g").Max.Y - Bounds(titled.Scene, "g").Min.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rows_AreEquallyTall(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder) actual = Arrange("block-beta\ncolumns 3\na[\"Start\"]:2 b{\"Choice\"}\nblock:g[\"Group\"]\nc((\"C\")) d[(\"Store\")]\nend\ne[\"Tall<br/>text<br/>here<br/>and<br/>here<br/>and here\"] f", modern);
        float Height(string id) {
            return Bounds(actual.Scene, id).Max.Y - Bounds(actual.Scene, id).Min.Y;
        }

        Assert.All((string[])["e", "f", "g"], id => Assert.Equal(Height("a"), Height(id), 1));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(40)]
    public void Cells_ShowEveryTitle(int width) {
        string cells = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("block-beta\nblock:outer[\"Outer\"]\nblock:inner[\"Inner\"]\na\nend\nend", new TextLayoutOptions { Width = width })).ToText();
        Assert.Contains("Outer", cells, StringComparison.Ordinal);
        Assert.Contains("Inner", cells, StringComparison.Ordinal);
        Assert.Contains("a", cells, StringComparison.Ordinal);
    }

    [Fact]
    public void Cells_MoveTheBlocksBelowALongTitle() {
        string cells = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("block-beta\nblock:g[\"one<br/>two<br/>three<br/>four<br/>five\"]\nblockA\nend", new TextLayoutOptions { Width = 60 })).ToText();
        int last = -1;
        foreach (string text in (string[])["one", "two", "three", "four", "five", "blockA"]) {
            int at = cells.IndexOf(text, StringComparison.Ordinal);
            Assert.True(at > last, $"{text} is missing or out of order:\n{cells}");
            last = at;
        }
    }

    [Fact]
    public void TitleOfARedefinedComposite_IsDrawn() {
        foreach (string later in (string[])["g[\"Later\"]", "g[(\"Later\")]"]) {
            (PixelScene Scene, PixelSceneBuilder Builder) actual = Arrange($"block-beta\nblock:g\na\nend\n{later}", true);
            (Vector2 Min, Vector2 Max) label = Bounds(Assert.Single(actual.Builder.Labels, static label => label.Value == "Later"));
            Assert.False(Overlaps(label, Bounds(actual.Scene, "a")));
        }
    }
}
