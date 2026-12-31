using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Themes;

[Collection(SerialImaging.Name)]
public sealed class EdgeLabelThemeRolesTests {
    public static TheoryData<string, bool> Families() {
        var data = new TheoryData<string, bool>();
        foreach (string family in new[] { "agentflow", "flowchart", "class", "er", "state", "requirement", "block", "usecase" }) {
            foreach (bool modern in new[] { false, true })
                data.Add(family, modern);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void ExplicitRoles_ReachEdgeTextBackgroundAndCpuPaint(string family, bool modern) {
        string source = "%%{init:{\"theme\":\"base\",\"themeVariables\":{\"" + family
            + "EdgeLabelColor\":\"#b02060\",\"" + family + "EdgeLabelBackground\":\"#fff0d0\"}}}%%\n" + Body(family);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        Assert.Empty(document.Diagnostics.ToArray());
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XNamespace ns = "http://www.w3.org/2000/svg";
        string label = family == "requirement" ? "satisfies" : family == "usecase" ? "extend" : "Uses";
        Assert.Contains(svg.Descendants(ns + "text"), text => text.Value.Contains(label, StringComparison.Ordinal)
            && (string?)text.Attribute("fill") == "#b02060");
        XElement background = Assert.Single(svg.Descendants(ns + "rect"), rectangle => (string?)rectangle.Attribute("fill") == "#fff0d0");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int x = (int)MathF.Ceiling(Number(background, "x") + 2);
        int y = (int)MathF.Floor(Number(background, "y") + (Number(background, "height") / 2));
        int pixel = ((y * raster.Width) + x) * 4;
        Assert.Equal(new byte[] { 255, 240, 208, 255 }, raster.Pixels.Span.Slice(pixel, 4).ToArray());
    }

    [Fact]
    public void SourceLinkColor_OverridesTheThemeLabelRole() {
        const string source = "%%{init:{\"themeVariables\":{\"flowchartEdgeLabelColor\":\"#b02060\"}}}%%\nflowchart LR\nA -->|Uses| B\nlinkStyle 0 color:#123456";
        using var context = new MermaidParserContext();
        PixelScene scene = Scene(context.ParseReused(source), true);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), text => text.Name.LocalName == "text" && text.Value == "Uses" && (string?)text.Attribute("fill") == "#123456");
    }

    [Fact]
    public void InvalidRole_WarnsAtItsValueAndLeavesTheDiagramDrawable() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"themeVariables\":{\"flowchartEdgeLabelColor\":\"var(--missing)\"}}}%%\nflowchart LR\nA -->|Uses| B");
        for (int retry = 0; retry < 2; retry++) {
            Scene(document, true);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Contains("var(--missing)", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
        }
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private static string Body(string family) => family switch {
        "agentflow" => "agentflow-beta\nA -->|Uses| B",
        "flowchart" => "flowchart LR\nA -->|Uses| B",
        "class" => "classDiagram\nA --> B : Uses",
        "er" => "erDiagram\nA ||--|| B : Uses",
        "state" => "stateDiagram-v2\nA --> B : Uses",
        "block" => "block-beta\ncolumns 2\nA B\nA--\"Uses\"-->B",
        "usecase" => "usecase-beta\nA(\"Base\")\nB(\"Extended\")\nB ..> : extend A",
        _ => "requirementDiagram\nrequirement reliable {\nid: 1\ntext: Preserve source data\nrisk: high\nverifymethod: test\n}\nelement renderer {\ntype: software\n}\nrenderer - satisfies -> reliable",
    };

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
