using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyEntityTests {
    public static TheoryData<bool, string> Commas() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string value in new[] { "A#44;B", "A&#44;B", "A&#x2c;B" })
                data.Add(modern, value);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Commas))]
    public void EncodedComma_RemainsOneActorWithItsOriginalSpan(bool modern, string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\nTask: 4: " + value);
        Assert.False(document.HasErrors);
        var spans = new List<SourceSpan>();
        foreach (JourneyActor actor in document.Descendants<JourneyActor>())
            spans.Add(actor.NameSpan);
        Assert.Equal(value, document.Text(Assert.Single(spans)).ToString());
        (PixelScene Scene, XElement Svg) actual = Render(document, modern);
        Assert.Contains("A,B", Text(actual.Svg));
        Assert.DoesNotContain("A", Text(actual.Svg));
        Assert.DoesNotContain("B", Text(actual.Svg));
        Assert.Contains("(A,B)", Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(actual.Scene.GetSize(), (raster.Width, raster.Height));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, string, string> LeadingNames() {
        var data = new TheoryData<bool, string, string>();
        foreach (bool modern in new[] { false, true }) {
            data.Add(modern, "#quot;Pay#quot;", "\"Pay\"");
            data.Add(modern, "#37;#37; Done", "%% Done");
            data.Add(modern, "#65;", "A");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(LeadingNames))]
    public void LeadingEntities_AreTaskTextRatherThanHashComments(bool modern, string written, string displayed) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\n" + written + ": 4: User");
        var names = new List<string>();
        foreach (JourneyTask task in document.Descendants<JourneyTask>())
            names.Add(task.Name.ToString());
        Assert.Equal(written, Assert.Single(names));
        (PixelScene Scene, XElement Svg) actual = Render(document, modern);
        Assert.Contains(displayed, Text(actual.Svg));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntitiesAcrossFields_KeepFollowingCommentsAndVisiblePunctuation(bool modern) {
        const string source = "journey\n# whole-line comment\ntitle Pay #36;10\nsection Cost #35;1\nTask#58; Name: 4: A#44;B # real comment\nOther: 2: C";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        (PixelScene Scene, XElement Svg) actual = Render(document, modern);
        string[] labels = Text(actual.Svg);
        foreach (string expected in new[] { "Pay $10", "Cost #1", "Task: Name", "A,B", "Other", "C" })
            Assert.Contains(expected, labels);
        Assert.DoesNotContain(labels, label => label.Contains("comment", StringComparison.Ordinal));
        var actors = new List<string>();
        foreach (JourneyActor actor in document.Descendants<JourneyActor>())
            actors.Add(actor.Name.ToString());
        Assert.Equal(new[] { "A#44;B", "C" }, actors);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("# comment")]
    [InlineData("#unfinished")]
    [InlineData("#not-valid;")]
    public void NonentityHashes_KeepTheirExistingCommentMeaning(string comment) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\n# whole-line comment\nTask: 4: User " + comment + "\nOther: 2");
        var names = new List<string>();
        foreach (JourneyActor actor in document.Descendants<JourneyActor>())
            names.Add(actor.Name.ToString());
        Assert.Equal("User", Assert.Single(names));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("A#x41;B")]
    [InlineData("A#x_41;B")]
    public void UnknownWordEntities_RemainWholeLiteralActorTokens(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\nTask: 4: " + value);
        var names = new List<string>();
        foreach (JourneyActor actor in document.Descendants<JourneyActor>())
            names.Add(actor.Name.ToString());
        Assert.Equal(value, Assert.Single(names));
        Assert.Contains(value, Text(Render(document, true).Svg));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedLineReader_PreservesLeadingTimelineEntities(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("timeline\n# comment\n#quot;Start#quot; : Event");
        (PixelScene Scene, XElement Svg) actual = Render(document, modern);
        Assert.Contains("\"Start\"", Text(actual.Svg));
        Assert.Contains("Event", Text(actual.Svg));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EntitySourceSpans_ReuseWithoutParserAllocations() {
        const string source = "journey\n#quot;Task#quot;: 4: A#44;B, C";
        using var context = new MermaidParserContext();
        int actors = 0;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            actors = 0;
            foreach (JourneyActor actor in document.Descendants<JourneyActor>())
                actors += actor.NameSpan.Length;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal("A#44;B".Length + 1, actors);
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    private static string[] Text(XElement svg) => svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();

    private static (PixelScene Scene, XElement Svg) Render(MermaidDocument document, bool modern) {
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        return (scene, XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!);
    }
}
