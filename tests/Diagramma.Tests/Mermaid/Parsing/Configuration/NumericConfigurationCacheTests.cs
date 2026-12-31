
namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

public sealed class NumericConfigurationCacheTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarmedGeometryReads_DoNotAllocateTemporaryConfigurationObjects(bool readThemeFirst) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"class\":{\"padding\":27,\"diagramPadding\":14,\"hideEmptyMembersBox\":true}}}%%\nclassDiagram\nA --> B");
        if (readThemeFirst)
            ThemeReader.Apply(document, new PixelLayoutOptions());
        for (int i = 0; i < 100; i++)
            ThemeReader.GraphMetrics(document);
        float total = 0;
        long allocated = Allocations.Measure(() => {
            total = 0;
            for (int i = 0; i < 1000; i++)
                total += ThemeReader.GraphMetrics(document).Padding!.Value;
        });
        Assert.Equal(27000, total);
        Assert.Equal(0, allocated);
        Assert.Equal(14, ThemeReader.GraphMetrics(document).Margin);
        Assert.True(ThemeReader.GraphMetrics(document).HideEmpty);
    }

    [Fact]
    public void ReusingTheParserContext_DropsPreviousValuesIncludingAnEmptyConfiguration() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"architecture\":{\"padding\":40,\"iconSize\":64}}}%%\narchitecture-beta\nservice A(server)[Alpha]");
        Assert.Equal((40f, 64f), ArchitectureConfiguration.ArchitectureGeometry(document));
        document = context.ParseReused("%%{init:{\"theme\":\"dark\"}}%%\narchitecture-beta\nservice A(server)[Alpha]");
        Assert.Equal(default, ArchitectureConfiguration.ArchitectureGeometry(document));
        document = context.ParseReused("%%{init:{\"architecture\":{\"iconSize\":92}}}%%\narchitecture-beta\nservice A(server)[Alpha]");
        Assert.Equal(92, ArchitectureConfiguration.ArchitectureGeometry(document).IconSize);
        Assert.Null(ArchitectureConfiguration.ArchitectureGeometry(document).Padding);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MergedDirectivesAndWarnings_KeepTheWinningValueAndItsOriginalSpan() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  class:\n    padding: 18\n    diagramPadding: 9\n---\n%%{init:{\"class\":{\"padding\":25}}}%%\n%%{init:{\"class\":{\"diagramPadding\":-1}}}%%\nclassDiagram\nclass A");
        for (int retry = 0; retry < 2; retry++) {
            ThemeReader.GraphGeometry geometry = ThemeReader.GraphMetrics(document);
            Assert.Equal(25, geometry.Padding);
            Assert.Null(geometry.Margin);
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal("-1", document.Text(warning.Span).ToString());
        }
    }

    private sealed class ChangingResolver : IThemeValueResolver {
        internal string Color = "#123456";
        public bool TryResolve(string key, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = key == "primaryColor" ? Color : value;
            return key == "primaryColor";
        }
    }

    [Fact]
    public void HostThemeResolution_RemainsPerRenderWhileSourceMetricsStayCached() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"theme\":\"base\",\"class\":{\"padding\":27},\"themeVariables\":{\"primaryColor\":\"token\"}}}%%\nclassDiagram\nclass A");
        var resolver = new ChangingResolver();
        var options = new PixelLayoutOptions { ThemeValueResolver = resolver };
        LayoutSettings first = ThemeReader.Apply(document, options);
        Assert.Equal(27, ThemeReader.GraphMetrics(document).Padding);
        resolver.Color = "#abcdef";
        LayoutSettings second = ThemeReader.Apply(document, options);
        Assert.Equal(0x123456, first.Theme!.NodeFill);
        Assert.Equal(0xabcdef, second.Theme!.NodeFill);
        Assert.Equal(27, ThemeReader.GraphMetrics(document).Padding);
    }
}
