namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The colours that the builders take: numbers, and numbers with an opacity.</summary>
public sealed class ColorTests {
    private static readonly MermaidStyle s_half = new() { Fill = new(0x3366cc, 128), Stroke = new(0x102030, 64), Text = 0xff0000 };

    [Fact]
    public void ANumber_IsAnOpaqueColor() {
        RgbaColor color = 0xE8F5E9;
        Assert.Equal(new RgbaColor(0xE8F5E9, 255), color);
        MermaidStyle style = new() { Fill = 0xE8F5E9 };
        Assert.Equal(color, style.Fill);
        Assert.Null(style.Stroke);
        Assert.Null((style with { Fill = null }).Fill);
        Assert.Equal(default, style with { Fill = null });
        Assert.Equal("sequenceDiagram\nbox rgb(232,245,233) Shop\n  participant a\nend\n",
            MermaidDiagram.Sequence().Box("Shop", static box => box.Participant("a"), 0xE8F5E9).ToMermaid());
    }

    [Fact]
    public void EveryOpacity_IsKept() {
        for (int alpha = 0; alpha < 256; alpha++) {
            foreach (int rgb in (ReadOnlySpan<int>)[0, 0x010203, 0xffffff])
                Assert.Equal(new RgbaColor(rgb, (byte)alpha), new MermaidStyle { Stroke = new(rgb, (byte)alpha) }.Stroke);
        }
        Assert.NotEqual(default, new MermaidStyle { Fill = RgbaColor.Transparent });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0x1000000)]
    public void ANumberThatIsNoColor_IsRefused(int number) {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MermaidStyle { Fill = number });
        Assert.Throws<ArgumentOutOfRangeException>(() => new MermaidStyle { Stroke = new(number, 3) });
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Venn().InSet("A").Text("t", number));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Sequence().InBox("A", number));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.ZenUml().InGroup("A", number));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.ZenUml().Participant("A", fill: number));
    }

    /// <summary>Written with eight digits, and drawn with its opacity.</summary>
    [Fact]
    public void AHalfTransparentColor_IsDrawnSo() {
        (string Name, MermaidBuilder Diagram)[] diagrams = [
            ("flowchart", MermaidDiagram.Flowchart().Nodes("a", "b").Style(s_half, "a")),
            ("class", MermaidDiagram.ClassDiagram().Class("a").Style(s_half, "a")),
            ("state", MermaidDiagram.StateDiagram().States("a").Style(s_half, "a")),
            ("block", MermaidDiagram.Block().Blocks("a").Style(s_half, "a")),
            ("requirement", MermaidDiagram.Requirements().Elements("a").Style(s_half, "a")),
            ("usecase", MermaidDiagram.UseCase().UseCases("a").Style(s_half, "a")),
            ("agentflow", MermaidDiagram.Agentflow().Tasks("a").Style(s_half, "a")),
            ("c4", MermaidDiagram.C4().Systems("a").Style(s_half, "a")),
            ("venn", MermaidDiagram.Venn().Set("a", style: s_half)),
            ("zenuml", MermaidDiagram.ZenUml().Participant("a", fill: new(0x3366cc, 128)).Participant("b").Send("a", "b", "x")),
        ];
        foreach ((string name, MermaidBuilder diagram) in diagrams) {
            Assert.True(diagram.ToMermaid().Contains("#3366cc80", StringComparison.Ordinal), name);
            _ = GeneratedDiagram.Parse(diagram);
            string opaque = diagram.ToMermaid().Replace("#3366cc80", "#3366cc", StringComparison.Ordinal);
            var bare = new PixelLayoutOptions { IncludeSource = false };
            Assert.True(diagram.ToSvg(layout: bare) != MermaidDiagram.ToSvg(opaque, layout: bare), name);
        }
    }

    [Fact]
    public void APointOfAQuadrant_TakesOpaqueColorsOnly() {
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Quadrant().Point("a", 0.5, 0.5, style: new() { Fill = new(0x3366cc, 128) }));
        Assert.Contains("color: #3366cc", MermaidDiagram.Quadrant().Point("a", 0.5, 0.5, style: new() { Fill = 0x3366cc }).ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void ABackgroundOfAPicture_IsOpaqueOrNone() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\na", new PixelLayoutOptions { Theme = DiagramTheme.Terminal });
        var renderer = new Diagramma.Imaging.ImageRenderer();
        byte[] Png(RasterOptions raster) => renderer.RenderPng(scene, new Diagramma.Imaging.ImageOptions { Raster = raster });
        Assert.Equal(Png(new()), Png(new() { Background = RgbaColor.Transparent }));
        Assert.NotEqual(Png(new()), Png(new() { Background = 0xffffff }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Png(new() { Background = new(0xffffff, 128) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Png(new() { Matte = new(0xffffff, 128) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Png(new() { Foreground = new(0xffffff, 128) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Png(new() { Background = -1 }));
    }
}
