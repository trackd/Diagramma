using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Wardley;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A Wardley map: visibility stands before evolution, and a place always has a decimal point, as Mermaid wants.</summary>
public sealed class WardleyBuilderTests {
    [Fact]
    public void Places_AreVisibilityThenEvolution() {
        var map = MermaidDiagram.Wardley()
            .Size(800, 500)
            .Stages(["New", "Known", "Common"], [0.2, 0.5, 1])
            .Anchor("Guest", visibility: 1, evolution: 0.6)
            .Depends("Guest", "Tea; hot", "drinks; it's #1")
            .Component("Tea; hot", 0.8, 0.62, WardleyStrategy.Buy, inertia: true, labelOffset: (-10, 5))
            .Pipeline("Power", 0.15, 0.9, power => power.Component("Gas", 0.6).Component("Solar", 0, (3, 4)))
            .Depends("Tea; hot", "Power", dashed: true)
            .Flow("Tea; hot", "Solar", "heat").Flow("Guest", "Gas", flow: WardleyFlow.Both)
            .Evolve("Tea; hot", 0.9)
            .Note("Try it", 0.3, 0.4).Accelerator("Price", 0.2, 0.2).Deaccelerator("Law", 0.1, 0.1)
            .Annotation("First", 0.5, 0.5).Annotation("Tenth", 0.6, 0.6, number: 10).Annotation("Next", 0.7, 0.7).AnnotationList(0, 0);
        Assert.Equal("""
            wardley
            anchor "Guest" [1.0, 0.6]
            component "Tea; hot" [0.8, 0.62] label [-10, 5] (buy) (inertia)
            component "Power" [0.15, 0.9]
            pipeline "Power" {
              component "Gas" [0.6]
              component "Solar" [0.0] label [3, 4]
            }
            size [800, 500]
            evolution "New"@0.2 -> "Known"@0.5 -> "Common"@1.0
            "Guest" -> "Tea; hot"; drinks#59; it#39;s #35;1
            "Tea; hot" -.-> "Power"
            "Tea; hot" +'heat'> "Solar"
            "Guest" +<> "Gas"
            evolve "Tea; hot" 0.9
            note "Try it" [0.3, 0.4]
            accelerator "Price" [0.2, 0.2]
            deaccelerator "Law" [0.1, 0.1]
            annotation 1,[0.5, 0.5] "First"
            annotation 10,[0.6, 0.6] "Tenth"
            annotation 11,[0.7, 0.7] "Next"
            annotations [0.0, 0.0]

            """.ReplaceLineEndings("\n").Replace("Tea; hot", "Tea#59; hot", StringComparison.Ordinal), map.ToMermaid());
        Assert.Equal(5, GeneratedDiagram.All<WardleyComponent>(map).Count);
        Assert.Equal(4, GeneratedDiagram.All<WardleyLink>(map).Count);
    }

    [Fact]
    public void Lists_AddComponentsAndWhatTheyNeed() {
        (string Name, decimal Up, decimal Right, string[] Needs)[] parts = [("Shop", 0.8m, 0.5m, ["Stock"]), ("Stock", 0.4m, 0.7m, [])];
        var map = MermaidDiagram.Wardley().Components(parts, part => part.Name, part => part.Up, part => part.Right, _ => WardleyStrategy.Build).Dependencies(parts, part => part.Name, part => part.Needs);
        map.InPipeline("Stock").Components(parts, part => part.Name + " 1", part => part.Right);
        Assert.Equal("wardley\ncomponent \"Shop\" [0.8, 0.5] (build)\ncomponent \"Stock\" [0.4, 0.7] (build)\npipeline \"Stock\" {\n  component \"Shop 1\" [0.5]\n  component \"Stock 1\" [0.7]\n}\n\"Shop\" -> \"Stock\"\n", map.ToMermaid());
        GeneratedDiagram.Parse(map);
    }

    [Fact]
    public void WhatMermaidCannotDraw_IsRefused() {
        var map = MermaidDiagram.Wardley().Component("Kettle", 0.5, 0.5);
        Assert.Equal("visibility", Assert.Throws<ArgumentOutOfRangeException>(() => map.Component("a", 2, 0.5)).ParamName);
        Assert.Equal("evolution", Assert.Throws<ArgumentOutOfRangeException>(() => map.Evolve("Kettle", -0.1)).ParamName);
        Assert.Throws<ArgumentException>(() => map.Anchor("Kettle", 0.5, 0.5));
        Assert.Contains("did you mean 'Kettle'", Assert.Throws<ArgumentException>(() => map.InPipeline("Ketle")).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => map.Flow("Kettle", "Kettle", flow: WardleyFlow.None));
        Assert.Throws<ArgumentException>(() => map.Stages("one"));
        Assert.Throws<ArgumentException>(() => map.Stages(["a", "b"], [0.5]));
        Assert.Throws<ArgumentException>(() => map.Stages(["a", "b"], [0.5, 0.5]));
        WardleyPipelineBuilder pipeline = map.InPipeline("Kettle");
        Assert.Throws<ArgumentException>(() => pipeline.Component("Kettle", 0.5));
        Assert.Contains("empty", Assert.Throws<InvalidOperationException>(map.ToMermaid).Message, StringComparison.Ordinal);
        pipeline.Component("Copper", 0.2);
        map.Depends("Kettle", "Coper");
        Assert.Contains("'Coper' (did you mean 'Copper'?)", Assert.Throws<InvalidOperationException>(map.ToMermaid).Message, StringComparison.Ordinal);
        map.Clear();
        Assert.Throws<InvalidOperationException>(() => pipeline.Component("x", 0.5));
        Assert.Equal("wardley\nannotation 1,[0.5, 0.5] \"a\"\n", map.Annotation("a", 0.5, 0.5).ToMermaid());
    }
}
