using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A Cynefin diagram: one block for each domain, whenever its items come.</summary>
public sealed class CynefinBuilderTests {
    [Fact]
    public void ADomain_IsOneBlock() {
        (string Text, bool IsKnown)[] problems = [("Slow", false), ("Disk full", true)];
        var chart = MermaidDiagram.Cynefin()
            .Items(CynefinDomainKind.Complex, "New market")
            .Transition(CynefinDomainKind.Complex, CynefinDomainKind.Complicated, "learn \"it\"")
            .Items(problems, problem => problem.IsKnown ? CynefinDomainKind.Clear : CynefinDomainKind.Complex, problem => problem.Text)
            .Transition(CynefinDomainKind.Complicated, CynefinDomainKind.Clear);
        Assert.Equal("""
            cynefin
            complex
              "New market"
              "Slow"
            clear
              "Disk full"
            complex --> complicated : "learn #quot;it#quot;"
            complicated --> clear

            """.ReplaceLineEndings("\n"), chart.ToMermaid());
        Assert.Equal(3, GeneratedDiagram.All<CynefinItem>(chart).Count);
        chart.Clear();
        Assert.Equal("cynefin\nchaotic\n  \"a\"\n  \"b\"\n", chart.Items(CynefinDomainKind.Chaotic, "a", "b").ToMermaid());
        Assert.Throws<ArgumentException>(() => chart.Transition(CynefinDomainKind.Clear, CynefinDomainKind.Clear));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Items((CynefinDomainKind)9, "a"));
    }
}
