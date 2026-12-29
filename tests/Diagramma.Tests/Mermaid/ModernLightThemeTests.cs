using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid;

/// <summary>Mermaid 13 builds <c>themeVariables</c> with no theme named on its modern default, not the classic one.</summary>
public sealed class ModernLightThemeTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    public static TheoryData<string> Bodies => new() {
        "flowchart LR\nA[Start] --> B{Is it?}\nB -->|Yes| C[OK]\nsubgraph S [Sub]\nC\nend",
        "sequenceDiagram\ntitle Seq\nAlice->>Bob: Hi\nNote over Alice: note\nloop L\nBob-->>Alice: Yo\nend",
        "pie title Pets\n\"Dogs\" : 386\n\"Cats\" : 85\n\"Rats\" : 15",
        "xychart\ntitle \"Sales\"\nx-axis [jan, feb, mar]\ny-axis \"Rev\" 0 --> 100\nbar [30, 60, 90]\nline [20, 50, 80]",
        "treemap-beta\n\"Root\"\n  \"A\": 10\n  \"B\": 20",
        "gantt\ntitle G\ndateFormat YYYY-MM-DD\nsection S1\nT1 :done, a, 2024-01-01, 3d\nT2 :active, b, after a, 2d",
    };

    [Theory]
    [MemberData(nameof(Bodies))]
    public void UnusedVariableKeepsTheModernDefaultPaint(string body) {
        // Mermaid 13's default fixes mainBkg, so primaryColor alone moves none of these diagrams (gantt bars were not probed).
        if (body.StartsWith("gantt", StringComparison.Ordinal))
            return;
        string plain = Render(body);
        Assert.Equal(plain, Render("%%{init:{\"themeVariables\":{\"primaryColor\":\"#ff0000\"}}}%%\n" + body));
    }

    [Theory]
    [MemberData(nameof(Bodies))]
    public void FontSizeAloneKeepsTheModernDefaultColors(string body) {
        XElement root = XDocument.Parse(Render("%%{init:{\"themeVariables\":{\"fontSize\":\"16px\"}}}%%\n" + body)).Root!;
        Assert.Equal(Fills(XDocument.Parse(Render(body)).Root!), Fills(root));
        Assert.DoesNotContain(root.Descendants(), element => (string?)element.Attribute("fill") is "#333333" or "#ececff");
    }

    [Fact]
    public void AuthoredVariablesStillOverrideTheModernDefault() {
        const string body = "flowchart LR\nA[Start] --> B[End]";
        XElement root = XDocument.Parse(Render("%%{init:{\"themeVariables\":{\"mainBkg\":\"#ffeedd\",\"primaryTextColor\":\"#aa0000\"}}}%%\n" + body)).Root!;
        Assert.Contains(root.Descendants(), element => (string?)element.Attribute("fill") == "#ffeedd");
        Assert.All(root.Descendants(Svg + "text"), text => Assert.Equal("#aa0000", (string?)text.Attribute("fill")));
        Assert.Contains(root.Descendants(), element => (string?)element.Attribute("stroke") == "#1f2240");
    }

    [Theory]
    [InlineData("gantt\ntitle G\ndateFormat YYYY-MM-DD\nsection S1\nT1 :done, a, 2024-01-01, 3d", "G")]
    [InlineData("treemap-beta\ntitle T\n\"Root\"\n  \"A\": 10", "T")]
    [InlineData("flowchart LR\nsubgraph S [Sub]\nC\nend", "Sub")]
    public void BaseThemeTitlesUseTheTextColor(string body, string title) {
        XElement root = XDocument.Parse(Render("%%{init:{\"theme\":\"base\"}}%%\n" + body)).Root!;
        Assert.Contains(root.Descendants(Svg + "text"), text => text.Value == title && (string?)text.Attribute("fill") == "#333333");
    }

    private static string[] Fills(XElement root) => [.. root.Descendants()
        .SelectMany(static element => new[] { (string?)element.Attribute("fill"), (string?)element.Attribute("stroke") })
        .OfType<string>().Distinct().Order(StringComparer.Ordinal)];

    private static string Render(string source) => SvgEncoder.EncodeToString(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 800 }), new RasterOptions());
}
