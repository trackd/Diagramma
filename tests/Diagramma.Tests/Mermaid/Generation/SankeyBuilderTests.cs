using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Sankey;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A Sankey diagram: a flow adds its nodes, names are quoted by its own rules, and a circle is refused.</summary>
public sealed class SankeyBuilderTests {
    [Fact]
    public void Flows_AddTheirNodes() {
        var flows = MermaidDiagram.Sankey().Flow("Solar", "House", 6).Flow("Solar", "A \"big\" battery, new", 4.5).Flows([("House", "Heat & light", 3m)], flow => flow.Item1, flow => flow.Item2, flow => flow.Item3);
        Assert.Equal("""
            sankey
            Solar,House,6
            Solar,"A &#34big&#34 battery, new",4.5
            House,"Heat &#38 light",3

            """.ReplaceLineEndings("\n"), flows.ToMermaid());
        Assert.Equal(4, GeneratedDiagram.All<SankeyNode>(flows).Count);
    }

    [Theory]
    [InlineData("sankey x", "\"sankey x\"")]
    [InlineData("é1", "\"&#233&#49\"")]
    [InlineData("a\r\nb", "\"a&#10b\"")]
    [InlineData(" a ", "\"&#32a&#32\"")]
    [InlineData("", "\"&#160\"")]
    [InlineData("C#; <b>", "\"C#&#59 &#60b>\"")]
    [InlineData("%%{init\\n 5%", "\"&#37&#37{init&#92n 5%\"")]
    [InlineData("50% - x", "\"50% - x\"")]
    public void Names_HoldAnyText(string name, string written) =>
        Assert.Equal($"sankey\n{written},x,1\n", MermaidDiagram.Sankey().Flow(name, "x", 1).ToMermaid());

    [Fact]
    public void HalfASurrogatePair_IsReplaced() =>
        Assert.Equal("sankey\n\"&#128512&#65533\",x,1\n", MermaidDiagram.Sankey().Flow("\ud83d\ude00\ud83d", "x", 1).ToMermaid());

    [Fact]
    public void ACircle_IsAnErrorOfTheCall() {
        var flows = MermaidDiagram.Sankey().Flow("a", "b", 1).Flow("b", "c", 1).Flow("a", "c", 1).Flow("c", "d", 1);
        Assert.Contains("'d' to 'a'", Assert.Throws<ArgumentException>(() => flows.Flow("d", "a", 1)).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => flows.Flow("a", "a", 1));
        Assert.Throws<ArgumentException>(() => flows.Flow("", " ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => flows.Flow("a", "e", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => flows.Flow("a", "e", double.NaN));
        Assert.Equal(4, GeneratedDiagram.All<SankeyLink>(flows).Count);
        flows.Clear();
        Assert.Throws<InvalidOperationException>(flows.ToMermaid);
        Assert.Equal("sankey\nd,a,0\n", flows.Flow("d", "a", 0).ToMermaid());
    }
}
