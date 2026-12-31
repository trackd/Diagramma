using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

[Collection(SerialImaging.Name)]
public sealed class CynefinCanvasTests {
    private const string Empty = "cynefin-beta\ncomplex\ncomplicated\nclear\nchaotic\nconfusion";
    private const string Body = "cynefin-beta\ntitle Decisions\ncomplex \"Experiment\"\ncomplicated \"Analyze\"\nclear \"Routine\"\nchaotic \"Act\"\nconfusion \"Investigate\"\ncomplex --> complicated: \"Learn\"";
    private static string Init(string settings, string body = Empty) => "%%{init: {\"cynefin\": {" + settings + "}}}%%\n" + body;
    private static DiagramTheme Theme(bool modern) => modern ? DiagramTheme.Default : DiagramTheme.Classic;
    private static (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Arrange(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = Theme(modern) });
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (builder.Build(size.X, size.Y), builder, size);
    }
    private static (Vector2 Min, Vector2 Max) Domain(PixelScene scene, string id) => scene.PartBounds(Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index);
    private static object[] Snapshot(MermaidDocument document) {
        var rows = new List<object>();
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>())
            rows.Add((node.Kind, node.Span, Parent: node.Parent.Index, Text: node.Text.ToString()));
        return rows.ToArray();
    }

    [Theory]
    [InlineData("\"width\":1000", 1000, 600, 40)]
    [InlineData("\"height\":750", 800, 750, 40)]
    [InlineData("\"padding\":0", 800, 600, 0)]
    [InlineData("\"width\":1,\"height\":1,\"padding\":0", 1, 1, 0)]
    [InlineData("\"width\":10000,\"height\":10000,\"padding\":10000", 10000, 10000, 10000)]
    [InlineData("\"width\":1e3,\"height\":702.5,\"padding\":12.5", 1000, 702.5, 12.5)]
    public void NumericCanvasSettings_UseDocumentedDefaultsAndAcceptBoundedFractions(string settings, float width, float height, float padding) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init(settings));
        Assert.Equal((width, height, padding), CynefinConfiguration.CynefinCanvas(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("negative", "-1")]
    [InlineData("over-limit", "10001")]
    [InlineData("string", "\"1000\"")]
    [InlineData("boolean", "true")]
    [InlineData("list", "[]")]
    [InlineData("map", "{}")]
    [InlineData("overflow", "1e100")]
    public void InvalidMetrics_WarnAtTheirValuesAndPreserveTheAppearanceDefault(string id, string value) {
        Assert.NotEmpty(id);
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            string source = Init("\"width\":" + value + ",\"height\":" + value + ",\"padding\":" + value);
            MermaidDocument document = context.ParseReused(source);
            var options = new PixelLayoutOptions { DefaultTheme = Theme(modern) };
            string expected = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Empty, options), new RasterOptions());
            for (int repeat = 0; repeat < 2; repeat++) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                Assert.Equal(expected, SvgEncoder.EncodeToString(scene, new RasterOptions()));
                Diagnostic[] warnings = document.Diagnostics.ToArray();
                Assert.Equal(3, warnings.Length);
                Assert.All(warnings, warning => {
                    Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
                    Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
                });
            }
        }
    }

    [Fact]
    public void ZeroDimensions_FallBackIndividuallyWhileZeroPaddingRemainsValid() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"width\":0,\"height\":0,\"padding\":0"));
        Assert.Equal((800f, 600f, 0f), CynefinConfiguration.CynefinCanvas(document));
        Assert.Equal(2, document.Diagnostics.Length);
    }

    [Fact]
    public void FrontMatterAndDirectives_MergePerSettingWithoutChangingSourceSpans() {
        const string prefix = "---\nconfig:\n  cynefin:\n    width: 1000\n    height: 700\n    padding: 12.5\n---\n";
        using var context = new MermaidParserContext();
        foreach (bool crlf in new[] { false, true }) {
            string source = prefix + Init("\"width\":1200,\"height\":null");
            if (crlf)
                source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
            MermaidDocument document = context.ParseReused(source);
            object[] before = Snapshot(document);
            Assert.Equal((1200f, 700f, 12.5f), CynefinConfiguration.CynefinCanvas(document));
            foreach (bool modern in new[] { false, true })
                Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = Theme(modern) }));
            Assert.Equal(before, Snapshot(document));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void OmittedOrNullCanvasSettings_KeepTheExistingAppearanceDefaults() {
        using var context = new MermaidParserContext();
        Assert.Null(CynefinConfiguration.CynefinCanvas(context.ParseReused(Empty)));
        MermaidDocument document = context.ParseReused(Init("\"width\":null,\"height\":null,\"padding\":null"));
        Assert.Null(CynefinConfiguration.CynefinCanvas(document));
        foreach (bool modern in new[] { false, true }) {
            var options = new PixelLayoutOptions { DefaultTheme = Theme(modern) };
            Assert.Equal(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Empty, options), new RasterOptions()), SvgEncoder.EncodeToString(MermaidDiagram.Arrange(document, options), new RasterOptions()));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanvasDimensions_ExpandDomainExtentsWithoutScalingTheirText(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) small = Arrange(Init("\"width\":800,\"height\":600,\"padding\":20"), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) large = Arrange(Init("\"width\":1200,\"height\":900,\"padding\":20"), modern);
        Assert.True(large.Size.X > small.Size.X && large.Size.Y > small.Size.Y);
        foreach (string id in new[] { "complex", "complicated", "clear", "chaotic" }) {
            (Vector2 Min, Vector2 Max) before = Domain(small.Scene, id);
            (Vector2 Min, Vector2 Max) after = Domain(large.Scene, id);
            Assert.True(after.Max.X - after.Min.X > before.Max.X - before.Min.X);
            Assert.True(after.Max.Y - after.Min.Y > before.Max.Y - before.Min.Y);
            Assert.InRange(after.Max.X - after.Min.X, 600, float.MaxValue);
            Assert.InRange(after.Max.Y - after.Min.Y, 450, float.MaxValue);
        }
        Assert.Equal(small.Builder.Labels.Select(label => (label.Value, label.FontSize)), large.Builder.Labels.Select(label => (label.Value, label.FontSize)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Padding_TranslatesDomainsAndAddsEqualMarginsWithoutChangingTheirSize(bool modern, bool titled) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) small = Arrange(Init("\"width\":1200,\"height\":900,\"padding\":24", titled ? Body : Empty), modern);
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) large = Arrange(Init("\"width\":1200,\"height\":900,\"padding\":64", titled ? Body : Empty), modern);
        Assert.Equal(80, (large.Size - small.Size).X, 3);
        Assert.Equal(80, (large.Size - small.Size).Y, 3);
        foreach (string id in new[] { "complex", "complicated", "clear", "chaotic", "confusion" }) {
            (Vector2 Min, Vector2 Max) before = Domain(small.Scene, id);
            (Vector2 Min, Vector2 Max) after = Domain(large.Scene, id);
            Assert.Equal(new Vector2(40), after.Min - before.Min);
            Assert.Equal(before.Max - before.Min, after.Max - after.Min);
        }
        Assert.Equal(small.Builder.Labels.Count, large.Builder.Labels.Count);
        for (int i = 0; i < small.Builder.Labels.Count; i++) {
            GeometryLabel before = small.Builder.Labels[i];
            GeometryLabel after = large.Builder.Labels[i];
            Assert.Equal(40, after.Left - before.Left, 2);
            // Mermaid 13 sets the title half the padding above the canvas.
            Assert.Equal(before.Value == "Decisions" ? 20 : 40, after.Y - before.Y, 2);
        }
    }

    // Mermaid 13.0.0 (diagram-cynefin layout.ts): the drawing is the canvas plus `padding` on every side, the title's last line
    // centred half the padding above the canvas and more lines growing up, out of the padding where they must.
    [Theory]
    [InlineData("\"padding\":500", "title T", 1800, 1600, 250, 500)]
    [InlineData("\"width\":1000,\"height\":700,\"padding\":60", "title T", 1120, 820, 30, 60)]
    [InlineData("\"padding\":30", "title One<br/>Two<br/>Three", 860, 696.75f, 51.75f, 66.75f)]
    public void ConfiguredCanvas_IsThePaddedBoxWithTheTitleHalfThePaddingAboveIt(string settings, string title, float width, float height, float lastLine, float top) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init(settings, "cynefin-beta\n" + title + "\ncomplex \"Probe\""), true);
        Assert.Equal(width, actual.Size.X, 2);
        Assert.Equal(height, actual.Size.Y, 2);
        GeometryLabel last = actual.Builder.Labels.Last(label => label.FontSize == 18);
        Assert.Equal(lastLine, last.Y, 2);
        Assert.Equal(top, Domain(actual.Scene, "complex").Min.Y, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TinyCanvas_KeepsLabelsItemsAndConfusionSummaryInsideTheExport(bool modern, bool descriptions) {
        string body = "cynefin-beta\ntitle Decisions that require care\ncomplex \"A readable experiment\"\ncomplicated \"Analyze carefully\"\nclear \"Routine work\"\nchaotic \"Act now\"\nconfusion\n  \"Investigate\"\n  \"Discuss\"\n  \"Review\"\n  \"Keep this hidden item\"\n  \"And this hidden item\"\ncomplex --> complicated: \"Learn\"";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"width\":80,\"height\":60,\"padding\":0,\"showDomainDescriptions\":" + (descriptions ? "true" : "false"), body), modern);
        Assert.True(actual.Size.X > 80 && actual.Size.Y > 60);
        Assert.Contains(actual.Builder.Labels, label => label.Value == "+2 more");
        Assert.Contains(actual.Scene.Parts, part => part.Text.Contains("Keep this hidden item", StringComparison.Ordinal) && part.Text.Contains("And this hidden item", StringComparison.Ordinal));
        foreach (GeometryLabel label in actual.Builder.Labels) {
            Assert.InRange(label.Left, 0, actual.Size.X);
            Assert.InRange(label.Left + label.Width, 0, actual.Size.X);
            Assert.InRange(label.Y - (label.LineHeight / 2), 0, actual.Size.Y);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, actual.Size.Y);
        }
        GeometryLabel[] labels = actual.Builder.Labels.ToArray();
        for (int i = 0; i < labels.Length; i++) {
            for (int j = i + 1; j < labels.Length; j++) {
                GeometryLabel first = labels[i];
                GeometryLabel second = labels[j];
                bool overlap = first.Left < second.Left + second.Width && first.Left + first.Width > second.Left &&
                    first.Y - (first.LineHeight / 2) < second.Y + (second.LineHeight / 2) && first.Y + (first.LineHeight / 2) > second.Y - (second.LineHeight / 2);
                Assert.False(overlap, first.Value + " overlaps " + second.Value);
            }
        }

        ScenePart edge = Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("complex", actual.Scene.Parts[edge.From].Id);
        Assert.Equal("complicated", actual.Scene.Parts[edge.To].Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConfiguredExports_PreserveSourceDataAndProduceSvgAndCpuInk(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"width\":1000,\"height\":700,\"padding\":24", Body), modern);
        string svg = SvgEncoder.EncodeToString(actual.Scene, new RasterOptions());
        _ = System.Xml.Linq.XDocument.Parse(svg);
        foreach (string text in new[] { "Decisions", "Experiment", "Analyze", "Routine", "Act", "Investigate", "Learn" })
            Assert.Contains(text, svg, StringComparison.Ordinal);
        Assert.Equal(5, actual.Scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 1000, 4096);
        Assert.InRange(raster.Height, 700, 4096);
        bool ink = false;
        for (int i = 4; i < raster.Pixels.Length && !ink; i += 4)
            ink = !raster.Pixels.Span.Slice(i, 4).SequenceEqual(raster.Pixels.Span[..4]);
        Assert.True(ink);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongTitles_ExpandTheFrameworkAndStayClearOfDomainLabels(bool modern) {
        const string title = "Decisions about unfamiliar situations that require careful experimentation and observation before choosing the next action";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"width\":600,\"height\":400,\"padding\":0", Body.Replace("title Decisions", "title " + title, StringComparison.Ordinal)), modern);
        GeometryLabel label = Assert.Single(actual.Builder.Labels, label => label.Value == title);
        Assert.Equal(18, label.FontSize);
        (Vector2 Min, Vector2 Max) complex = Domain(actual.Scene, "complex");
        (Vector2 Min, Vector2 Max) complicated = Domain(actual.Scene, "complicated");
        Assert.InRange(label.Left, 0, actual.Size.X - label.Width);
        Assert.True(label.Y + (label.LineHeight / 2) <= complex.Min.Y);
        Assert.True(complicated.Max.X - complex.Min.X >= label.Width);
    }

    /// <summary>Texts of the domains and of the middle share no row in a 600 px high canvas, so 480 px stays 480, as Mermaid 13 draws it.</summary>
    [Fact]
    public void NarrowCanvas_KeepsItsWidthWhereTheMiddleStandsClear() {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"width\":480", "cynefin-beta\ntitle T\ncomplex\n \"Item one\"\nclear\n \"Item two\""), true);
        Assert.Equal(560, actual.Size.X, 0.01f);
        Assert.Equal(480, Domain(actual.Scene, "complicated").Max.X - Domain(actual.Scene, "complex").Min.X, 0.01f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultilineTitles_ReserveRoomAboveTheFrameworkInTheRequestedAppearance(bool modern) {
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(Init("\"width\":600,\"height\":400,\"padding\":0", Body.Replace("title Decisions", "title Decisions<br/>under uncertainty", StringComparison.Ordinal)), modern);
        GeometryLabel first = Assert.Single(actual.Builder.Labels, label => label.Value == "Decisions");
        GeometryLabel second = Assert.Single(actual.Builder.Labels, label => label.Value == "under uncertainty");
        Assert.Equal(18, first.FontSize);
        Assert.Equal(first.FontSize, second.FontSize);
        Assert.True(first.Y + (first.LineHeight / 2) <= second.Y - (second.LineHeight / 2));
        Assert.True(second.Y + (second.LineHeight / 2) <= Domain(actual.Scene, "complex").Min.Y);
    }

    /// <summary>The breaks an author writes in an item, a transition and the title are kept, and the canvas grows upwards for the title (13.0.0: 880 by 692).</summary>
    [Fact]
    public void WrittenBreaks_AreLinesAndTheTitleKeepsOffTheDomains() {
        PixelScene? scene = MermaidDiagram.Arrange("cynefin-beta\ntitle one<br>two\ncomplex\n  \"three<br>short<br />lines\"\ncomplex --> clear : \"a<br>b\"");
        Assert.NotNull(scene);
        (int width, int height) = scene.GetSize();
        Assert.Equal((880, 692), (width, height));
        Assert.Contains(scene.Parts, static part => part.Text == "three\nshort\nlines");
        Assert.Contains(scene.Parts, static part => part.Text == "a\nb");
    }

    /// <summary>A transition runs between its domains' blocks: its line and head touch none of their words and items.</summary>
    [Theory]
    [InlineData("complex", "complicated")]
    [InlineData("complicated", "clear")]
    [InlineData("clear", "chaotic")]
    [InlineData("chaotic", "complex")]
    public void Transition_StartsAndEndsBesideItsDomains(string from, string to) {
        string source = "cynefin-beta\n  complex\n    \"Market research\"\n  complicated\n    \"Competitive analysis\"\n  clear\n    \"Standard pricing\"\n"
            + "  chaotic\n    \"Crisis management\"\n  " + from + " --> " + to + "\n";
        (PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Arrange(source, true);
        SceneArea[] areas = actual.Scene.PartAreas.ToArray();
        // In one piece: no word stops it on its way.
        SceneArea line = Assert.Single(areas, area => actual.Scene.Parts[area.Part].Kind == ScenePartKind.Edge);
        Vector2[] ends = [line.Chain[0], line.Chain[^1]];
        Assert.True(Vector2.Distance(ends[0], ends[1]) > 60);
        foreach (Vector2 end in ends) {
            Assert.DoesNotContain(areas, area => actual.Scene.Parts[area.Part].Kind == ScenePartKind.Node && area.Contains(end));
            Assert.DoesNotContain(actual.Builder.Labels, label => end.X > label.Left && end.X < label.Left + label.Width && MathF.Abs(end.Y - label.Y) < label.LineHeight / 2);
        }
    }
}
