using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Quadrant;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A quadrant chart: x stands before y, and a point has only the looks that Mermaid gives one.</summary>
public sealed class QuadrantBuilderTests {
    [Fact]
    public void Points_StandAtXThenY() {
        var chart = MermaidDiagram.Quadrant()
            .XAxis("Little effort", "Much effort").YAxis("Little value")
            .Quadrants("Plan", bottomLeft: "Later")
            .Point("Search", 0.25, 0.8)
            .Point("App", 1, 0, radius: 12, new() { Fill = 0xff0000, Stroke = 0x00ff00, StrokeWidth = 5 })
            .Point("Logo", -0.0, 0.5, style: new() { Fill = 0x0000ff });
        Assert.Equal("""
            quadrantChart
            x-axis "Little effort" --> "Much effort"
            y-axis "Little value"
            quadrant-1 "Plan"
            quadrant-3 "Later"
            "Search": [0.25, 0.8]
            "App": [1, 0] radius: 12, color: #ff0000, stroke-color: #00ff00, stroke-width: 5px
            "Logo": [0, 0.5] color: #0000ff

            """.ReplaceLineEndings("\n"), chart.ToMermaid());
        Assert.Equal(3, GeneratedDiagram.All<QuadrantPoint>(chart).Count);
        Assert.Contains("#00ff00", chart.ToSvg(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Points_TakeAList() {
        (string Name, decimal Effort, decimal Value)[] ideas = [("a", 0.1m, 0.9m), ("b", 0.5m, 0.5m)];
        var chart = MermaidDiagram.Quadrant().Points(ideas, idea => idea.Name, idea => idea.Effort, idea => idea.Value, idea => idea.Name == "a" ? 9 : null, _ => new() { StrokeWidth = 2 });
        Assert.Equal("quadrantChart\n\"a\": [0.1, 0.9] radius: 9, stroke-width: 2px\n\"b\": [0.5, 0.5] stroke-width: 2px\n", chart.ToMermaid());
    }

    [Fact]
    public void WhatMermaidCannotDraw_IsRefused() {
        var chart = MermaidDiagram.Quadrant();
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => chart.Point("a", 0.5, 1.1)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Point("a", double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Point("a", 0, 0, -1));
        Assert.Throws<ArgumentException>(() => chart.Point("a", 0, 0, style: new() { Text = 1 }));
        Assert.Throws<ArgumentException>(() => chart.Point("a", 0, 0, style: new() { Bold = true }));
        Assert.Equal("quadrantChart\n", chart.ToMermaid());
    }
}
