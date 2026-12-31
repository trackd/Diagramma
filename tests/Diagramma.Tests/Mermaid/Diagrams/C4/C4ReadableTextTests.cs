using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4ReadableTextTests {
    public static TheoryData<bool, string> ElementRoles() {
        var data = new TheoryData<bool, string>();
        foreach (object[]? role in C4FontSizeTests.ElementRoles())
            data.Add((bool)role[0], (string)role[1]);
        return data;
    }

    private static double Luminance(int rgb) {
        static double Linear(int value) {
            return value / 255.0 <= 0.04045 ? value / 255.0 / 12.92 : Math.Pow(((value / 255.0) + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear((rgb >> 16) & 255)) + (0.7152 * Linear((rgb >> 8) & 255)) + (0.0722 * Linear(rgb & 255));
    }

    [Theory]
    [MemberData(nameof(ElementRoles))]
    public void DefaultCardText_HasReadableContrastAcrossEveryRole(bool modern, string macro) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\n" + macro + "(a,\"Target\")");
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title);
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "Target");
        double background = Luminance(graph.Boxes[0].Fill!.Value), foreground = Luminance(label.Color.Rgb);
        double contrast = (Math.Max(background, foreground) + 0.05) / (Math.Min(background, foreground) + 0.05);
        Assert.True(contrast >= 4.5, macro + " text contrast is " + contrast);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitFontColor_OverridesTheAutomaticDefault(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nComponent_Ext(a,\"Target\")\nUpdateElementStyle(a,$fontColor=\"#112233\")");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        Assert.Equal("#112233", (string?)label.Attribute("fill"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PaleExternalCards_KeepDarkTextThroughSvgAndCpu(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nComponent_Ext(a,\"Target\")");
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        string ink = modern ? "#1f2240" : "#000000";
        Assert.Equal(ink, (string?)label.Attribute("fill"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool hasTextInk = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            hasTextInk |= pixels[i] == (modern ? 0x1f : 0) && pixels[i + 1] == (modern ? 0x22 : 0) && pixels[i + 2] == (modern ? 0x40 : 0) && pixels[i + 3] == 255;
        Assert.True(hasTextInk);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>A relation of an element to itself has no way to go: with a side named, it is a loop at the element's side too.</summary>
    [Theory]
    [InlineData("Rel_L")]
    [InlineData("Rel_R")]
    [InlineData("Rel_U")]
    [InlineData("Rel_D")]
    public void LoopWithASide_StandsBesideItsElement(string relation) {
        string[] sides = ["Rel", relation];
        string[] texts = Array.ConvertAll(sides, side => MermaidDiagram.ArrangeText($"C4Context\nSystemQueue(a, \"A\")\n{side}(a, a, \"1\")\n{side}(a, a, \"2\")\n{side}(a, a, \"3\")\n{side}(a, a, \"4\")", new TextLayoutOptions { Width = 160 })!.ToText(CellCharset.Unicode));
        Assert.Equal(texts[0], texts[1]);
    }

    /// <summary>A loop's label that gives way to the label of the line to the next element goes past the loop's curve, not onto it.</summary>
    [Fact]
    public void LabelOfALoop_StandsClearOfTheLoop() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Component\nContainerDb(a, \"Cache\", \"Stock\")\nSystem_Ext(b, \"Queue\", \"Queue\")\nRel_U(b, a, \"Reads\", \"Mail\")\nRelIndex(5, a, a, \"Web\")");
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        // The curve ends 14 px below the line between the elements.
        float line = Assert.Single(scene.Labels, label => label.Value == "Reads").Y + 8;
        Assert.InRange(Assert.Single(scene.Labels, label => label.Value == "Web").Y - line, 24, 40);
    }

    /// <summary>A long label on a relation to itself goes under the row, as in Mermaid 13 (948 by 123 and 632 by 138), and pushes no element away; a short one keeps its room before the next.</summary>
    [Fact]
    public void LongLabelOfALoop_WidensNoRow() {
        const string label = "Reads every order again and writes the totals to the ledger before the next run starts";
        Assert.Equal((948, 123), Size($"System(a, \"Orders\")\nSystem(b, \"Ledger\")\nSystem(c, \"Mail\")\nRel(b, b, \"{label}\")"));
        Assert.Equal((632, 138), Size($"System(a, \"Orders\")\nSystem(b, \"Ledger\")\nRel(a, a, \"{label}\", \"HTTPS\")\nRel(a, b, \"Uses\")"));
        Assert.True(Size("System(a, \"Orders\")\nSystem(b, \"Ledger\")\nRel(a, a, \"Retries\")\nRel(a, b, \"Uses\")").Width > 632);

        static (int Width, int Height) Size(string body) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("C4Context\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            (int Width, int Height) size = scene.GetSize();
            return ((int)MathF.Round(size.Width), (int)MathF.Round(size.Height));
        }
    }
}
