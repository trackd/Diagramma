using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// The ways to call <see cref="MermaidDiagram"/>'s <c>Arrange</c>: each form a C# caller may write has to go on compiling, which this
/// file does, and to draw the same. (PowerShell passes the options with <c>[ref]</c>: it does not choose an overload without <c>in</c>.)
/// </summary>
public sealed class CallFormTests {
    private const string Source = "flowchart LR\nA --> B";

    private static string Svg(PixelScene? scene) => new ImageRenderer().RenderSvg(scene!);

    [Fact]
    public void EveryFormOfArrange_DrawsTheSame() {
        var options = new PixelLayoutOptions { NodeSpacing = 80 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);

        string wanted = Svg(MermaidDiagram.Arrange(Source, options));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { NodeSpacing = 80 })));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, new() { NodeSpacing = 80 })));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, layout: options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(source: Source, options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(document, options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(document, options)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(document, new() { NodeSpacing = 80 })));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(document, options)));

        string plain = Svg(MermaidDiagram.Arrange(Source));
        Assert.Equal(plain, Svg(MermaidDiagram.Arrange(Source)));
        Assert.Equal(plain, Svg(MermaidDiagram.Arrange(source: Source)));
        Assert.Equal(plain, Svg(MermaidDiagram.Arrange(document)));
        Assert.Equal(plain, Svg(MermaidDiagram.Arrange(document)));
    }

    /// <summary>An unset theme is Mermaid 13's, whatever else is set; a null one is the host's colours, with no background.</summary>
    [Fact]
    public void ThemeLeftOut_IsMermaid13s_AndNullIsTheHosts() {
        string wanted = Svg(MermaidDiagram.Arrange(Source, new() { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source)));
        Assert.Equal(wanted, Svg(MermaidDiagram.Arrange(Source, new() { })));
        Assert.Equal(DiagramTheme.Default, MermaidDiagram.Arrange(Source).Theme);

        PixelScene bare = MermaidDiagram.Arrange(Source, new() { DefaultTheme = DiagramTheme.Terminal });
        Assert.Null(bare.Theme);
        Assert.NotEqual(wanted, Svg(bare));
        // The builders follow the same rule.
        var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight).Node("A").Node("B").Edge("A", "B");
        Assert.Equal(DiagramTheme.Default, flow.Arrange().Theme);
        Assert.Null(flow.Arrange(layout: new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme);
        Assert.Equal(DiagramTheme.Forest, flow.Arrange(DiagramTheme.Forest, layout: new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme);
    }

    [Fact]
    public void RendererWithoutOptions_UsesTheDefaults() {
        PixelScene scene = MermaidDiagram.Arrange(Source, new() { DefaultTheme = DiagramTheme.Default });
        var renderer = new ImageRenderer();
        var options = new ImageOptions();
        Assert.Equal(renderer.RenderSvg(scene, options), renderer.RenderSvg(scene));
        Assert.Equal(renderer.RenderPng(scene), renderer.RenderPng(scene));
    }

    /// <summary>The span costs nothing to read; the array is made only when it is asked for.</summary>
    [Fact]
    public void Diagnostics_AreASpanOrAnArray() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA[Start --> B");
        Assert.True(document.HasErrors);
        int read = document.Diagnostics.Length;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
            read += document.Diagnostics.Length;
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(101, read);

        Diagnostic[] list = document.GetDiagnostics();
        Assert.Equal(document.Diagnostics.ToArray(), list);
        Assert.NotSame(list, document.GetDiagnostics());
    }
}
