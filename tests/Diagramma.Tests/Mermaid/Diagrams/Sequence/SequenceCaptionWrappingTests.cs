using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequenceCaptionWrappingTests {
    private const string Prose = "Review the original request and preserve its source location before choosing the correct recovery action for this operation";
    private static string Source(string keyword, string divider, string label) => "sequenceDiagram\nparticipant A\nparticipant B\n" + keyword + " Ready\nA->>B: Read\n" + divider + " " + label + "\nB-->>A: Result\nend";

    [Theory]
    [InlineData("alt", "else", false)]
    [InlineData("alt", "else", true)]
    [InlineData("par", "and", false)]
    [InlineData("par", "and", true)]
    [InlineData("critical", "option", false)]
    [InlineData("critical", "option", true)]
    public void ModernBranchCaptions_WrapWithinMeasuredWidthAndClearFollowingMessages(string keyword, string divider, bool dark) {
        string source = Source(keyword, divider, Prose);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = dark ? DiagramTheme.Dark : DiagramTheme.Default, Width = 300 });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size, out SequencePixelLayout? chart));
        Assert.Empty(document.Diagnostics.ToArray());
        SequencePixelLayout.Item branch = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Branch);
        Assert.NotNull(branch.Text);
        // Mermaid 13 wraps it, brackets and all, to the fragment reach: the 220 px message less labelBoxWidth, wrapPadding
        // clear of each side (diagram-sequence layout/geometry.ts, layout/rows.ts titleOf).
        Assert.InRange(branch.Text.Size.X, 1, 150);
        Assert.True(branch.Text.Lines.Count > 1);
        Assert.Equal(Prose, string.Join(' ', branch.Text.Lines.ToArray().Select(line => line.Text)));
        SequencePixelLayout.Item reply = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Message && item.Text?.Whole == "Result");
        Assert.True(reply.Min.Y >= branch.Y + branch.Text.Size.Y);
        Assert.True(300 * 14 / size.X >= 8);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.SourceSpan is { } span && source.AsSpan(span.Start, span.Length).StartsWith(keyword));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Height > 0);
    }

    /// <summary>Sizes measured in Mermaid 13.0.0.</summary>
    [Theory]
    // Mermaid 13 wraps a caption with its brackets, one on the first line and one on the last.
    [InlineData("participant D\npar Search index\nend", 250, 273)]
    [InlineData("critical Averyveryverylongwordwithoutanyplacetobreakitanywhere\nC->>C: Audit\nend", 270, 433)]
    // The title stands in a 40 px band in the diagram's own font size, and one taller than that reaches out of it.
    [InlineData("title: two\nA->>B: x", 450, 298)]
    [InlineData("title: two<br>lines<br>and<br>more\nA->>B: x", 450, 314)]
    // A figure on the message is as wide as its symbol.
    [InlineData("rect lightblue\ncreate actor N\nB->>N: Web\nend", 450, 334)]
    // A bar too short to see hangs 12 px below its end, and the frame holds it.
    [InlineData("par Users\nactivate D\nD-->>C:\ndeactivate D\nend", 450, 293)]
    // A loop that starts at a circle starts 4 px further.
    [InlineData("C()->>C: Report", 255, 288)]
    public void Mermaid13_Sizes(string statements, float width, float height) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\n" + statements);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out Vector2 size, out _));
        Assert.Equal(width, size.X, 1.5f);
        Assert.Equal(height, size.Y, 1.5f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void UnbreakableCaptions_SplitOnlyAtGraphemeBoundariesAndKeepLogicalText(int appearance) {
        string word = string.Concat(Enumerable.Repeat("Å👩‍💻Cafe\u0301", 24));
        string source = "sequenceDiagram\nparticipant A\nparticipant B\nloop " + word + "\nalt Ready\nA->>B: Read\nelse " + word + "\nB-->>A: Result\nend\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = appearance switch { 0 => DiagramTheme.Classic, 1 => DiagramTheme.Default, _ => DiagramTheme.Dark }, Width = 300 });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size, out SequencePixelLayout? chart));
        SequencePixelLayout.Frame loop = Assert.Single(chart.Frames, frame => frame.Kind == SequenceBlockKind.Loop);
        SequencePixelLayout.Item branch = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Branch);
        int[] boundaries = StringInfo.ParseCombiningCharacters(word);
        foreach (PixelText? caption in new[] { loop.Label, branch.Text }) {
            Assert.NotNull(caption);
            Assert.InRange(caption.Size.X, 1, 150);
            Assert.True(caption.Lines.Count > 1);
            Assert.Equal(word, string.Concat(caption.Lines.ToArray().Select(line => line.Text)));
            int offset = 0;
            foreach ((string Text, float Width) line in caption.Lines) {
                Assert.Contains(offset, boundaries);
                offset += line.Text.Length;
            }
            Assert.Equal(word.Length, offset);
        }
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text.StartsWith("loop ", StringComparison.Ordinal));
        Assert.Equal("loop " + word, part.Text);
        Assert.True(document.Text(part.SourceSpan!.Value).StartsWith("loop "));
        Assert.True(300 * (appearance == 0 ? 16 : 14) / size.X >= 8);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    // Mermaid 13 wraps captions to their reach whatever wrap says (diagram-sequence layout/rows.ts titleOf).
    public void ExplicitNoWrap_StillWrapsCaptionsToTheirReach(bool classic, bool noWrap) {
        string source = Source("alt", "else", Prose);
        if (noWrap)
            source = "%%{init: {\"sequence\":{\"wrap\":false}}}%%\n" + source;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default, Width = noWrap ? 300 : null });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout? chart));
        SequencePixelLayout.Item branch = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Branch);
        Assert.NotNull(branch.Text);
        Assert.True(branch.Text.Lines.Count > 1);
        Assert.InRange(branch.Text.Size.X, 1, 150);
    }

    [Theory]
    [InlineData("alt", "else", 120)]
    [InlineData("alt", "else", 300)]
    [InlineData("par", "and", 300)]
    [InlineData("critical", "option", 300)]
    // Mermaid 13 wraps a fragment's titles in every theme (diagram-sequence layout/rows.ts); the classic themes take its width.
    public void ClassicThemes_WrapBranchCaptionsAtMermaidWidthWithoutChangingLogicalEndpoints(string keyword, string divider, int width) {
        string source = Source(keyword, divider, Prose);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic, Width = width });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size, out SequencePixelLayout? chart));
        Assert.Empty(document.Diagnostics.ToArray());
        SequencePixelLayout.Item branch = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Branch);
        Assert.NotNull(branch.Text);
        Assert.True(branch.Text.Lines.Count > 1);
        Assert.InRange(branch.Text.Size.X, 1, width == 120 ? 120 : 150);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal(("A", "B"), (scene.Parts[edges[0].From].Id, scene.Parts[edges[0].To].Id));
        Assert.Equal(("B", "A"), (scene.Parts[edges[1].From].Id, scene.Parts[edges[1].To].Id));
    }

    [Fact]
    public void HostWrappingAndAuthoredFontMetrics_RemainAuthoritative() {
        string source = "%%{init: {\"sequence\":{\"messageFontSize\":24}}}%%\n" + Source("alt", "else", Prose);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 72 });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout? chart));
        SequencePixelLayout.Item branch = Assert.Single(chart.Items, item => item.Kind == SequencePixelLayout.ItemKind.Branch);
        Assert.NotNull(branch.Text);
        Assert.Equal(24, branch.Text.Font.Size);
        Assert.InRange(branch.Text.Size.X, 1, 72);
    }

    [Fact]
    public void ExplicitCaptionBreaks_RemainInLogicalMetadataAndOriginalSourceSpans() {
        const string source = "sequenceDiagram\nloop first<br/><br/>last\nA->>B: Read\nend";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal("loop first\n\nlast", part.Text);
        Assert.Contains("first<br/><br/>last", source.AsSpan(part.SourceSpan!.Value.Start, part.SourceSpan.Value.Length).ToString(), StringComparison.Ordinal);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceCaptionWrappingAllocationTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutomaticCaptionWrapping_DoesNotExceedAuthoredLineAllocation(bool modern) {
        const string prefix = "sequenceDiagram\nparticipant A\nparticipant B\nalt Ready\nA->>B: Read\nelse ";
        const string suffix = "\nB-->>A: Result\nend";
        using var autoContext = new MermaidParserContext();
        using var authoredContext = new MermaidParserContext();
        MermaidDocument automatic = autoContext.ParseReused(prefix + "read write read write read write" + suffix);
        MermaidDocument authored = authoredContext.ParseReused(prefix + "read write<br/>read write<br/>read write" + suffix);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300, WrapWidth = 80 };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(automatic, options));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(authored, options));
        Assert.Equal(SvgEncoder.EncodeToString(second, new RasterOptions()), SvgEncoder.EncodeToString(first, new RasterOptions()));
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(authored, options), warmup: 256);
        long actual = Allocations.Measure(() => last = OrNull.Arrange(automatic, options), warmup: 256);
        Assert.True(actual <= baseline, $"Automatic wrapping allocated {actual} bytes against {baseline} for equivalent authored lines.");
        GC.KeepAlive(last);
    }
}
