using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

public sealed class TimelineWidthTests {
    private const string Source = "timeline\ntitle Project\nsection Research\n2024 : Explore : Prototype\n2025 : Test\nsection Delivery\n2026 : Build : Ship";

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void FittedCanvas_ContainsWholeEventBoxesAndConnectorEnds(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        Assert.True(TimelineLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        for (int i = 0; i < scene.Parts.Count; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= size.X + 0.1f && max.Y <= size.Y + 0.1f,
                scene.Parts[i].Text + " must retain its whole box within the canvas.");
        }
        Assert.All(builder.Points, point => {
            Assert.InRange(point.X, 0, size.X);
            Assert.InRange(point.Y, 0, size.Y);
        });
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void FittedColumns_KeepHostFontsAndSourceThemeContext(bool modern, bool monospace, bool dark) {
        string source = (dark ? "%%{init:{\"theme\":\"dark\"}}%%\n" : "") + Source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var font = new LabelFont { Kind = monospace ? LabelFontKind.Monospace : LabelFontKind.Sans, Size = monospace ? 20 : 16 };
        LayoutSettings options = ThemeReader.Apply(document,
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Font = font, Width = 300 });
        Assert.True(TimelineLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.InRange(size.X, 200, 300.1f);
        // One layout in every theme: the indigo family's slot boxes write 7/8 of the font, the classic family's the font.
        float expected = options.Theme!.TimelineClassicLabels is null ? font.Size * 0.875f : font.Size;
        foreach (GeometryLabel label in builder.Labels.Where(label => label.Value != "Project")) {
            Assert.Equal(font.Family, label.FontFamily);
            Assert.Equal(expected, label.FontSize);
            Assert.Equal((font with { Size = expected }).LineHeight, label.LineHeight);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void UnbreakableFields_KeepTheirFullTextAndOriginalOwners(bool modern, int width) {
        string period = "Period" + string.Concat(Enumerable.Repeat("Identifier", 12));
        string item = "Event" + string.Concat(Enumerable.Repeat("Identifier", 12));
        string source = "timeline\n" + period + " : " + item + "\nLater : Done";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(TimelineLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.InRange(size.X, 150, width + 0.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        foreach (string value in new[] { period, item }) {
            int index = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text == value);
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            GeometryLabel[] lines = builder.Labels.Where(label => label.Y >= min.Y && label.Y <= max.Y && label.Left >= min.X && label.Left + label.Width <= max.X + 0.1f).OrderBy(label => label.Y).ToArray();
            Assert.Equal(value, string.Concat(lines.Select(label => label.Value)));
            Assert.All(lines, label => Assert.True(label.FontSize >= 14));
            Assert.All(lines, label => Assert.Equal(index, scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0)));
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[index].SourceSpan);
            Assert.Contains(value, source.Substring(span.Start, span.Length));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void HorizontalHostWidths_PreserveChronologySectionsAndEventOrder(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        Assert.True(TimelineLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        int Part(string text) {
            return Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text == text);
        }

        int[] periods = new[] { Part("2024"), Part("2025"), Part("2026") };
        Assert.True(scene.PartBounds(periods[0]).Max.X < scene.PartBounds(periods[1]).Min.X);
        Assert.True(scene.PartBounds(periods[1]).Max.X < scene.PartBounds(periods[2]).Min.X);
        foreach ((string? group, string[]? members) in new[] { ("Research", new[] { "2024", "2025" }), ("Delivery", new[] { "2026" }) }) {
            (Vector2 min, Vector2 max) = scene.PartBounds(Part(group));
            foreach (string member in members) {
                (Vector2 childMin, Vector2 childMax) = scene.PartBounds(Part(member));
                Assert.True(childMin.X >= min.X && childMax.X <= max.X && childMin.Y >= max.Y);
            }
        }
        foreach ((string? period, string[]? items) in new[] { ("2024", new[] { "Explore", "Prototype" }), ("2025", new[] { "Test" }), ("2026", new[] { "Build", "Ship" }) }) {
            (Vector2 min, Vector2 max) = scene.PartBounds(Part(period));
            float previous = max.Y;
            foreach (string item in items) {
                (Vector2 eventMin, Vector2 eventMax) = scene.PartBounds(Part(item));
                Assert.Equal(min.X, eventMin.X);
                Assert.Equal(max.X, eventMax.X);
                Assert.True(eventMin.Y > previous);
                previous = eventMax.Y;
            }
        }
        foreach (ScenePart part in scene.Parts) {
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(part.Text, Source.Substring(span.Start, span.Length));
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == part.Text);
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(part, scene.Parts[hit]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlreadyFittingWidths_RetainTheirOriginalSvg(bool modern) {
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options with { Width = 4096 }));
        Assert.Equal(SvgEncoder.EncodeToString(natural, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredDownwardDirection_KeepsItsPeriodAndEventSides(bool modern) {
        string source = Source.Replace("timeline", "timeline TD", StringComparison.Ordinal);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = 300 }));
        Assert.InRange(hinted.GetSize().Width, 1, 300);
        foreach (PixelScene scene in (PixelScene[])[natural, hinted]) {
            (Vector2 Min, Vector2 Max) period = Bounds(scene, "2024");
            (Vector2 Min, Vector2 Max) first = Bounds(scene, "Explore");
            (Vector2 Min, Vector2 Max) second = Bounds(scene, "Prototype");
            Assert.True(period.Max.X < first.Min.X && first.Min.X == second.Min.X && first.Max.Y < second.Min.Y);
            Assert.True(period.Max.Y < Bounds(scene, "2025").Min.Y);
        }

        static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string text) {
            return scene.PartBounds(Enumerable.Range(0, scene.Parts.Count).Single(part => scene.Parts[part].Text == text));
        }
    }
}
