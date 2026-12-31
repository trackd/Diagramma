using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlGroupLabelTests {
    [Theory]
    [InlineData(13, true)]
    [InlineData(12, false)]
    public void HeaderStylesAndQuotes_DoNotConsumeTheDecodedLabelBudget(int limit, bool accepted) {
        const string source = "zenuml\ngroup \"Data\" #f00 services {Api}\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit });
        if (accepted) {
            Assert.NotNull(scene);
            Assert.False(document.HasErrors);
            Assert.Contains(scene!.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "Data services");
        }
        else {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
            Assert.Contains("services", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
        }
    }

    /// <summary>The expectations are Mermaid 13.0.0's: a group color is a hex color, and any other one is dropped with a warning.</summary>
    [Theory]
    [InlineData("group G #red {A}", "#red", "G", "")]
    [InlineData("group #blue G {A}", "#blue", "G", "")]
    [InlineData("group G #red services {A}", "#red", "G services", "")]
    [InlineData("group G #12 {A}", "#12", "G", "")]
    [InlineData("group G #F5F5o {A}", "#F5F5o", "G", "")]
    [InlineData("group G # {A}", "#", "G", "")]
    [InlineData("group G #123 #red {A}", "#red", "G", "#123")]
    public void OtherThanHexColors_AreDroppedWithAWarning(string body, string dropped, string label, string color) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidStyle), (warning.Severity, warning.Code));
        Assert.Equal(dropped, document.Text(warning.Span).ToString());
        int groups = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            groups++;
            Assert.Equal(label, group.GetLabelText());
            Assert.Equal(color, document.Text(group.ColorSpan).ToString());
            Assert.Equal(body, group.Node.Text.ToString());
        }
        Assert.Equal(1, groups);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Single(document.Diagnostics.ToArray());
    }

    /// <summary>13.0.0 paints a group in its author's colour, and in black or white what would not be read on it (render/group-ink.ts).</summary>
    [Fact]
    public void ADarkGroup_HasWhiteWordsAndLines() {
        string svg = Svg("zenuml\ngroup Dark #222222 {A\nB}\n// remark\nA->B: inside");
        Assert.Contains("fill=\"#222222\"/>", svg);
        foreach (string word in (ReadOnlySpan<string>)["Dark", "inside", "remark", "1"])
            Assert.Matches("fill=\"#ffffff\"[^>]*>" + word + "<", svg);
        Assert.DoesNotMatch("fill=\"#ffffff\"[^>]*>A<", svg);
        Assert.Contains("stroke=\"#ffffff\"", svg);
    }

    [Fact]
    public void WordsThatLeaveADarkGroup_KeepTheirColourOnTheFramesGround() {
        string svg = Svg("zenuml\ngroup Dark #222222 {A}\nB\nA->B: a message that is longer than the group");
        Assert.DoesNotMatch("fill=\"#ffffff\"[^>]*>a message", svg);
        // The arrow has a white edge above and below on the way out.
        Assert.Contains("stroke=\"#ffffff\" stroke-width=\"3\"", svg);
    }

    [Fact]
    public void ALightGroup_LeavesTheWordsAsTheyAre() {
        string svg = Svg("zenuml\ngroup Light #ffeecc {A\nB}\nA->B: inside");
        Assert.Contains("fill=\"#ffeecc\"/>", svg);
        Assert.DoesNotMatch("fill=\"#(ffffff|000000)\"[^>]*>inside<", svg);
    }

    private static string Svg(string source) {
        using var context = new MermaidParserContext();
        PixelScene? scene = OrNull.Arrange(context.ParseReused(source, ZenUmlParser.Instance), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        return FlatSvg.EncodeToString(scene!, new RasterOptions());
    }

    [Fact]
    public void CompoundHeader_PreservesTokenAndValueSpansWithIndependentDecodedParts() {
        const string source = "zenuml\ngroup \"Data\\nlayer\" #f00 and \"read\"\"write\" {Api}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int groups = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            groups++;
            Assert.Equal("Data\nlayer and read\"write", group.GetLabelText());
            Assert.Equal("#f00", document.Text(group.ColorSpan).ToString());
            ZenUmlGroupLabelParts parts = group.LabelParts;
            Assert.Equal(3, parts.Count);
            string[] tokens = ["\"Data\\nlayer\"", "and", "\"read\"\"write\""];
            string[] raw = ["Data\\nlayer", "and", "read\"\"write"];
            string[] decoded = ["Data\nlayer", "and", "read\"write"];
            int index = 0;
            foreach (ZenUmlGroupLabelPart part in parts) {
                Assert.Equal(tokens[index], document.Text(part.Span).ToString());
                Assert.Equal(raw[index], part.Text.ToString());
                Assert.Equal(decoded[index], part.GetText());
                Assert.Equal(parts[index].TextSpan, part.TextSpan);
                Assert.Equal(source.IndexOf(tokens[index], StringComparison.Ordinal), part.Span.Start);
                index++;
            }
            Assert.Equal(3, index);
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = parts[-1]; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { _ = parts[3]; });
        }
        Assert.Equal(1, groups);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyAndAbsentHeaderLabels_RemainDistinctSourceStates(bool authoredEmpty) {
        string source = authoredEmpty ? "zenuml\ngroup \"\" {Api}" : "zenuml\ngroup {Api}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int groups = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            groups++;
            Assert.Equal(string.Empty, group.GetLabelText());
            Assert.Equal(authoredEmpty ? 1 : 0, group.LabelParts.Count);
            Assert.Equal(authoredEmpty, group.LabelSpan.Start > 0);
            if (authoredEmpty) {
                Assert.Equal("\"\"", document.Text(group.LabelParts[0].Span).ToString());
                Assert.Equal(string.Empty, group.LabelParts[0].Text.ToString());
            }
            else {
                Assert.False(group.LabelParts.GetEnumerator().MoveNext());
            }
        }
        Assert.Equal(1, groups);
    }

    [Fact]
    public void ContextReuse_ResetsTheGroupPartRangeAndValues() {
        using var context = new MermaidParserContext();
        context.ParseReused("zenuml\ngroup Old header words {Api}", ZenUmlParser.Instance);
        MermaidDocument document = context.ParseReused("zenuml\ngroup \"New label\" {Store}", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int groups = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            groups++;
            Assert.Equal(1, group.LabelParts.Count);
            Assert.Equal("New label", group.LabelParts[0].GetText());
            Assert.Equal("New label", group.GetLabelText());
        }
        Assert.Equal(1, groups);
    }
}
