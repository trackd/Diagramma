using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyRunSemanticsTests {
    private const string Colors = "%%{init:{\"themeVariables\":{\"actor0\":\"#123456\",\"fillType0\":\"#ffeeee\",\"fillType1\":\"#eeeeff\",\"fillType2\":\"#eeffee\"},\"journey\":{\"actorColours\":[\"#abcdef\"],\"sectionColours\":[\"#112233\",\"#334455\",\"#556677\"]}}}%%\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ActorSlots_UseOrdinalLegendOrderAndKeepTaskMentionOrder(bool modern, bool earlyAmy) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Colors + "journey\nsection Work\nFirst: 4: Zoe" + (earlyAmy ? ", Amy" : "") + "\nSecond: 2: Amy", modern);
        string[] names = actual.Svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value is "Amy" or "Zoe").Select(element => element.Value).ToArray();
        Assert.Equal(new[] { "Amy", "Zoe" }, names);
        string[] colors = actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle" && (string?)element.Attribute("fill") is "#123456" or "#abcdef").Select(element => (string)element.Attribute("fill")!).ToArray();
        Assert.Equal(earlyAmy ? new[] { "#123456", "#abcdef", "#abcdef", "#123456", "#123456" }
            : new[] { "#123456", "#abcdef", "#abcdef", "#123456" }, colors);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActorOrder_IsCaseSensitiveUtf16Ordinal(bool modern) {
        using var context = new MermaidParserContext();
        string[] expected = ["A", "Z", "a", "z", "😀", "\ue000"];
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, "journey\nTask: 3: z, \ue000, 😀, a, Z, A", modern);
        string[] names = actual.Svg.Descendants().Where(element => element.Name.LocalName == "text" && expected.Contains(element.Value, StringComparer.Ordinal)).Select(element => element.Value).ToArray();
        Assert.Equal(expected, names);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjacentEqualSections_FormOneBandWithoutLosingSourceNodes(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "journey\nsection Unused\nsection A\nFirst: 4: Zoe\nsection A\nSecond: 2: Amy";
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Colors + body, modern);
        Assert.Equal("A", Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        Assert.Equal(3, Rectangles(actual.Svg, "#ffeeee"));
        Assert.Equal("#112233", TextFill(actual.Svg, "First"));
        Assert.Equal("#112233", TextFill(actual.Svg, "Second"));
        var names = new List<string>();
        var counts = new List<int>();
        var spans = new List<SourceSpan>();
        foreach (JourneySection section in actual.Document.Descendants<JourneySection>()) {
            names.Add(section.Name.ToString());
            spans.Add(section.NameSpan);
            int count = 0;
            foreach (JourneyTask task in section.Tasks)
                count++;
            counts.Add(count);
        }
        Assert.Equal(new[] { "Unused", "A", "A" }, names);
        Assert.Equal(new[] { 0, 1, 1 }, counts);
        Assert.NotEqual(spans[1], spans[2]);
        Assert.Equal("A", actual.Document.Text(spans[1]).ToString());
        Assert.Equal("A", actual.Document.Text(spans[2]).ToString());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyHeadings_DoNotConsumeVisibleSectionPaletteSlots(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Colors + "journey\nBefore: 3\nsection Empty\nsection A\nFirst: 4\nsection EmptyTwo\nsection B\nSecond: 2\nsection Trailing", modern);
        Assert.Equal(new[] { "A", "B" }, actual.Scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text));
        Assert.Equal("#112233", TextFill(actual.Svg, "First"));
        Assert.Equal("#334455", TextFill(actual.Svg, "Second"));
        Assert.Equal(3, Rectangles(actual.Svg, "#ffeeee")); // Before, A band and First.
        Assert.Equal(2, Rectangles(actual.Svg, "#eeeeff"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyHeadingsBetweenEqualNames_DoNotSplitTheTaskRun(bool modern) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Colors + "journey\nsection A\nFirst: 4\nsection Unused\nsection A\nSecond: 2", modern);
        Assert.Equal("A", Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
        Assert.Equal(3, Rectangles(actual.Svg, "#ffeeee"));
        Assert.Equal("#112233", TextFill(actual.Svg, "Second"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "B")]
    [InlineData(true, "B")]
    [InlineData(false, "a")]
    [InlineData(true, "a")]
    public void NonadjacentEqualSections_RemainDistinctTaskRunsInSvgAndCpu(bool modern, string middle) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, XElement Svg, MermaidDocument Document) actual = Render(context, Colors + "journey\nsection A\nFirst: 4: Zoe\nsection " + middle + "\nSecond: 3: Amy\nsection A\nThird: 2: Zoe", modern);
        Assert.Equal(new[] { "A", middle, "A" }, actual.Scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text));
        Assert.Equal("#112233", TextFill(actual.Svg, "First"));
        Assert.Equal("#334455", TextFill(actual.Svg, "Second"));
        Assert.Equal("#556677", TextFill(actual.Svg, "Third"));
        foreach (string fill in new[] { "#ffeeee", "#eeeeff", "#eeffee" })
            Assert.Equal(2, Rectangles(actual.Svg, fill));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(actual.Scene.GetSize(), (raster.Width, raster.Height));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    private static int Rectangles(XElement svg, string color) => svg.Descendants().Count(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == color);

    private static string TextFill(XElement svg, string value) => (string)Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value).Attribute("fill")!;

    private static (PixelScene Scene, XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }
}
