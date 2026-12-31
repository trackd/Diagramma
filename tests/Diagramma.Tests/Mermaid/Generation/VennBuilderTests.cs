using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Venn;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A Venn diagram: sets by name, unions by their sets in any order, and texts in both.</summary>
public sealed class VennBuilderTests {
    [Fact]
    public void Texts_StandInTheirPart() {
        var venn = MermaidDiagram.Venn()
            .Set("Dev team", dev => dev.Text("Features").Text("Tests", 0xff0000))
            .Set("ops", "Operations", size: 12.5, style: new() { Fill = 0x112233, Text = 0xffffff, Stroke = 1, StrokeWidth = 2 })
            .Union(["ops", "Dev team"], "Both", both => both.Texts("Releases"), 3, new() { Fill = 0xffcc00 });
        venn.InSet("ops").Texts(["Servers"], server => server);
        venn.InUnion(["Dev team", "ops"]).Text("Costs");
        Assert.Equal("""
            venn
            set Dev_team["Dev team"]
              text t-1["Features"]
              text t-2["Tests"]
            set ops["Operations"]:12.5
              text t-4["Servers"]
            union ops,Dev_team["Both"]:3
              text t-3["Releases"]
              text t-5["Costs"]
            style t-2 color:#ff0000
            style ops fill:#112233,stroke:#000001,color:#ffffff,stroke-width:2px
            style ops,Dev_team fill:#ffcc00

            """.ReplaceLineEndings("\n"), venn.ToMermaid());
        Assert.Equal(3, GeneratedDiagram.All<VennArea>(venn).Count);
        Assert.Equal(5, GeneratedDiagram.All<VennText>(venn).Count);
    }

    [Fact]
    public void Sets_TakeAList() {
        (string Name, int Members)[] teams = [("a", 5), ("union", 7)];
        Assert.Equal("venn\nset a:5\nset union_[\"union\"]:7\n", MermaidDiagram.Venn().Sets(teams, team => team.Name, team => team.Members).ToMermaid());
    }

    [Fact]
    public void WhatMermaidCannotDraw_IsRefused() {
        var venn = MermaidDiagram.Venn().Sets("design", "code").Union(["design", "code"], "both");
        Assert.Contains("did you mean 'design'", Assert.Throws<ArgumentException>(() => venn.InUnion(["desing", "code"])).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => venn.InUnion(["code"]));
        Assert.Throws<ArgumentException>(() => venn.InUnion(["code", "code"]));
        Assert.Throws<ArgumentException>(() => venn.InUnion(["code", "design"], "other"));
        Assert.Throws<ArgumentException>(() => venn.Union(["code", "design"], style: new() { Stroke = 1 }));
        Assert.Throws<ArgumentException>(() => venn.InSet("code", "Other"));
        Assert.Throws<ArgumentException>(() => venn.InSet("code", size: 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => venn.InSet("x", size: 0));
        Assert.Throws<ArgumentException>(() => venn.InSet("x", style: new() { Bold = true }));
        for (int set = 2; set < 64; set++)
            venn.InSet($"s{set}");
        Assert.Throws<InvalidOperationException>(() => venn.InSet("one more"));
        venn.Clear();
        Assert.Equal("venn\nset code\nset b\nunion code,b\n", venn.Sets("code", "b").Union(["code", "b"], _ => { }).ToMermaid());
    }
}
