namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4ElementStyleOrderTests {
    [Theory]
    [InlineData("white,color:red")]
    [InlineData("rgb(1,2,3")]
    public void ColorArguments_AreSingleValuesRatherThanCssDeclarations(string value) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"" + value + "\")");
            PixelGraph.Box node = Assert.Single(Arrange(document, modern).Boxes);
            Assert.Equal(C4Palette.Fill(modern, "system", false), node.Fill);
            Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, node.Color);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
            Assert.Equal(value, document.Text(warning.Span).ToString());
            Assert.False(document.HasErrors);
        }
    }

    [Fact]
    public void EffectiveStyleFields_KeepOriginalSpansAndReuseWithoutAllocations() {
        const string source = "C4Context\nSystem(a,\"First\")\nUpdateElementStyle(a,$bgColor=\"red\")\nSystem(a,\"Last\")\nUpdateElementStyle(a,\"\",\"lime\")";
        using var context = new MermaidParserContext();
        SourceSpan fill = default, font = default;
        bool read = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
            read = C4Arguments.Read(document, document.FindId("a"), fields, out _, out _, includeStyles: true);
            fill = fields[(int)C4Arguments.Role.BackgroundColor];
            font = fields[(int)C4Arguments.Role.FontColor];
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(read);
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("\"\"", document.Text(fill).ToString());
        Assert.Equal("\"lime\"", document.Text(font).ToString());
        Assert.True(fill.Start > source.LastIndexOf("UpdateElementStyle", StringComparison.Ordinal));
        Assert.Empty(document.Diagnostics.ToArray());
        MermaidDocument fresh = context.ParseReused("C4Context\nSystem(a,\"Fresh\")");
        Span<SourceSpan> unstyled = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
        Assert.True(C4Arguments.Read(fresh, fresh.FindId("a"), unstyled, out _, out _, includeStyles: true));
        Assert.Equal(default, unstyled[(int)C4Arguments.Role.BackgroundColor]);
        Assert.Equal(default, unstyled[(int)C4Arguments.Role.FontColor]);
    }

    [Theory]
    [InlineData("UpdateElementStyle(a,$bgColor=\"red\")\nSystem(a,\"Target\")")]
    [InlineData("System(a,\"Target\")\nUpdateElementStyle(missing,$bgColor=\"red\")")]
    [InlineData("UpdateElementStyle(group,$bgColor=\"red\")\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"Target\")\n}")]
    public void StylesBeforeTheFirstDeclarationOrForMissingAliases_AreNoops(string body) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\n" + body);
            PixelGraph graph = Arrange(document, modern);
            Assert.Equal(C4Palette.Fill(modern, "system", false), Assert.Single(graph.Boxes, box => box.Id == "a").Fill);
            PixelGraph.Box? group = graph.Boxes.SingleOrDefault(box => box.Id == "group");
            if (group is not null) {
                using var baseline = new MermaidParserContext();
                PixelGraph unstyled = Arrange(baseline.ParseReused("C4Context\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"Target\")\n}"), modern);
                Assert.Equal(Assert.Single(unstyled.Boxes, box => box.Id == "group").Style, group.Style);
            }
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("System(a,\"First\")\nUpdateElementStyle(a,\"red\")\nSystem_Ext(a,\"Last\")", 0xff0000)]
    [InlineData("System(a,\"First\")\nUpdateElementStyle(a,\"red\")\nSystem(a,\"Last\",$bgColor=\"blue\")", 0x0000ff)]
    [InlineData("System(a,\"First\",$bgColor=\"red\")\nSystem(a,\"Last\")", 0xff0000)]
    public void EffectiveColors_FollowDeclarationAndStyleSourceOrder(string body, int fill) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\n" + body);
            PixelGraph graph = Arrange(document, modern);
            PixelGraph.Box node = Assert.Single(graph.Boxes);
            Assert.Equal(fill, node.Fill);
            Assert.Contains("Last", node.Label);
            Assert.Contains("Last", document.Text(node.SourceSpan!.Value).ToString());
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyPositionalColors_ResetToDefaultsInsteadOfRetainingEarlierColors(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,\"red\",\"lime\",\"green\")\nUpdateElementStyle(a,\"\",\"\",\"\")");
        PixelGraph.Box node = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal(C4Palette.Fill(modern, "system", false), node.Fill);
        Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, node.Color);
        Assert.Equal(C4Palette.Stroke(modern, "system", false), node.Stroke);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResettingFontOrBorder_PreservesOtherEffectiveFieldsAndReadableInk(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument font = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,\"white\",\"red\",\"green\")\nUpdateElementStyle(a,$bgColor=\"white\",\"\")");
        PixelGraph.Box one = Assert.Single(Arrange(font, modern).Boxes);
        Assert.Equal(0xffffff, one.Fill);
        Assert.Equal(modern ? C4Palette.IndigoText : 0, one.Color);
        Assert.Equal(0x008000, one.Stroke);
        Assert.Empty(font.Diagnostics.ToArray());
        MermaidDocument border = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,\"red\",\"lime\",\"green\")\nUpdateElementStyle(a,$fontColor=\"lime\",$bgColor=\"red\",\"\")");
        PixelGraph.Box two = Assert.Single(Arrange(border, modern).Boxes);
        Assert.Equal(0xff0000, two.Fill);
        Assert.Equal(0x00ff00, two.Color);
        Assert.Equal(C4Palette.Stroke(modern, "system", false), two.Stroke);
        Assert.Empty(border.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidFinalColor_FallsBackAndReportsTheOriginalValueSpan(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,\"red\")\nUpdateElementStyle(a,$bgColor=\"not-a-color\")");
        PixelGraph.Box node = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal(C4Palette.Fill(modern, "system", false), node.Fill);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal("not-a-color", document.Text(warning.Span).ToString());
        Assert.False(document.HasErrors);
    }

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
