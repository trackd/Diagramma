using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialImaging.Name)]
public sealed class EventModelingDataWidthTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowData_WrapsWithoutLosingBlankLinesIndentationOrSourceHits(bool modern) {
        string value = new('W', 100);
        string source = "eventmodeling\ntf 1 ui Shop.Start [[D]]\ndata D {\nfirst\n\n  " + value + "\nlast\n}";
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        Assert.True(actual.Size.X < baseline.Size.X - 100);
        Assert.True(actual.Size.Y > baseline.Size.Y);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        GeometryLabel first = Assert.Single(actual.Drawing.Labels, label => label.Value == "first");
        GeometryLabel[] lines = actual.Drawing.Labels.Where(label => IsValue(label.Value)).ToArray();
        Assert.Equal(value, string.Concat(lines.Select(label => label.Value)));
        Assert.True(lines[0].Y - first.Y >= first.LineHeight * 1.99f);
        Assert.True(lines[0].Left > first.Left);
        Assert.All(lines, label => Assert.Equal(first.Left + (lines[0].Left - first.Left), label.Left, 3));
        Assert.All(lines, label => Assert.Equal(first.FontSize, label.FontSize));
        int node = Enumerable.Range(0, actual.Scene.Parts.Count).Single(index => actual.Scene.Parts[index].Kind == ScenePartKind.Node);
        (Vector2 min, Vector2 max) = actual.Scene.PartBounds(node);
        Assert.Equal(node, actual.Scene.HitTest((min + max) / 2, 0));
        Assert.All(lines, label => Assert.True(label.Left >= min.X && label.Left + label.Width <= max.X));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedData_UsesEachLaneHeaderBudget(bool modern) {
        string value = new('W', 100);
        string source = "eventmodeling\ntf 1 ui Shop.First [[D]]\ntf 2 ui " + new string('W', 40)
            + ".Second [[D]]\ndata D {\n" + value + "\n}";
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 600);
        int[] nodes = [.. Enumerable.Range(0, actual.Scene.Parts.Count).Where(index => actual.Scene.Parts[index].Kind == ScenePartKind.Node)];
        Assert.Equal(2, nodes.Length);
        (Vector2 Min, Vector2 Max) first = actual.Scene.PartBounds(nodes[0]);
        (Vector2 Min, Vector2 Max) second = actual.Scene.PartBounds(nodes[1]);
        Assert.True(second.Max.X - second.Min.X < first.Max.X - first.Min.X - 100);
        foreach (int node in nodes) {
            (Vector2 Min, Vector2 Max) bounds = actual.Scene.PartBounds(node);
            GeometryLabel[] lines = actual.Drawing.Labels.Where(label => IsValue(label.Value) && label.Y > bounds.Min.Y && label.Y < bounds.Max.Y).ToArray();
            Assert.Equal(value, string.Concat(lines.Select(label => label.Value)));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoomyDataBudget_KeepsNaturalSvg(bool modern) {
        string source = "eventmodeling\ntf 1 ui Shop.Start [[D]]\ndata D {\n" + new string('W', 100) + "\n}";
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 2000);
        Assert.Equal(SvgEncoder.EncodeToString(baseline.Scene, new RasterOptions()), SvgEncoder.EncodeToString(actual.Scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowData_PreservesJoinedGraphemes(bool modern) {
        const string grapheme = "\U0001f469\u200d\U0001f4bb";
        string value = string.Concat(Enumerable.Repeat(grapheme, 30));
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render("eventmodeling\ntf 1 ui Shop.Start [[D]]\ndata D {\n" + value + "\n}", modern, 300);
        GeometryLabel[] lines = actual.Drawing.Labels.Where(label => label.Value.Contains(grapheme, StringComparison.Ordinal)).ToArray();
        Assert.True(lines.Length > 1);
        Assert.Equal(value, string.Concat(lines.Select(label => label.Value)));
        Assert.All(lines, label => Assert.Equal(0, label.Value.Length % grapheme.Length));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OversizedDataIndent_RetainsItsMeaningOutsideTheSoftBudget(bool modern) {
        string source = "eventmodeling\ntf 1 ui Shop.Start [[D]]\ndata D {\nroot\n" + new string(' ', 40) + new string('W', 100) + "\n}";
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        GeometryLabel root = Assert.Single(actual.Drawing.Labels, label => label.Value == "root");
        GeometryLabel first = actual.Drawing.Labels.First(label => IsValue(label.Value));
        GeometryLabel beforeRoot = Assert.Single(baseline.Drawing.Labels, label => label.Value == "root");
        GeometryLabel beforeFirst = baseline.Drawing.Labels.First(label => IsValue(label.Value));
        Assert.Equal(beforeFirst.Left - beforeRoot.Left, first.Left - root.Left, 3);
        // The forty-space indent survives: the value starts well right of where the root's name ends.
        Assert.True(first.Left - root.Left > root.Width + 40, $"indent {first.Left - root.Left}");
        Assert.Equal(new string('W', 100), string.Concat(actual.Drawing.Labels.Where(label => IsValue(label.Value)).Select(label => label.Value)));
    }

    private static bool IsValue(string value) => value.Length > 0 && value.All(character => character == 'W');

    private static (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) Render(string source, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width });
        Assert.True(EventModelingLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (drawing, drawing.Build(size.X, size.Y, theme: options.Theme), size);
    }
}
