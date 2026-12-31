
namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialAllocations.Name)]
public sealed class FlowchartIconAllocationTests {
    [Theory]
    [InlineData("flowchart", false)]
    [InlineData("flowchart", true)]
    [InlineData("swimlane", false)]
    [InlineData("swimlane", true)]
    [InlineData("agentflow", false)]
    [InlineData("agentflow", true)]
    public void NoIconMetadata_DoesNotResolveOrAddHostRegistryAllocation(string family, bool modern) {
        using var context = new MermaidParserContext();
        string source = FlowchartMetadataIconTests.Source(family, "label: \"Alpha\"");
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver(source);
        var normal = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelLayoutOptions hosted = normal with { IconResolver = resolver };
        long baseline = long.MaxValue, withResolver = long.MaxValue;
        // Discard transient tiering/pool work while still detecting a persistent
        // allocation added to every hosted arrangement.
        for (int batch = 0; batch < 3; batch++) {
            baseline = Math.Min(baseline, Allocations.Measure(() => OrNull.Arrange(document, normal), warmup: 256));
            withResolver = Math.Min(withResolver, Allocations.Measure(() => OrNull.Arrange(document, hosted), warmup: 256));
        }
        Assert.True(withResolver <= baseline, $"Resolver allocated {withResolver} bytes; baseline allocated {baseline} bytes.");
        Assert.Equal(0, resolver.Calls);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("flowchart")]
    [InlineData("swimlane")]
    [InlineData("agentflow")]
    public void IconMetadata_ReusesSourceReferenceAndHostGlyphMemory(string family) {
        using var context = new MermaidParserContext();
        string source = FlowchartMetadataIconTests.Source(family, "icon: \"test:service\", label: \"Alpha\"");
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver(source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { IconResolver = resolver }, null, out PixelSceneBuilder? builder, out _));
        Assert.Equal(1, resolver.Calls);
        Assert.True(resolver.SourceBacked);
        Assert.Same(resolver.Glyph, Assert.Single(builder.Labels, label => label.Value == "+").Value);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private sealed class Resolver(string source) : IDiagramIconResolver {
        internal readonly string Glyph = new('+', 1);
        internal int Calls;
        internal bool SourceBacked;
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Calls++;
            SourceBacked = source.AsSpan(span.Start, span.Length).Overlaps(reference, out int offset) && offset == 0 && reference.Length == span.Length;
            icon = new() { Glyph = Glyph };
            return true;
        }
    }
}
