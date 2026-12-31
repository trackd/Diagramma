using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// Legacy C4's element palette from the theme (diagram-c4 theme/table.ts, render/paint.ts; D909): the sixteen
/// <c>c4&lt;Group&gt;BgColor</c> and <c>c4&lt;Group&gt;BorderColor</c> variables under the config's <c>&lt;kind&gt;_bg_color</c>, the
/// text's <c>c4ElementTextColor</c> and <c>c4ElementAltTextColor</c>, and the title's <c>c4TitleColor</c>. Checked against
/// mermaid 13.0.0's drawings of the same sources.
/// </summary>
public sealed class C4LegacyPaletteTests {
    private static readonly (string Macro, string Variable)[] Groups = [
        ("Person", "c4Person"), ("Person_Ext", "c4ExternalPerson"), ("System", "c4System"), ("SystemDb_Ext", "c4ExternalSystem"),
        ("ContainerQueue", "c4Container"), ("Container_Ext", "c4ExternalContainer"), ("ComponentDb", "c4Component"), ("Component_Ext", "c4ExternalComponent"),
    ];

    public static TheoryData<string, string, bool> GroupCases() {
        var data = new TheoryData<string, string, bool>();
        foreach ((string? macro, string? variable) in Groups) {
            foreach (bool modern in new[] { false, true })
                data.Add(macro, variable, modern);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(GroupCases))]
    public void GroupVariables_PaintTheirGroupsFillAndOutline(string macro, string variable, bool modern) {
        string source = "%%{init:{\"themeVariables\":{\"" + variable + "BgColor\":\"#ff0001\",\"" + variable + "BorderColor\":\"#ff0002\"}}}%%\nC4Context\n"
            + macro + "(a,\"Target\")\nSystem(b,\"Other\")";
        PixelGraph graph = Arrange(source, modern, out MermaidDocument? document);
        PixelGraph.Box box = Assert.Single(graph.Boxes, item => item.Label.StartsWith("Target", StringComparison.Ordinal));
        Assert.Equal(0xff0001, box.Fill);
        Assert.Equal(0xff0002, box.Stroke);
        // Each variable is its own group's: the other element keeps the theme's system palette.
        PixelGraph.Box other = Assert.Single(graph.Boxes, item => item.Label.StartsWith("Other", StringComparison.Ordinal));
        if (variable != "c4System") {
            Assert.Equal(C4Palette.Fill(modern, "system", false), other.Fill);
            Assert.Equal(C4Palette.Stroke(modern, "system", false), other.Stroke);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ConfigAndElementStyle_WinOverTheThemeVariables() {
        const string source = "%%{init:{\"themeVariables\":{\"c4SystemBgColor\":\"#ff0001\",\"c4SystemBorderColor\":\"#ff0002\"},\"c4\":{\"system_bg_color\":\"#00aa01\"}}}%%\n"
            + "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nUpdateElementStyle(b,$bgColor=\"#0000a1\",$borderColor=\"#0000a2\")";
        PixelGraph graph = Arrange(source, true, out _);
        Assert.Equal((0x00aa01, 0xff0002), (graph.Boxes[0].Fill ?? -1, graph.Boxes[0].Stroke));
        Assert.Equal((0x0000a1, 0x0000a2), (graph.Boxes[1].Fill ?? -1, graph.Boxes[1].Stroke));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ElementText_IsTheThemesInkAndTheAlternativeOnAChosenFillItDoesNotReadOn(bool modern) {
        const string source = "%%{init:{\"themeVariables\":{\"c4ElementTextColor\":\"#00ff11\",\"c4ElementAltTextColor\":\"#0000a2\"}}}%%\n"
            + "C4Context\nSystem(a,\"Plain\")\nSystem(b,\"Dark\")\nSystem(c,\"Light\")\nUpdateElementStyle(b,$bgColor=\"#202020\")\nUpdateElementStyle(c,$bgColor=\"#f0fff0\")";
        PixelGraph graph = Arrange(source, modern, out MermaidDocument? document);
        Assert.Equal(0x00ff11, graph.Boxes[0].Color);
        // #00ff11 reads on #202020; on #f0fff0 it does not, and #0000a2 reads better.
        Assert.Equal(0x00ff11, graph.Boxes[1].Color);
        Assert.Equal(0x0000a2, graph.Boxes[2].Color);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Mermaid13Default_IsTheIndigoFamilysPalette() {
        PixelGraph graph = Arrange("C4Context\nPerson(p,\"P\")\nSystem(s,\"S\")\nContainer(c,\"C\")\nComponent(m,\"M\")\nPerson_Ext(px,\"PX\")\nSystem_Ext(sx,\"SX\")\nContainer_Ext(cx,\"CX\")\nComponent_Ext(mx,\"MX\")", true, out _);
        // color-mix(mainBkg #f0f1fe, nodeBorder #6a6fdc) at 24 %, 12 %, none, and half way to the page; externals from #f5f5f7 and #8b8d9c.
        Assert.Equal(new[] { 0xd0d2f6, 0xe0e1fa, 0xf0f1fe, 0xf8f8fe, 0xdcdce1, 0xe8e9ec, 0xf5f5f7, 0xfafafb }, graph.Boxes.Select(box => box.Fill ?? -1));
        Assert.Equal(new[] { 0x6a6fdc, 0x6a6fdc, 0x6a6fdc, 0x6a6fdc, 0x8b8d9c, 0x8b8d9c, 0x8b8d9c, 0x8b8d9c }, graph.Boxes.Select(box => box.Stroke));
        Assert.All(graph.Boxes, box => Assert.Equal(0x1f2240, box.Color));
    }

    [Fact]
    public void Mermaid13Dark_TakesTheDarkExternalsAndBoundaryInk() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(s,\"S\")\nContainer_Ext(cx,\"CX\")\nBoundary(g,\"G\") {\nSystem(t,\"T\")\n}");
        string? title = null;
        DiagramTheme theme = DiagramTheme.Dark;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, ref title));
        PixelGraph.Box[] cards = graph.Boxes.Where(box => box.Shape != ShapeKind.Cluster).ToArray();
        Assert.Equal(ThemeVariablesMix(theme.NodeStroke.Rgb, theme.NodeFill.Rgb, 0.12), cards[0].Fill);
        Assert.Equal((0x1d1e2b, 0x7d7f92), (cards[1].Fill ?? -1, cards[1].Stroke));
        Assert.Equal(theme.Text, cards[0].Color);
        Assert.Equal(0xb9bbd0, Assert.Single(graph.Boxes, box => box.Shape == ShapeKind.Cluster).Stroke);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TitleColor_PaintsTheLegacyTitle(bool modern) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init:{\"themeVariables\":{\"c4TitleColor\":\"#0000a3\"}}}%%\nC4Context\ntitle Bank\nSystem(a,\"A\")",
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("#0000a3", (string?)Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Bank").Attribute("fill"));
    }

    [Fact]
    public void InvalidGroupVariable_WarnsAndDrawsTheThemesColor() {
        PixelGraph graph = Arrange("%%{init:{\"themeVariables\":{\"c4SystemBgColor\":\"not-a-color\"}}}%%\nC4Context\nSystem(a,\"A\")", true, out MermaidDocument? document);
        Assert.Equal(C4Palette.Fill(true, "system", false), graph.Boxes[0].Fill);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(document.Diagnostics.ToArray()).Severity);
    }

    private static int ThemeVariablesMix(int over, int under, double alpha) {
        int result = 0;
        for (int shift = 16; shift >= 0; shift -= 8)
            result |= (int)Math.Round((((over >> shift) & 255) * alpha) + (((under >> shift) & 255) * (1 - alpha))) << shift;
        return result;
    }

    private static PixelGraph Arrange(string source, bool modern, out MermaidDocument document) {
        var context = new MermaidParserContext();
        document = context.ParseReused(source);
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
