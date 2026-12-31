using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Themes;

public sealed class ModernDarkThemeTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Directive = "%%{init:{\"theme\":\"dark\"}}%%\n";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecentParserIdentityFixesRetainConnectedEndpointsInModernThemes(bool dark) {
        DiagramTheme theme = dark ? DiagramTheme.Dark : DiagramTheme.Default;
        foreach (string source in new[] {
            "flowchart LR\nservice:client --> service:target",
            "sequenceDiagram\nparticipant client as Client\nparticipant target as Original\nparticipant target as\nclient->>target: Read",
        }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            string prefix = source.StartsWith("flowchart", StringComparison.Ordinal) ? "service:" : string.Empty;
            Assert.Equal(prefix + "client", scene.Parts[edge.From].Id);
            Assert.Equal(prefix + "target", scene.Parts[edge.To].Id);
            if (prefix.Length == 0)
                Assert.Equal(string.Empty, scene.Parts[edge.To].Text);
        }
    }

    [Theory]
    [InlineData("flowchart LR\nA[ALPHA] -->|TRANSFER| B[BETA]")]
    [InlineData("classDiagram\nclass Account {\n+String name\n+save() bool\n}\nAccount <|-- Admin")]
    [InlineData("erDiagram\nCUSTOMER ||--o{ ORDER : places\nCUSTOMER {\nstring name\n}")]
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nloop RETRY\nA->>B: REQUEST\nend")]
    [InlineData("stateDiagram-v2\n[*] --> Active\nstate Active {\n[*] --> Idle\nIdle --> Busy: START\n}\nActive --> [*]")]
    [InlineData("mindmap\n  root((CENTRAL))\n    ALPHA\n    BETA")]
    [InlineData("packet-beta\n0-7: \"HEADER\"\n8-15: \"PAYLOAD\"")]
    [InlineData("pie title SHARES\n\"ALPHA\": 25\n\"BETA\": 75")]
    public void SourceDarkAndHostDarkKeepTheSameModernGeometryAndPaint(string body) {
        string host = Render(body, DiagramTheme.Dark);
        Assert.Equal(host, Render(Directive + body, DiagramTheme.Default));
        Assert.Equal(host, Render("---\nconfig:\n  theme: dark\n---\n" + body, DiagramTheme.Default));
        XElement root = XDocument.Parse(host).Root!;
        Assert.Contains(root.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#13141f");
        Assert.DoesNotContain(root.Descendants(), element => (string?)element.Attribute("fill") is "#fdf4ff" or "#f0fdfa");
        Assert.All(root.Descendants(Svg + "text"), text => Assert.Contains(text.Attribute("fill")!.Value, new[] { "#e8e9f7", "#fff5ad" }));
    }

    [Fact]
    public void DarkClassRetainsColoredCompartmentsAndLightInheritanceArrow() {
        XElement root = XDocument.Parse(Render(Directive + "classDiagram\nA <|-- B", DiagramTheme.Default)).Root!;
        foreach (string accent in new[] { "#e879f9", "#2dd4bf" })
            Assert.Contains(root.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("stroke") == accent);
        Assert.True(root.Descendants(Svg + "line").Count(line => (string?)line.Attribute("stroke") is "#e879f9" or "#2dd4bf") >= 4);
        Assert.Contains(root.Descendants(), element => (string?)element.Attribute("stroke") == "#e8e9f7");
        Assert.All(root.Descendants(Svg + "text"), text => Assert.Equal("14", (string?)text.Attribute("font-size")));
    }

    [Fact]
    public void DefaultDarkInkAndAccentsHaveUsableContrast() {
        DiagramTheme theme = DiagramTheme.Dark;
        Assert.True(Contrast(theme.NodeText.Rgb, theme.NodeFill.Rgb) >= 7);
        Assert.True(Contrast(theme.Line.Rgb, theme.Background.Rgb) >= 7);
        Assert.True(Contrast(theme.NodeStroke.Rgb, theme.NodeFill.Rgb) >= 3);
        Assert.True(Contrast(theme.NoteText.Rgb, theme.NoteFill.Rgb) >= 7);
        for (int i = 0; i < 12; i++) {
            SceneStyle slot = theme.SlotStyle(i);
            Assert.True(Contrast(slot.Stroke.Rgb, slot.Fill.Rgb) >= 3);
        }
    }

    [Fact]
    public void AuthoredAndHostOverridesRemainAuthoritative() {
        const string body = "flowchart LR\nA --> B";
        using var context = new MermaidParserContext();
        MermaidDocument source = context.ParseReused("%%{init:{\"theme\":\"dark\",\"themeVariables\":{\"mainBkg\":\"#123456\",\"nodeBorder\":\"#abcdef\",\"nodeTextColor\":\"#fedcba\",\"lineColor\":\"#aabbcc\",\"pie2\":\"#112233\"}}}%%\n" + body);
        LayoutSettings resolved = ThemeReader.Apply(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(0x123456, resolved.Theme!.NodeFill);
        Assert.Equal(0xabcdef, resolved.Theme.NodeStroke);
        Assert.Equal(0xfedcba, resolved.Theme.NodeText);
        Assert.Equal(0xaabbcc, resolved.Theme.Line);
        Assert.Equal(0x112233, resolved.Theme.Pie[1]);
        DiagramTheme host = DiagramTheme.Dark with { NodeFill = 0x112233, NodeText = 0xffffff };
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = host });
        Assert.Equal(host, scene.Theme);
        Assert.Equal(DiagramTheme.ClassicDark.NodeFill, DiagramTheme.FromMermaid("classic-dark")!.NodeFill);
        Assert.False(DiagramTheme.ClassicDark.ReduxColorSlots);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DarkSequencePreservesGenericHostAndSourcePaintRoles(bool authored) {
        const string body = "sequenceDiagram\nparticipant A as ALPHA\nparticipant B as BETA\nloop RETRY\nA->>B: REQUEST\nend";
        DiagramTheme host = DiagramTheme.Dark with { ActorStroke = 0xff0000, ActorText = 0x00ff00, Line = 0xaabbcc, Text = 0xabcdef };
        string source = authored ? "%%{init:{\"theme\":\"dark\",\"themeVariables\":{\"actorBorder\":\"#ff0000\",\"actorTextColor\":\"#00ff00\",\"lineColor\":\"#aabbcc\",\"textColor\":\"#abcdef\"}}}%%\n" + body : body;
        XElement root = XDocument.Parse(Render(source, authored ? DiagramTheme.Default : host)).Root!;
        Assert.Equal("#abcdef", (string?)Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "REQUEST").Attribute("fill"));
        Assert.Equal("#00ff00", (string?)Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "[RETRY]").Attribute("fill"));
        // The dark theme writes signalColor and the frame border itself, whatever the source's lineColor and actorBorder.
        Assert.Contains(root.Descendants(Svg + "line"), line => (string?)line.Attribute("stroke") == (authored ? "#bdbccc" : "#ff0000"));
        Assert.Contains(root.Descendants(Svg + "polygon"), arrow => (string?)arrow.Attribute("fill") == (authored ? "#ffffff" : "#aabbcc"));
    }

    [Fact]
    public void DarkPacketUsesNativeTintedFieldSurfaces() {
        XElement root = XDocument.Parse(Render(Directive + "packet-beta\n0-7: \"HEADER\"\n8-15: \"PAYLOAD\"", DiagramTheme.Default)).Root!;
        Assert.Contains(root.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#352442");
        Assert.Contains(root.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#173339");
    }

    private static string Render(string source, DiagramTheme theme) => FlatSvg.EncodeToString(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme, Width = 800 }), new RasterOptions());

    private static double Contrast(int first, int second) {
        static double Luminance(int rgb) {
            static double Linear(int value) {
                double channel = value / 255.0;
                return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
            }
            return (Linear((rgb >> 16) & 255) * 0.2126) + (Linear((rgb >> 8) & 255) * 0.7152) + (Linear(rgb & 255) * 0.0722);
        }
        double a = Luminance(first), b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
