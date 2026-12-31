using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Radar;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>A radar chart: the values of a curve stand in the order of the axes.</summary>
public sealed class RadarBuilderTests {
    [Fact]
    public void Curves_FollowTheOrderOfTheAxes() {
        var chart = MermaidDiagram.Radar()
            .Curve("First one", 8, 6.5, 9)
            .Axis("speed", "Speed").Axes("Memory", "axis", "Title 1")
            .Curve("Second", [1, 2, 3], value => value)
            .Range(1, 10).Graticule(RadarGraticule.Polygon, ticks: 3).HideLegend();
        Assert.Equal("""
            radar
            axis speed["Speed"]
            axis Memory
            axis axis_["axis"]
            axis n_Title_1["Title 1"]
            curve c1["First one"]{8, 6.5, 9}
            curve c2["Second"]{1, 2, 3}
            min 1
            max 10
            graticule polygon
            ticks 3
            showLegend false

            """.ReplaceLineEndings("\n"), chart.ToMermaid());
        Assert.Equal(4, GeneratedDiagram.All<RadarAxis>(chart).Count);
        chart.Clear();
        Assert.Equal("radar\naxis a\ncurve c1[\"x\"]{1}\n", chart.Axes(["a"], name => name).Curve("x", 1).ToMermaid());
    }

    [Fact]
    public void WhatMermaidCannotDraw_IsRefused() {
        var chart = MermaidDiagram.Radar().Axis("a");
        Assert.Throws<ArgumentException>(() => chart.Axis("a"));
        Assert.Throws<ArgumentException>(() => chart.Curve("c"));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Curve("c", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Curve("c", double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Range(5, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Range(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Graticule(ticks: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Graticule((RadarGraticule)9));
        Assert.Equal("radar\naxis a\n", chart.ToMermaid());
    }
}
