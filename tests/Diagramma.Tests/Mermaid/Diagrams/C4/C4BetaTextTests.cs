using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>c4-beta text output says what Mermaid 13's does (diagram-c4's ascii.ts over beta/cells.ts).</summary>
public sealed class C4BetaTextTests {
    [Fact]
    public void ElementsBoundariesAndRelations_AreDrawn() {
        const string source = """
            c4-beta dynamic
            title Sign in
            direction LR
            style store shape:cylinder
            person user "User" :::external
            softwareSystem shop "Shop" "Sells things." {
              container api "API" "Serves orders." "Kotlin"
              container db "Store" :::store
            }
            deploymentNode dc "Data centre" "" "Linux" instances "2..4" {
              infrastructureNode lb "Load balancer"
            }
            1: user --> api : "Signs in" "HTTPS"
            api <--> db
            api --- db : "Shares"
            """;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        string text = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })!.ToText(CellCharset.Unicode);
        foreach (string said in new[] { "Sign in", "User", "[Person]", "Shop", "Sells things.", "API", "[Container: Kotlin]", "Serves orders.", "Store", "[Container]",
            "Data centre", "[Linux] x2..4", "Load balancer", "[Infrastructure Node]", "1. Signs in [HTTPS]", "Shares" })
            Assert.Contains(said, text, StringComparison.Ordinal);
        Assert.Contains('╒', text); // the cylinder's cap
        // Mermaid 13 says the legend is dropped, as its swatches key colours.
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.AsciiDropped && diagnostic.Message.Contains("legend", StringComparison.Ordinal));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void LegendOff_IsNotReported() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("c4-beta\nlegend off\nperson a \"A\"");
        Assert.NotNull(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 }));
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
