using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>
/// Class's theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-class theme/table.ts, render/render.ts,
/// layout/prepare.ts), in the classic and the default theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ClassThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "classDiagram\n  class Animal {\n    +int age\n  }\n  Animal \"1\" *-- \"many\" Leg : has\n  Animal ()-- Api\n";

    /// <summary>
    /// Multiplicities are drawn in classTerminalFontSize: 11 px in every theme family unset, whatever the diagram's font size,
    /// and the author's size where it is set.
    /// </summary>
    [Theory]
    [InlineData(true, "", 11)]
    [InlineData(false, "", 11)]
    [InlineData(true, "    classTerminalFontSize: 20\n", 20)]
    [InlineData(false, "    classTerminalFontSize: 20\n", 20)]
    public void Multiplicities_TakeTheTerminalFontSize(bool classic, string variable, float size) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    fontSize: 16px\n" + variable + "---\n" + Body, classic);
        foreach (string end in (string[])["1", "many"])
            Assert.Equal(size, Size(svg.Descendants(Svg + "text").First(text => text.Value == end)));
        Assert.True(Size(svg.Descendants(Svg + "text").First(static text => text.Value == "has")) > 11);
    }

    /// <summary>classText inks the class texts and a lollipop's interface name, not the relation labels.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClassText_InksClassesAndInterfaces(bool classic) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    classText: '#cc0000'\n---\n" + Body, classic);
        string? Fill(string value) {
            return (string?)svg.Descendants(Svg + "text").Where(text => text.Value == value).Select(static text => text.Attribute("fill")).Last();
        }

        Assert.Equal("#cc0000", Fill("Leg"));
        Assert.Equal("#cc0000", Fill("Api"));
        Assert.Equal("#cc0000", Fill("Animal"));
        Assert.NotEqual("#cc0000", Fill("has"));
    }

    /// <summary>
    /// The class.* keys Mermaid 13 no longer reads draw nothing different (render-diff SAME in Node, and no read in diagram-class
    /// outside generated/ and the specs: config-key-gaps.txt); Diagramma draws the same SVG with each of them set.
    /// </summary>
    [Theory]
    [InlineData("arrowMarkerAbsolute", "true")]
    [InlineData("dividerMargin", "57")]
    [InlineData("textHeight", "57")]
    public void InertKeys_ChangeNothing(string key, string value) {
        Assert.Equal(Text(Body), Text("---\nconfig:\n  class:\n    " + key + ": " + value + "\n---\n" + Body));

        static string Text(string source) {
            return Draw(source, false).ToString(SaveOptions.DisableFormatting);
        }
    }

    private static float Size(XElement text) {
        string? size = (string?)text.Attribute("font-size") ?? (string?)text.Ancestors().Select(static e => e.Attribute("font-size")).FirstOrDefault(static a => a is not null);
        return float.Parse(size!.Replace("px", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>
    /// Under neo a class box, its two dividers and its namespace are stroked with the theme's gradient, and a note is not
    /// (diagram-class render/render.ts); a level divider is lifted a hair, or a browser would not draw it.
    /// </summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesClassesInTheGradient() {
        XElement svg = Draw("---\nconfig:\n  theme: neo\n---\nclassDiagram\n  namespace N {\n    class A {\n      +a\n    }\n  }\n  note for A \"x\"\n", false);
        Assert.Equal(4, Graded(svg));
        Assert.All(svg.Descendants(Svg + "line").Where(static e => ((string?)e.Attribute("stroke"))!.StartsWith("url(#", StringComparison.Ordinal)),
            static e => Assert.NotEqual((string?)e.Attribute("y1"), (string?)e.Attribute("y2")));
        Assert.Contains(svg.Descendants(Svg + "rect"), static e => (string?)e.Attribute("stroke") == "#e4db95");
    }
}
