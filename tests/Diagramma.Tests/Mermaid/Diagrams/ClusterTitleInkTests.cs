using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>The color of the text on a fill the author gave a group or a node: Mermaid 13's <c>Theme.ink</c>.</summary>
public sealed class ClusterTitleInkTests {
    private static string? Ink(string source, DiagramTheme theme) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme }));
        return (string?)Assert.Single(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Descendants(),
            static element => element.Name.LocalName == "text" && element.Value == "Title").Attribute("fill");
    }

    private static string Hex(int rgb) => $"#{rgb:x6}";

    // What Mermaid 13.0.0 draws; null is the theme's own title color.
    [Theory]
    [InlineData("#222244", "#ffffff", null)]
    [InlineData("#8b0000", "#ffffff", null)]
    [InlineData("#ff0000", "#000000", "#000000")]
    [InlineData("#767676", "#000000", "#000000")]
    [InlineData("#1f7a1f", "#ffffff", null)]
    [InlineData("#ffd700", null, "#000000")]
    [InlineData("#ffffff", null, "#000000")]
    public void Fill_DecidesTheTitle(string fill, string? light, string? dark) {
        string source = $"flowchart TD\nsubgraph G [Title]\na\nend\nstyle G fill:{fill}";
        Assert.Equal(light ?? Hex(DiagramTheme.Mermaid13.Title), Ink(source, DiagramTheme.Mermaid13));
        Assert.Equal(dark ?? Hex(DiagramTheme.Mermaid13Dark.Title), Ink(source, DiagramTheme.Mermaid13Dark));
    }

    [Theory]
    [InlineData("flowchart TD\nclassDef d fill:#222244\nsubgraph G [Title]\na\nend\nclass G d", "#ffffff")]
    [InlineData("flowchart TD\nclassDef d fill:#222244\nsubgraph G [Title]\na\nend\nG:::d", "#ffffff")]
    [InlineData("flowchart TD\nsubgraph G [Title]\na\nend\nstyle G fill:#222244,color:#00ffcc", "#00ffcc")]
    [InlineData("flowchart TD\nsubgraph O [Outer]\nsubgraph G [Title]\na\nend\nend\nstyle O fill:#222244", "#1f2240")]
    [InlineData("flowchart TD\nsubgraph G [Title]\na\nend\nstyle G fill:none", "#1f2240")]
    [InlineData("flowchart TD\nsubgraph G [Title]\na\nend\nstyle G fill:transparent", "#1f2240")]
    [InlineData("%%{init:{'themeVariables':{'clusterBkg':'#222244'}}}%%\nflowchart TD\nsubgraph G [Title]\na\nend", "#ffffff")]
    [InlineData("%%{init:{'themeVariables':{'clusterBkg':'#222244','titleColor':'#ff77aa'}}}%%\nflowchart TD\nsubgraph G [Title]\na\nend", "#ff77aa")]
    [InlineData("%%{init:{'themeVariables':{'clusterBkg':'#ffffcc'}}}%%\nflowchart TD\nsubgraph G [Title]\na\nend", "#1f2240")]
    [InlineData("swimlane-beta TD\nsubgraph G [Title]\na\nend\nstyle G fill:#222244", "#ffffff")]
    [InlineData("swimlane-beta LR\nsubgraph G [Title]\na\nend\nstyle G fill:#222244", "#ffffff")]
    [InlineData("agentflow-beta\nflow G [Title]\na[x]\nend\nstyle G fill:#222244", "#ffffff")]
    [InlineData("stateDiagram-v2\nclassDef d fill:#222244\nstate Title {\na\n}\nclass Title d", "#ffffff")]
    [InlineData("stateDiagram-v2\nclassDef d fill:#ffffcc\nstate Title {\na\n}\nclass Title d", "#1f2240")]
    [InlineData("stateDiagram-v2\nclassDef d fill:#222244,color:#ff77aa\nstate Title {\na\n}\nclass Title d", "#ff77aa")]
    [InlineData("erDiagram\nsubgraph G [Title]\nA\nend\nstyle G fill:#222244", "#ffffff")]
    [InlineData("erDiagram\nsubgraph G [Title]\nA\nend\nstyle G fill:#ffffcc", "#1f2240")]
    [InlineData("block\nblock:G[\"Title\"]\na\nend\nstyle G fill:#222244", "#ffffff")]
    [InlineData("block\nblock:G[\"Title\"]\na\nend\nstyle G fill:#ffffcc", "#1f2240")]
    public void EveryTypeThatMermaidDoesItFor(string source, string ink) => Assert.Equal(ink, Ink(source, DiagramTheme.Mermaid13));

    // Every text of the node, as its rows stand on the same fill.
    [Theory]
    [InlineData("block\nA[\"Title\"]\nstyle A ")]
    [InlineData("block\nA((\"Title\"))\nstyle A ")]
    [InlineData("block\nA<[\"Title\"]>(right)\nstyle A ")]
    [InlineData("block\nA[\"Title\"]\nclass A d\nclassDef d ")]
    [InlineData("erDiagram\nTitle\nstyle Title ")]
    [InlineData("erDiagram\nTitle {\nstring name PK\nint id\n}\nstyle Title ")]
    [InlineData("erDiagram\nTitle:::d\nclassDef d ")]
    [InlineData("classDiagram\nclass Title~T~ {\n<<interface>>\n+int id\n+List~int~ all$\n+run(int a) bool*\n}\nstyle Title ")]
    [InlineData("classDiagram\nclass Title[\"fa:fa-car Label\"]\nstyle Title ")]
    [InlineData("classDiagram\nclass Title {\n+int id\n}\nclick Title href \"https://example.com\"\nstyle Title ")]
    [InlineData("classDiagram\nclass Title:::d\nclassDef d ")]
    [InlineData("classDiagram\nclass Title\ncssClass \"Title\" d\nclassDef d ")]
    [InlineData("classDiagram\nclass Title\nclassDef default ")]
    [InlineData("---\nconfig:\n  look: classic\n---\nclassDiagram\nclass Title {\n+run()\n}\nstyle Title ")]
    [InlineData("requirementDiagram\nrequirement Need {\nid: 1\ntext: words\n}\nstyle Need ")]
    [InlineData("requirementDiagram\nelement Need {\ntype: simulation\n}\nclass Need d\nclassDef d ")]
    public void Nodes_FollowTheSameRule(string source) {
        Assert.Equal(["#ffffff"], Inks(source + "fill:#222244", DiagramTheme.Mermaid13));
        Assert.Equal([Hex(DiagramTheme.Mermaid13.NodeText)], Inks(source + "fill:#ffffcc", DiagramTheme.Mermaid13));
        Assert.Equal([Hex(DiagramTheme.Mermaid13Dark.NodeText)], Inks(source + "fill:#222244", DiagramTheme.Mermaid13Dark));
        Assert.Equal(["#000000"], Inks(source + "fill:#ffffcc", DiagramTheme.Mermaid13Dark));
        Assert.Equal(["#ff77aa"], Inks(source + "fill:#222244,color:#ff77aa", DiagramTheme.Mermaid13));
        Assert.Equal([Hex(DiagramTheme.Mermaid13.NodeText)], Inks(source + "stroke:#222244", DiagramTheme.Mermaid13));
    }

    [Fact]
    public void OnlyTheClassBoxItselfTakesTheInkOfItsFill() {
        const string source = "classDiagram\nnamespace Space {\nclass Title\n}\nTitle --> Other : uses\nTitle ()-- Socket\nnote for Title \"A note\"\nstyle Title fill:#222244";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }));
        Assert.Equal(["Title"], XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Descendants()
            .Where(static element => element.Name.LocalName == "text" && (string?)element.Attribute("fill") == "#ffffff").Select(static element => element.Value));
    }

    // The theme's class text stays where the node text reads, as Mermaid only then sets a color of its own.
    [Theory]
    [InlineData("#ffffcc", "#0055aa")]
    [InlineData("#222244", "#ffffff")]
    public void ClassTextOfTheTheme_GivesWayOnlyToTheInk(string fill, string ink) =>
        Assert.Equal(ink, Ink("%%{init:{'themeVariables':{'classText':'#0055aa'}}}%%\nclassDiagram\nclass Title\nstyle Title fill:" + fill, DiagramTheme.Mermaid13));

    private static string[] Inks(string source, DiagramTheme theme) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme }));
        return [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Descendants()
            .Where(static element => element.Name.LocalName == "text").Select(static element => (string)element.Attribute("fill")!).Distinct()];
    }
}
