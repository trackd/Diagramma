using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Parsing.Labels;

[Collection(SerialAllocations.Name)]
public sealed class DecodedRichLineTests {
    [Theory]
    [InlineData("<b>A&#10;B</b>", "A\nB")]
    [InlineData("<b>&#10;A&#10;&#10;B&#10;</b>", "\nA\n\nB\n")]
    [InlineData("<b>A#10;B</b>", "A\nB")]
    [InlineData("<b>A&#xA;B</b>", "A\nB")]
    public void DecodedBreaks_PreserveBlankLinesTextAndStyle(string source, string expected) {
        Assert.True(RichLabel.TryRead(source, false, out List<PixelTextLine>? lines, out string plain));
        Assert.Equal(expected, plain);
        Assert.Equal(expected.Split('\n'), lines.Select(line => string.Concat(line.Runs.Select(run => run.Text))));
        Assert.All(lines.SelectMany(line => line.Runs), run => {
            Assert.Equal(LabelDecoration.Bold, run.Decoration);
            Assert.DoesNotContain('\n', run.Text);
        });
    }

    [Fact]
    public void DecodedBreaks_KeepAdjacentStylesMonospaceAndSingleBulletOwnership() {
        var first = new PixelTextRun("before", LabelDecoration.Bold);
        var last = new PixelTextRun("after", LabelDecoration.Italic);
        List<PixelTextLine> lines = [new([first, new("A\n\nB", LabelDecoration.Bold, true), last], 1)];
        RichLabel.SplitDecodedLines(lines);
        Assert.Equal(new[] { 1, -1, -1 }, lines.Select(line => line.Bullet));
        Assert.Equal(first, lines[0].Runs[0]);
        Assert.Equal(last, lines[2].Runs[^1]);
        Assert.Equal(new PixelTextRun("A", LabelDecoration.Bold, true), lines[0].Runs[1]);
        Assert.Empty(lines[1].Runs);
        Assert.Equal(new PixelTextRun("B", LabelDecoration.Bold, true), lines[2].Runs[0]);
    }

    [Fact]
    public void UnaffectedRuns_KeepTheirListsAndAllocateNothing() {
        List<PixelTextRun> runs = [new("ordinary", LabelDecoration.Bold)];
        List<PixelTextLine> lines = [new(runs)];
        Assert.Equal(0, Allocations.Measure(() => RichLabel.SplitDecodedLines(lines)));
        Assert.Same(runs, Assert.Single(lines).Runs);
    }

    [Theory]
    [InlineData("classDiagram\nclass A[\"<b>Basic&#10;Shapes</b>\"]")]
    [InlineData("classDiagram\nnamespace N[\"<b>Basic&#10;Shapes</b>\"] {\nclass A\n}")]
    [InlineData("flowchart LR\nA[\"<b>Basic&#10;Shapes</b>\"]")]
    [InlineData("agentflow-beta\nA[\"<b>Basic&#10;Shapes</b>\"]")]
    [InlineData("stateDiagram-v2\nstate \"`**Basic&#10;Shapes**`\" as A")]
    [InlineData("architecture-beta\nservice a(server)[\"`**Basic&#10;Shapes**`\"]")]
    [InlineData("c4-beta container\nlegend off\ncontainer app \"<b>Basic&#10;Shapes</b>\"")]
    public void SharedConsumers_PaintSeparateStyledPhysicalLines(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            var svg = XDocument.Parse(Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()));
            XElement[] text = svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value is "Basic" or "Shapes").ToArray();
            Assert.Equal(new[] { "Basic", "Shapes" }, text.Select(element => element.Value));
            Assert.All(text, element => Assert.Equal("bold", (string?)element.Attribute("font-weight")));
            Assert.NotEqual((string?)text[0].Attribute("y"), (string?)text[1].Attribute("y"));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DecodedBreaks_DoNotReinterpretEscapedMarkupEntitiesOrBulletText() {
        List<PixelTextLine> lines = [new([new("A<br/>B\n- C &#10;", LabelDecoration.Bold)])];
        RichLabel.SplitDecodedLines(lines);
        Assert.Equal(new[] { -1, -1 }, lines.Select(line => line.Bullet));
        Assert.Equal("A<br/>B", Assert.Single(lines[0].Runs).Text);
        Assert.Equal("- C &#10;", Assert.Single(lines[1].Runs).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedHeaderBudgets_KeepRawSpansAndStyledLinesAcrossRetries(bool namespaced) {
        const string authored = "\"<b>Basic&#10;Shapes</b>\"";
        string source = namespaced ? "classDiagram\nnamespace N[" + authored + "] {\nclass A\n}" : "classDiagram\nclass A[" + authored + "]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 11 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(authored, document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 12 }));
        Assert.Contains(scene.Parts, part => part.Text == "Basic\nShapes");
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
