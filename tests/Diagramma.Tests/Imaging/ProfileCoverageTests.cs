using System.Reflection;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging;

/// <summary>One <see cref="SecurityProfile"/> for every drawing call: which ones apply it, that the stricter of two wins, and that nothing loosens it.</summary>
public sealed partial class ProfileCoverageTests {
    private const string Links = "flowchart LR\nA[\"a\"] --> B[\"b\"]\nclick B href \"https://example.com/b\"";

    private static string LimitsPage() {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "Diagramma.slnx")))
            folder = Path.GetDirectoryName(folder);
        return File.ReadAllText(Path.Combine(folder!, "docs", "internal", "limits.md"));
    }

    [GeneratedRegex(@"^\| ((?:`\w+\.\w+`(?:, )?)+) \| (\d+) \| ([^|]+) \| ([^|]+) \|\r?$", RegexOptions.Multiline)]
    private static partial Regex Row();

    /// <summary>Every public method that takes or gives a scene or a raster is in the table of docs/internal/limits.md, with its overloads.</summary>
    [Fact]
    public void LimitsPage_HasEveryDrawingCall() {
        Type[] drawings = [typeof(TextScene), typeof(PixelScene), typeof(Raster), typeof(RgbaRaster)];
        var api = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (Type type in typeof(TextScene).Assembly.GetExportedTypes())
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) {
                if (method.IsSpecialName || method.GetBaseDefinition().DeclaringType == typeof(object))
                    continue;
                bool draws = drawings.Contains(type) || drawings.Contains(method.ReturnType)
                    || method.GetParameters().Any(p => drawings.Contains(p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType))
                    || (type == typeof(MermaidBuilder) || type == typeof(MermaidDiagram)) && method.Name.StartsWith("To", StringComparison.Ordinal) && method.Name != nameof(MermaidBuilder.ToMermaid);
                if (draws)
                    api[$"{type.Name}.{method.Name}"] = api.GetValueOrDefault($"{type.Name}.{method.Name}") + 1;
            }
        var page = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (Match row in Row().Matches(LimitsPage()))
            foreach (string name in row.Groups[1].Value.Split(", "))
                page.Add(name.Trim('`'), int.Parse(row.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(api.Select(p => $"{p.Key} x{p.Value}"), page.Select(p => $"{p.Key} x{p.Value}"));
    }

    /// <summary>A source over the profile's length has one code and one message, whichever call refuses it, and is refused before it is read.</summary>
    [Fact]
    public void MaxSourceLength_IsOneRefusalForEveryCall() {
        const string source = "flowchart LR\nA --> B --> C";
        SecurityProfile profile = SecurityProfile.Standard with { MaxSourceLength = 20 };
        using var context = new MermaidParserContext();
        MermaidDocument arranged = context.Parse(source);
        Assert.Null(MermaidDiagram.Arrange(arranged, new PixelLayoutOptions { Security = profile }));
        Diagnostic error = Assert.Single(arranged.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.SourceOverSecurityLimit, error.Code);

        MermaidException thrown = Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Security = profile }));
        Assert.Equal(("LIMIT", error), (thrown.Code, Assert.Single(thrown.Diagnostics.ToArray())));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Security = profile }));
        MermaidDocument rendered = context.Parse(source);
        Assert.Null(MermaidDiagram.ArrangeText(rendered, new TextLayoutOptions { Security = profile }));
        Assert.Equal(error, Assert.Single(rendered.Diagnostics.ToArray()));
        Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { Security = profile }));
        FlowchartBuilder builder = MermaidDiagram.Flowchart().Nodes("alpha", "beta", "gamma");
        string message = Assert.Throws<MermaidException>(() => builder.ToText(layout: new TextLayoutOptions { Security = profile })).Message;
        Assert.Contains("A source has at most 20 characters (SecurityProfile.MaxSourceLength); this one has ", error.Message, StringComparison.Ordinal);
        Assert.Contains("A source has at most 20 characters (SecurityProfile.MaxSourceLength); this one has ", message, StringComparison.Ordinal);
        Assert.Equal(message, Assert.Throws<MermaidException>(() => builder.ToSvg(layout: new PixelLayoutOptions { Security = profile })).Message);

        // A source with errors in it is refused for its length alone: it was not read.
        Assert.Equal(DiagnosticCode.SourceOverSecurityLimit, Assert.Single(Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText("flowchart LR\nA --> [[[\n%%{init: {", new TextLayoutOptions { Security = profile })).Diagnostics.ToArray()).Code);
        Assert.Equal(MermaidDiagram.ArrangeText(source).ToText(), MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Security = SecurityProfile.Standard with { MaxSourceLength = source.Length } }).ToText());
    }

    [Fact]
    public void Text_AppliesTheOtherLimitsOfReading() {
        using var context = new MermaidParserContext();
        MermaidDocument late = context.Parse(Links);
        Assert.Null(MermaidDiagram.ArrangeText(late, new TextLayoutOptions { Security = SecurityProfile.Standard with { Deadline = TimeSpan.FromTicks(1) } }));
        Assert.Contains(late.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.DeadlineExceeded);
        Assert.False(MermaidDiagram.TryArrangeText(Links, out _, new TextLayoutOptions { Security = SecurityProfile.Standard with { Deadline = TimeSpan.FromTicks(1) } }));

        const string ascii = "---\nconfig:\n  ascii:\n    charset: ascii\n---\nflowchart LR\nA --> B";
        string plain = MermaidDiagram.ArrangeText("flowchart LR\nA --> B").ToText();
        Assert.NotEqual(plain, MermaidDiagram.ArrangeText(ascii).ToText());
        Assert.Equal(plain, MermaidDiagram.ArrangeText(ascii, new TextLayoutOptions { Security = SecurityProfile.Standard with { HonourDiagramConfig = false } }).ToText());
        // The profile is for one call: the next one reads the configuration again.
        Assert.NotEqual(plain, MermaidDiagram.ArrangeText(ascii).ToText());

        const string over = "flowchart LR\nA[\"x \u202Ey\"]";
        Assert.Contains("\u2068x \u202Ey\u2069", MermaidDiagram.ArrangeText(over, new TextLayoutOptions { Security = SecurityProfile.Strict }).ToText(), StringComparison.Ordinal);
        Assert.Contains("│ x y │", MermaidDiagram.ArrangeText(over, new TextLayoutOptions { Security = SecurityProfile.Stricter }).ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_UnderAnInvalidProfile_Throws() {
        var profile = new SecurityProfile { MaxSourceLength = -1 };
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.ArrangeText(Links, new TextLayoutOptions { Security = profile }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.TryArrangeText(Links, out _, new TextLayoutOptions { Security = profile }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Flowchart().Node("a").ToText(layout: new TextLayoutOptions { Security = profile }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(Links, new PixelLayoutOptions { Security = new SecurityProfile { MaxRasterPixels = 0 } }));
    }

    /// <summary>What a scene was laid out under holds when it is written, with or without a profile for writing, and the stricter wins.</summary>
    [Fact]
    public void SceneProfile_HoldsWhenItIsWritten() {
        var renderer = new ImageRenderer();
        var none = new ImageOptions();
        PixelScene Under(SecurityProfile profile, string source = Links) => MermaidDiagram.Arrange(source, new PixelLayoutOptions { Security = profile });

        PixelScene relative = Under(new SecurityProfile { Links = LinkPolicy.RelativeOnly });
        Assert.Contains("https://example.com/b", renderer.RenderSvg(Under(new SecurityProfile()), none), StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/b", renderer.RenderSvg(relative, none), StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/b", renderer.RenderSvg(relative, none with { Security = SecurityProfile.Standard }), StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/b", SvgEncoder.EncodeToString(relative, new RasterOptions()), StringComparison.Ordinal);

        PixelScene shortSvg = Under(new SecurityProfile { MaxOutputLength = 100 });
        Assert.False(renderer.TryRenderSvg(shortSvg, out _, none));
        Assert.False(renderer.TryRenderSvg(shortSvg, out _, none with { Security = new SecurityProfile { MaxOutputLength = 1_000_000 } }));
        Assert.False(renderer.TryRenderSvg(Under(new SecurityProfile { MaxOutputLength = 1_000_000 }), out _, none with { Security = new SecurityProfile { MaxOutputLength = 100 } }));

        PixelScene small = Under(new SecurityProfile { MaxRasterPixels = 100 });
        Assert.False(small.CanRasterize(out _, out _));
        Assert.False(renderer.TryRenderPng(small, out _, none));
        Assert.Throws<InvalidOperationException>(() => renderer.RenderPng(small, none with { Security = SecurityProfile.Standard }));
        Assert.Throws<InvalidOperationException>(() => new FrameRenderer().Render(small, 0, 0, new System.Buffers.ArrayBufferWriter<char>(), none));

        const string over = "flowchart LR\nA[\"x \u202Ey\"]";
        PixelScene isolated = Under(new SecurityProfile { Bidi = BidiPolicy.Isolate }, over);
        Assert.Contains("\u2068x \u202Ey\u2069", renderer.RenderSvg(isolated, none), StringComparison.Ordinal);
        Assert.DoesNotContain('\u202E', renderer.RenderSvg(isolated, none with { Security = new SecurityProfile { Bidi = BidiPolicy.Strip } }));
        Assert.Contains("\u2068x \u202Ey\u2069", renderer.RenderSvg(isolated, none with { Security = new SecurityProfile { Bidi = BidiPolicy.Keep } }), StringComparison.Ordinal);
    }

    /// <summary>Taking the stricter of two profiles makes no third one.</summary>
    [Fact]
    public void StricterOfTwo_AllocatesNothing() {
        SecurityProfile scene = SecurityProfile.Strict, output = SecurityProfile.Stricter;
        long before = 0;
        bool any = false;
        // The first round is the one that compiles.
        for (int round = 0; round < 2; round++) {
            before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1_000; i++) {
                any |= SecurityProfile.RasterCap(scene, output) == 0 | i > SecurityProfile.OutputCap(scene, output) | i > SecurityProfile.OutputCap(scene, null);
                any |= output.Apply(scene.Apply(new SvgOptions())).DisableInteractions;
            }
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.False(any);
    }

    /// <summary>A lower cap holds on every public way from a scene or a builder to a raster, wherever the profile is set.</summary>
    [Fact]
    public void LowerRasterCap_HoldsOnEveryWayToARaster() {
        SecurityProfile low = new() { MaxRasterPixels = 100 };
        var renderer = new ImageRenderer();
        FlowchartBuilder builder = MermaidDiagram.Flowchart().Nodes("a", "b");
        PixelScene plain = MermaidDiagram.Arrange(Links);
        foreach (LayoutMode mode in Enum.GetValues<LayoutMode>()) {
            var layout = new PixelLayoutOptions { Mode = mode, Security = low };
            PixelScene scene = MermaidDiagram.Arrange(Links, layout);
            Refuses(() => scene.Rasterize(new RgbaRaster()));
            Refuses(() => renderer.RenderPng(scene));
            Assert.False(renderer.TryRenderPng(scene, out _));
            Refuses(() => builder.ToPng(layout: layout));
            foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2]) {
                Refuses(() => builder.ToTerminal(protocol: protocol, layout: layout));
                Refuses(() => renderer.RenderToString(scene, new ImageOptions { Protocol = protocol }));
                Refuses(() => renderer.RenderToString(plain, new ImageOptions { Protocol = protocol, Security = low }));
            }
        }
        Refuses(() => renderer.RenderPng(plain, new ImageOptions { Security = low }));
        Assert.False(renderer.TryRenderPng(plain, out _, new ImageOptions { Security = low }));
        TextScene cells = MermaidDiagram.ArrangeText(Links, new TextLayoutOptions { Security = low });
        Refuses(() => cells.Rasterize(8, 16));
        Refuses(() => cells.Rasterize(8, 16, new Raster()));
        Refuses(() => cells.Rasterize(new RgbaRaster()));
        Refuses(() => renderer.RenderPng(cells));

        static void Refuses(Action draw) => Assert.Throws<InvalidOperationException>(draw);
    }

    /// <summary>Without a profile, and under one that asks for more, a raster has at most 16 megapixels: the largest scale within it is drawn, the next refused.</summary>
    [Fact]
    public void NoProfile_KeepsSixteenMegapixels() {
        string source = "flowchart LR\n" + string.Concat(Enumerable.Range(0, 200).Select(static i => $"N{i} --> N{i + 20}\n"));
        PixelScene scene = MermaidDiagram.Arrange(source), more = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Security = new() { MaxRasterPixels = long.MaxValue } });
        Assert.Equal(16_777_216, PixelScene.MaxRasterPixels);
        int low = 1;
        while (Pixels(low + 1) <= PixelScene.MaxRasterPixels)
            low++;
        // Both scales are ones a raster can have.
        Assert.InRange(low + 1, 2, 4);
        long Pixels(int scale) => (long)scene.GetSize(new RasterOptions { Scale = scale }).Width * scene.GetSize(new RasterOptions { Scale = scale }).Height;
        foreach (PixelScene of in (PixelScene[])[scene, more]) {
            var target = new RgbaRaster();
            of.Rasterize(target, new RasterOptions { Scale = low });
            (int width, int height) = of.GetSize(new RasterOptions { Scale = low });
            Assert.Equal((width, height), (target.Width, target.Height));
            Assert.Throws<InvalidOperationException>(() => of.Rasterize(new RgbaRaster(), new RasterOptions { Scale = low + 1 }));
        }
    }

    /// <summary>A cell scene carries its profile as a pixel scene does, also in another charset.</summary>
    [Fact]
    public void CellScene_HoldsItsProfileWhenItIsWritten() {
        var renderer = new ImageRenderer();
        var small = new SecurityProfile { MaxRasterPixels = 100, MaxOutputLength = 100 };
        foreach (TextScene scene in (TextScene[])[MermaidDiagram.ArrangeText(Links, new TextLayoutOptions { Security = small }), MermaidDiagram.ArrangeText("---\nconfig:\n  ascii:\n    charset: ascii\n---\n" + Links, new TextLayoutOptions { Security = small })]) {
            Assert.Throws<InvalidOperationException>(() => scene.Rasterize(8, 16));
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToString(scene, new ImageOptions { Protocol = ImageProtocol.Sixel }));
            Assert.Throws<InvalidOperationException>(() => renderer.RenderToString(scene, new ImageOptions { Protocol = ImageProtocol.Kitty }));
            Assert.Throws<InvalidOperationException>(() => renderer.RenderPng(scene, new ImageOptions { Security = SecurityProfile.Standard }));
            Assert.Throws<InvalidOperationException>(() => renderer.RenderSvg(scene));
        }
        PixelScene arranged = MermaidDiagram.Arrange(Links, new PixelLayoutOptions { Mode = LayoutMode.Cells, Security = small });
        Assert.Throws<InvalidOperationException>(() => renderer.RenderToString(arranged, new ImageOptions { Protocol = ImageProtocol.Sixel }));
        Assert.False(renderer.TryRenderSvg(arranged, out _));
    }

    /// <summary>Whatever a source says about security or size, the profile of the call decides.</summary>
    [Theory]
    [InlineData("---\nconfig:\n  securityLevel: loose\n  maxTextSize: 9000000\n  maxEdges: 9000000\n  secure: []\n---\n")]
    [InlineData("%%{init: {\"securityLevel\": \"loose\", \"maxTextSize\": 9000000, \"secure\": [], \"flowchart\": {\"htmlLabels\": true}}}%%\n")]
    public void Source_LoosensNothing(string head) {
        string source = head + Links + "\nclick A call cb(1)\nA --> C[\"x \u202Ey\"]\nclick C href \"javascript:alert(1)\"";
        Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Security = new SecurityProfile { MaxSourceLength = source.Length - 1 } }));
        Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { Security = new SecurityProfile { MaxSourceLength = source.Length - 1 } }));
        Assert.DoesNotContain('\u202E', MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Security = SecurityProfile.Stricter }).ToText());
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Security = SecurityProfile.Stricter });
        Assert.All(scene.Parts.ToArray(), static part => Assert.True(part.Link is null && part.Callbacks.Count == 0));
        string svg = new ImageRenderer().RenderSvg(scene);
        Assert.DoesNotContain("example.com", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript", svg, StringComparison.Ordinal);
        Assert.DoesNotContain('\u202E', svg);
    }
}
