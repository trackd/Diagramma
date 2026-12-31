using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

public sealed class TreemapWidthTests {
    private const string Source = "treemap-beta\n\"Budget\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FittedParentCaption_WrapsAndReservesSpaceAboveItsChildren(bool modern, bool monospace) {
        const string parent = "A long parent name requiring careful measured wrapping";
        string source = "treemap-beta\n\"" + parent + "\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1";
        var font = new LabelFont { Kind = monospace ? LabelFontKind.Monospace : LabelFontKind.Sans, Size = monospace ? 20 : 16 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300, Font = font }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] header = builder.Labels.Where(label => label.Decoration.HasFlag(LabelDecoration.Bold)).ToArray();
        Assert.Equal(parent.Replace(" ", ""), string.Concat(header.Select(label => label.Value.Replace(" ", ""))));
        Assert.True(header.Length > 1);
        Assert.All(header, label => Assert.Equal(font.Family, label.FontFamily));
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(parent, scene.Parts[0].Text);
        float bottom = header.Max(label => label.Y + (label.LineHeight / 2));
        for (int i = 1; i < scene.Parts.Count; i++)
            Assert.True(scene.PartBounds(i).Min.Y >= bottom - 0.1f);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllZeroValues_ArrangeWithoutInventingPositiveAreas(bool modern) {
        const string source = "treemap-beta\n\"Budget\"\n  \"Zero\": 0\n  \"Nothing\": 0";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.True(float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X > 0 && size.Y > 0);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["Budget", "Zero", "Nothing"], scene.Parts.Select(part => part.Text));
        Assert.Equal([0d, 0d, 0d], Assert.IsType<TreeContent>(scene.Chart!.Model.Content).Items.Select(item => item.Value));
        Assert.DoesNotContain(builder.Commands, command => command.Kind == PixelCommandKind.FillRectangle);
        for (int i = 0; i < scene.Parts.Count; i++) {
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[i].SourceSpan);
            Assert.Contains(scene.Parts[i].Text, source.Substring(span.Start, span.Length));
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(min, max);
        }
    }

    [Theory]
    [InlineData("treemap")]
    [InlineData("treemap\n\"s\"")]
    [InlineData("treemap\n\"a\": 0\n\"b\": 0")]
    [InlineData("treemap\n\"s\"\n  \"t\"\n    \"a\": 0")]
    public void NoArea_IsASmallCanvasWithItsTitle(string source) {
        (PixelSceneBuilder? blank, Vector2 small) = Arranged(source);
        Assert.InRange(small.X, 1, 40);
        Assert.InRange(small.Y, 1, 40);
        Assert.Empty(blank.Labels);
        (PixelSceneBuilder? titled, Vector2 size) = Arranged(source.Replace("treemap", "treemap\ntitle Costs"));
        Assert.Equal("Costs", Assert.Single(titled.Labels).Value);
        Assert.InRange(size.X, 40, 120);
        Assert.InRange(size.Y, 20, 80);

        static (PixelSceneBuilder Scene, Vector2 Size) Arranged(string text) {
            using var context = new MermaidParserContext();
            Assert.True(TreemapLayout.Arrange(context.ParseReused(text), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? scene, out Vector2 size));
            return (scene, size);
        }
    }

    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void ImplicitCanvas_FitsHostWhileRetainingHierarchyAndLeafMeaning(bool modern, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(TreemapLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["Budget", "Build", "Test", "Docs"], scene.Parts.Select(part => part.Text));
        Assert.Equal(ScenePartKind.Group, scene.Parts[0].Kind);
        foreach (string value in new[] { "Budget", "Build", "Test", "Docs", "10", "6", "3", "1" })
            Assert.Contains(builder.Labels, label => label.Value == value);
        (Vector2 parentMin, Vector2 parentMax) = scene.PartBounds(0);
        for (int i = 1; i < scene.Parts.Count; i++) {
            ScenePart part = scene.Parts[i];
            Assert.Equal(0, part.From);
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(part.Text, Source.Substring(span.Start, span.Length));
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.True(min.X >= parentMin.X && min.Y >= parentMin.Y && max.X <= parentMax.X && max.Y <= parentMax.Y);
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == part.Text);
            Assert.InRange(label.Left, min.X, max.X);
            Assert.True(label.Left + label.Width <= max.X + 0.1f);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
        }
        float Area(int index) {
            (Vector2 min, Vector2 max) = scene.PartBounds(index);
            return (max.X - min.X) * (max.Y - min.Y);
        }
        Assert.Equal(2, Area(1) / Area(2), 3);
        Assert.Equal(3, Area(2) / Area(3), 3);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitNodeWidthAndAlreadyFittingHints_PreserveOutput(bool modern, bool explicitWidth) {
        string source = (explicitWidth ? "%%{init:{\"treemap\":{\"nodeWidth\":90}}}%%\n" : "") + Source;
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = explicitWidth ? 300 : 1600 }));
        Assert.Equal(SvgEncoder.EncodeToString(natural, new RasterOptions()), SvgEncoder.EncodeToString(hinted, new RasterOptions()));
    }

    /// <summary>A leaf too low for a value under its name at 8 px has it after the name, and one just wide enough keeps it: no number is smaller, and none is left out.</summary>
    [Theory]
    [InlineData("treemap\n\"Main\"\n    \"A\": 20\n    \"B\"\n        \"B1\": 10\n        \"B2\": 15\n    \"C\": 5", "20 10 15 5")]
    [InlineData("treemap\n\"Root\"\n    \"Branch 1\"\n        \"Leaf 1.1\": 10\n        \"Leaf 1.2\": 15\n    \"Branch 2\"\n        \"Leaf 2.1\": 20\n        \"Leaf 2.2\": 25\n        \"Leaf 2.3\": 30", "10 15 20 25 30")]
    [InlineData("---\nconfig:\n  treemap:\n    valueFormat: '$0,0'\n---\ntreemap\n\"Budget\"\n    \"Operations\"\n        \"Salaries\": 700000\n        \"Equipment\": 200000\n        \"Supplies\": 100000\n    \"Marketing\"\n        \"Advertising\": 400000\n        \"Events\": 100000", "$700,000 $200,000 $100,000 $400,000")]
    public void LowLeaves_KeepTheirNumbersReadable(string source, string numbers) {
        using var context = new MermaidParserContext();
        Assert.True(TreemapLayout.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.All(builder.Labels, label => Assert.True(label.FontSize * MathF.Min(1, 300 / size.X) >= 7.99f, label.Value));
        foreach (string number in numbers.Split(' '))
            Assert.Contains(builder.Labels, label => label.Value == number);
    }

    /// <summary>13.0.0's map keeps its width, where a value of 6 px has a small tile; a map a page narrows has room under a small label.</summary>
    [Fact]
    public void ValuesOfANarrowMap_HaveAReadableSizeWhereTheyFit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treemap-beta\n\"https://a.example/b?c=d&e=f\": 73\n\"Stock\": 63");
        Assert.Equal(8, Value(300));
        Assert.Equal(MathF.Round(Label(null).FontSize * 0.6f), Value(null));

        float Value(float? width) {
            return Assert.Single(Labels(width), static label => label.Value == "73").FontSize;
        }

        GeometryLabel Label(float? width) {
            return Assert.Single(Labels(width), static label => label.Value.StartsWith("https", StringComparison.Ordinal));
        }

        IReadOnlyList<GeometryLabel> Labels(float? width) {
            Assert.True(TreemapLayout.Arrange(document, new PixelLayoutOptions { Width = width }, null, out PixelSceneBuilder? builder, out _));
            return [.. builder.Labels];
        }
    }
}
