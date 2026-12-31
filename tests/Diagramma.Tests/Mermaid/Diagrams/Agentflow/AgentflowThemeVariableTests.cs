using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>
/// Agentflow's edge-label variables and its styled node text as Mermaid 13.0.0 draws them in Edge (diagram-agentflow
/// theme/table.ts, render/paint.ts and render.ts, core theme.ts <c>ink</c>), in the classic and the default theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class AgentflowThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#0a5c36";

    /// <summary>agentflowEdgeLabelBackground fills each edge label's tag and agentflowEdgeLabelColor inks its text.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EdgeLabelVariables_PaintTheTag(bool classic) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    agentflowEdgeLabelBackground: '#ffd0d0'\n    agentflowEdgeLabelColor: '" + Ink
            + "'\n---\nagentflow\n  a[Plan] -->|go on| b[Act]\n  b -- yes --> c[Check]\n", classic);
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ffd0d0"));
        foreach (string label in (string[])["go on", "yes"])
            Assert.Equal(Ink, Text(svg, label));
    }

    /// <summary>
    /// An authored tag alone re-inks its text: agentflowEdgeLabelColor is contrast(tag, textColor, contrast(tag, black, white)),
    /// so a dark tag is written in white and a light one keeps the theme's text colour. The shared edgeLabelBackground does the same.
    /// </summary>
    [Theory]
    [InlineData(true, "agentflowEdgeLabelBackground")]
    [InlineData(false, "agentflowEdgeLabelBackground")]
    [InlineData(true, "edgeLabelBackground")]
    [InlineData(false, "edgeLabelBackground")]
    public void AuthoredTagAlone_InksTheTextByContrast(bool classic, string variable) {
        const string body = "agentflow\n  a[Plan] -->|go on| b[Act]\n";
        string Of(string tag) {
            return Text(Draw("---\nconfig:\n  themeVariables:\n    " + variable + ": '" + tag + "'\n---\n" + body, classic), "go on")!;
        }

        Assert.Equal("#ffffff", Of("#202060"));
        Assert.Equal(Text(Draw(body, classic), "go on"), Of("#fff8e0"));
    }

    /// <summary>
    /// A node a class or style fills keeps the theme's node text where it meets AA on the fill (theme.ink), and turns black or
    /// white only where it does not.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StyledFill_KeepsTheNodeTextWhereItReads(bool classic) {
        XElement svg = Draw("agentflow\n  a[Plan] --> b[Act]\n  b --> c[Check]\n  classDef default fill:#ffe0a0,stroke:#aa5500\n"
            + "  style c fill:#202060\n", classic);
        string? plain = Text(Draw("agentflow\n  a[Plan] --> b[Act]\n", classic), "Plan");
        Assert.Equal(plain, Text(svg, "Plan"));
        Assert.Equal(plain, Text(svg, "Act"));
        Assert.Equal("#ffffff", Text(svg, "Check"));
    }

    private static string? Text(XElement svg, string label) => (string?)svg.Descendants(Svg + "text").First(text => text.Value == label).Attribute("fill");

    private static XElement Draw(string source, bool classic) => XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
