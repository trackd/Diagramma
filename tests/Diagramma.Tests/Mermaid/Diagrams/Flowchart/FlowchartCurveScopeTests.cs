using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class FlowchartCurveScopeTests {
    private const string Body = "\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A\n";

    [Theory]
    [InlineData("flowchart TD", "{'curve':'linear'}", "linear")]
    [InlineData("flowchart TD", "{'flowchart':{'curve':'linear'},'curve':'basis'}", "linear")]
    [InlineData("flowchart TD", "{'curve':'linear','flowchart':{'curve':null}}", "linear")]
    [InlineData("swimlane-beta TD", "{'curve':'basis','flowchart':{'curve':'basis'},'swimlane':{'curve':'linear'}}", "linear")]
    [InlineData("swimlane-beta TD", "{'swimlane':{'curve':'linear'},'flowchart':{'curve':'basis'},'curve':'basis'}", "linear")]
    [InlineData("swimlane-beta TD", "{'curve':'basis','flowchart':{'curve':'linear'},'swimlane':{'curve':null}}", "linear")]
    [InlineData("flowchart TD", "{'layout':'swimlane','curve':'basis','flowchart':{'curve':'step'},'swimlane':{'curve':'linear'}}", "step")]
    public void CurveScopes_FollowFamilyPrecedenceAndPreserveExplicitLinkOverrides(string header, string config, string curve) {
        using var context = new MermaidParserContext();
        string body = header + Body + "linkStyle 0 interpolate basis\n";
        MermaidDocument document = context.ParseReused("%%{init: " + config + "}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        // `layout: swimlane` draws the lanes on both sides; only the curve is under test.
        string layout = config.Contains("'layout':'swimlane'", StringComparison.Ordinal) ? "%%{init: {'layout':'swimlane'}}%%\n" : "";
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(layout + body + "linkStyle default interpolate " + curve));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), svg);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Edge), edge => {
            Assert.InRange(edge.From, 0, scene.Parts.Count - 1);
            Assert.InRange(edge.To, 0, scene.Parts.Count - 1);
        });
    }
}
