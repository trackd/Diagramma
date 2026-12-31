using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid;

public sealed class EdgeTests {
    [Theory]
    [InlineData("-- yes -->", "-->|yes|")]
    [InlineData("-. retry .->", "-.->|retry|")]
    [InlineData("== done ==>", "==>|done|")]
    [InlineData("-- \"literal --> marker\" -->", "-->|\"literal --> marker\"|")]
    [InlineData("-- \"a &amp; b\" -->", "-->|\"a &amp; b\"|")]
    public void InlineLabels_MatchPipeLabelSceneAndRaster(string inline, string pipe) {
        TextScene actual = MermaidDiagram.ArrangeText("flowchart TD\nA " + inline + " B")!;
        TextScene expected = MermaidDiagram.ArrangeText("flowchart TD\nA " + pipe + " B")!;
        Assert.NotNull(actual);
        Assert.NotNull(expected);
        Assert.Equal(expected.ToText(), actual.ToText());
        Assert.Equal(expected.Links.ToArray(), actual.Links.ToArray());
        Assert.Equal(expected.Labels.ToArray(), actual.Labels.ToArray());
        Assert.Equal(expected.Rasterize(4, 8).Pixels.ToArray(), actual.Rasterize(4, 8).Pixels.ToArray());
    }

    [Theory]
    [InlineData("A -- --> B")]
    [InlineData("A -- missing B")]
    [InlineData("A -. retry --> B")]
    [InlineData("A == done --> B")]
    [InlineData("A -- yes -->|again| B")]
    public void MalformedInlineLabels_RetainCodeFallback(string statement) => Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + statement, out _));

    [Fact]
    public void InlineLabels_KeepChainedEdgesAndQuotedSeparators() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA -- \"yes; %% proceed\" --> B -. retry .-> C")!;
        Assert.NotNull(scene);
        Assert.Equal(2, scene.Links.Length);
        Assert.Contains(scene.Labels.ToArray(), label => label.Text == "yes; %% proceed");
        Assert.Contains(scene.Labels.ToArray(), label => label.Text == "retry");
    }
}
