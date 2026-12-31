using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Security;

/// <summary>
/// <see cref="SecurityProfile"/>, knob by knob (security audit 2026-12-22, section 3): Standard draws what no profile draws, and
/// Strict and Stricter narrow what hostile text reaches.
/// </summary>
public sealed class SecurityProfileTests {
    private const string Links = "flowchart LR\nA[\"a\"] --> B[\"b\"]\nclick A href \"javascript:alert(1)\"\nclick B href \"https://example.com/b\"\nclick A call cb(1)";
    private const string Huge = "---\nconfig:\n  gantt:\n    barHeight: 1e7\n    leftPadding: 1e7\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d";

    private static (PixelScene? Scene, Diagnostic[] Diagnostics) Arrange(string source, PixelLayoutOptions options) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, options);
        return (scene, document.Diagnostics.ToArray());
    }

    private static string Svg(string source, SecurityProfile? input = null, SecurityProfile? output = null) =>
        new ImageRenderer().RenderSvg(Arrange(source, new PixelLayoutOptions { Security = input }).Scene!, new ImageOptions { Security = output });

    [Theory]
    [InlineData(Links)]
    [InlineData("---\nconfig:\n  theme: dark\n  flowchart:\n    nodeSpacing: 90\n---\nflowchart LR\nA[\"x \u202Ey\"] --> B")]
    [InlineData("sequenceDiagram\nA->>B: hi\nlink A: Doc @ https://example.com")]
    public void Standard_DrawsWhatNoProfileDraws(string source) => Assert.Equal(Svg(source), Svg(source, SecurityProfile.Standard, SecurityProfile.Standard));

    [Fact]
    public void MaxSourceLength_RefusesALongerSource() {
        SecurityProfile profile = SecurityProfile.Standard with { MaxSourceLength = 20 };
        (PixelScene? scene, Diagnostic[]? diagnostics) = Arrange("flowchart LR\nA --> B --> C", new PixelLayoutOptions { Security = profile });
        Assert.Null(scene);
        Diagnostic error = Assert.Single(diagnostics, static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.SourceOverSecurityLimit, error.Code);
        Assert.NotNull(Arrange("flowchart LR\nA", new PixelLayoutOptions { Security = profile }).Scene);
    }

    [Fact]
    public void Deadline_FailsAnArrangeThatRunsPastIt() {
        (PixelScene? scene, Diagnostic[]? diagnostics) = Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Deadline = TimeSpan.FromTicks(1) } });
        Assert.Null(scene);
        Assert.Contains(diagnostics, static d => d.Code == DiagnosticCode.DeadlineExceeded);
        Assert.NotNull(Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Deadline = TimeSpan.FromMinutes(5) } }).Scene);
    }

    [Fact]
    public void UncheckedLinksAndCallbacks_AreDroppedUnderStrict() {
        PixelScene standard = Arrange(Links, new PixelLayoutOptions()).Scene!;
        ScenePart a = standard.Parts.Single(static p => p.Id == "A");
        Assert.Equal("javascript:alert(1)", a.Link!.Url);
        Assert.NotEmpty(a.Callbacks);

        PixelScene strict = Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Strict }).Scene!;
        ScenePart strictA = strict.Parts.Single(static p => p.Id == "A");
        Assert.Null(strictA.Link);
        Assert.Empty(strictA.Callbacks);
        Assert.Equal("https://example.com/b", strict.Parts.Single(static p => p.Id == "B").Link!.Url);
        // Stricter keeps relative links only.
        Assert.Null(Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Stricter }).Scene!.Parts.Single(static p => p.Id == "B").Link);
    }

    /// <summary>Each output of a builder is written under the profile its layout names, not only arranged under it.</summary>
    [Theory]
    [InlineData("svg")]
    [InlineData("png")]
    [InlineData("sixel")]
    [InlineData("kitty")]
    [InlineData("iterm2")]
    public void Builder_WritesUnderItsLayoutsProfile(string output) {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        flow.Node("a", "A");
        object Draw(SecurityProfile? profile) {
            PixelLayoutOptions? layout = profile is null ? null : new PixelLayoutOptions { Security = profile };
            return output switch {
                "svg" => flow.ToSvg(layout: layout),
                "png" => flow.ToPng(layout: layout),
                _ => flow.ToTerminal(protocol: Enum.Parse<ImageProtocol>(output, ignoreCase: true), layout: layout),
            };
        }
        Assert.Equal(Draw(null), Draw(SecurityProfile.Standard));
        SecurityProfile small = SecurityProfile.Standard with { MaxOutputLength = 100, MaxRasterPixels = 100 };
        Assert.Throws<MermaidException>(() => Draw(small));
    }

    [Theory]
    [InlineData(BidiPolicy.Strip, "x y")]
    [InlineData(BidiPolicy.Isolate, "\u2068x \u202Ey\u2069")]
    public void Bidi_IsolatesOrStripsLabelControls(BidiPolicy policy, string drawn) {
        const string source = "flowchart LR\nA[\"x \u202Ey\"]";
        string svg = Svg(source, SecurityProfile.Standard with { Bidi = policy });
        Assert.Contains(drawn, svg, StringComparison.Ordinal);
        Assert.Contains("x \u202Ey", Svg(source), StringComparison.Ordinal);
        PixelScene scene = Arrange(source, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Bidi = policy } }).Scene!;
        Assert.Equal(drawn, scene.Parts.Single(static p => p.Id == "A").Text);
    }

    [Theory]
    [InlineData("a\u2069\u202Eb", "\u2068a\u202Eb\u2069")]
    [InlineData("\u2067a", "\u2068\u2067a\u2069\u2069")]
    [InlineData("plain", "plain")]
    public void Isolate_DropsAPopThatWouldCloseTheWrapper(string text, string isolated) =>
        Assert.Equal(isolated, BidiText.Apply(text, BidiPolicy.Isolate));

    private sealed class Images : IDiagramImageResolver {
        public List<string> Asked { get; } = [];
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            Asked.Add(reference.ToString());
            image = default;
            return false;
        }
    }

    private sealed class Icons : IDiagramIconResolver {
        public List<string> Asked { get; } = [];
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            Asked.Add(reference.ToString());
            icon = default;
            return false;
        }
    }

    [Theory]
    [InlineData(ReferencePolicy.Any, "https://example.com/a.png,//evil/x.png,http://127.0.0.1/x.png,a/../../x.png,http://0x7f.1/x.png", "fa:fa-user,../etc/passwd")]
    [InlineData(ReferencePolicy.Checked, "https://example.com/a.png", "fa:fa-user")]
    [InlineData(ReferencePolicy.None, "", "")]
    public void References_ReachTheResolversAsThePolicySays(ReferencePolicy policy, string images, string icons) {
        string source = "flowchart LR\nA[\"<img src='https://example.com/a.png'> <img src='http://127.0.0.1/x.png'> <img src='a/../../x.png'> <img src='http://0x7f.1/x.png'>\"]\n"
            + "B@{ img: \"//evil/x.png\" }\nC@{ icon: \"fa:fa-user\" }\nD@{ icon: \"../etc/passwd\" }";
        (Images? imageResolver, Icons? iconResolver) = (new Images(), new Icons());
        Arrange(source, new PixelLayoutOptions {
            ImageLabels = true,
            ImageResolver = imageResolver,
            IconResolver = iconResolver,
            Security = SecurityProfile.Standard with { References = policy },
        });
        Assert.Equal(images.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(), imageResolver.Asked.Distinct().Order());
        Assert.Equal(icons.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(), iconResolver.Asked.Distinct().Order());
    }

    /// <summary>
    /// Whoever opens an SVG fetches the images it names, so <see cref="SecurityProfile.References"/> holds for the images of labels too,
    /// whichever of the two profiles says it. Under the profile of the layout the label shows the alt text instead.
    /// </summary>
    [Theory]
    [InlineData(ReferencePolicy.Any, "https://example.com/a.png,http://169.254.169.254/b.png,a/../c.png,data:image/gif;base64,R0lGODdh")]
    [InlineData(ReferencePolicy.Checked, "https://example.com/a.png,data:image/gif;base64,R0lGODdh")]
    [InlineData(ReferencePolicy.None, "data:image/gif;base64,R0lGODdh")]
    public void References_HoldForTheLabelImagesOfAnSvg(ReferencePolicy policy, string expected) {
        string[] urls = ["https://example.com/a.png", "http://169.254.169.254/b.png", "a/../c.png", "data:image/gif;base64,R0lGODdh"];
        string source = "flowchart LR\n" + string.Join('\n', urls.Select((url, index) => $"N{index}[\"<img src='{url}' alt='alt{index}'>\"]"));
        SecurityProfile profile = SecurityProfile.Standard with { References = policy };
        PixelScene open = Arrange(source, new PixelLayoutOptions { ImageLabels = true }).Scene!;
        PixelScene narrow = Arrange(source, new PixelLayoutOptions { ImageLabels = true, Security = profile }).Scene!;
        foreach (string svg in (ReadOnlySpan<string>)[new ImageRenderer().RenderSvg(open, new ImageOptions { Security = profile }), new ImageRenderer().RenderSvg(narrow)]) {
            foreach (string url in urls)
                Assert.Equal(expected.Contains(url, StringComparison.Ordinal), svg.Contains($"href=\"{url}\"", StringComparison.Ordinal));
        }

        string drawn = new ImageRenderer().RenderSvg(narrow);
        for (int index = 0; index < urls.Length; index++)
            Assert.Equal(!expected.Contains(urls[index], StringComparison.Ordinal), drawn.Contains($">alt{index}<", StringComparison.Ordinal));
    }

    /// <summary>
    /// The host's URL reader has the last word on what an address is: a missing slash, a backslash for one, a hexadecimal part, digits of
    /// another script and escaped dots all name an address or a folder above, as Kroki's CVE-2026-102356 reached its own network.
    /// </summary>
    [Theory]
    [InlineData("http:/169.254.169.254/x.png")]
    [InlineData("http:169.254.169.254/x.png")]
    [InlineData("http://169.254.169.254\\@example.com/x.png")]
    [InlineData("http://127.0.0x0.1/x.png")]
    [InlineData("http://0x7f000001/x.png")]
    [InlineData("http://2130706433/x.png")]
    [InlineData("http://127.0.0.1./x.png")]
    [InlineData("http://[::1]/x.png")]
    [InlineData("http://\uff11\uff12\uff17.0.0.\uff11/x.png")]
    [InlineData("http://127\u30020\u30020\u30021/x.png")]
    [InlineData("http://%31%32%37.0.0.1/x.png")]
    [InlineData("a/%2e%2e/%2E%2e/x.png")]
    [InlineData("a/.%2e/x.png")]
    public void CheckedImages_AddressInAnotherSpelling_IsNotAskedFor(string url) {
        var images = new Images();
        Arrange($"flowchart LR\nB@{{ img: \"{url.Replace("\\", "\\\\", StringComparison.Ordinal)}\" }}", new PixelLayoutOptions {
            ImageLabels = true,
            ImageResolver = images,
            Security = SecurityProfile.Strict,
        });
        Assert.Empty(images.Asked);
    }

    [Theory]
    [InlineData("https://example.com/a..b/x.png")]
    [InlineData("https://1.example.com:8080/x.png")]
    [InlineData("https://xn--e1afmkfd.xn--p1ai/x.png")]
    [InlineData("https://0xbeef.example/x.png")]
    [InlineData("pictures/x.png?size=1.5")]
    public void CheckedImages_PlainName_IsAskedFor(string url) {
        var images = new Images();
        Arrange($"flowchart LR\nB@{{ img: \"{url}\" }}", new PixelLayoutOptions { ImageLabels = true, ImageResolver = images, Security = SecurityProfile.Strict });
        Assert.Equal(url, Assert.Single(images.Asked.Distinct()));
    }

    [Fact]
    public void UseSourceConfig_False_DrawsWithTheHostsOptionsAlone() {
        const string configured = "---\nconfig:\n  theme: dark\n  flowchart:\n    nodeSpacing: 300\n---\nflowchart LR\nA --> B";
        const string plain = "---\ntitle: \n---\nflowchart LR\nA --> B";
        SecurityProfile ignore = SecurityProfile.Standard with { UseSourceConfig = false };
        Assert.NotEqual(Svg(configured), Svg(plain));
        Assert.Equal(Svg("flowchart LR\nA --> B"), Svg(configured, ignore));
    }

    [Fact]
    public void Links_RelativeOnlyAndNone_NarrowTheSvg() {
        string standard = Svg(Links);
        Assert.Contains("https://example.com/b", standard, StringComparison.Ordinal);
        Assert.DoesNotContain("https://example.com/b", Svg(Links, output: SecurityProfile.Standard with { Links = LinkPolicy.RelativeOnly }), StringComparison.Ordinal);
        Assert.DoesNotContain("href=", Svg(Links, output: SecurityProfile.Standard with { Links = LinkPolicy.None }), StringComparison.Ordinal);
        // The stricter of the two holds when the writer allows more.
        PixelScene scene = Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Links = LinkPolicy.RelativeOnly } }).Scene!;
        Assert.DoesNotContain("https://example.com/b", new ImageRenderer().RenderSvg(scene,
            new ImageOptions { Security = SecurityProfile.Standard }), StringComparison.Ordinal);
    }

    [Fact]
    public void MaxOutputLength_RefusesALongerSvg() {
        PixelScene scene = Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Links = LinkPolicy.RelativeOnly } }).Scene!;
        var renderer = new ImageRenderer();
        var options = new ImageOptions { Security = SecurityProfile.Standard with { MaxOutputLength = 100 } };
        Assert.False(renderer.TryRenderSvg(scene, out string? svg, options));
        Assert.Null(svg);
        Assert.Throws<MermaidException>(() => renderer.RenderSvg(scene, options));
        Assert.True(renderer.TryRenderSvg(scene, out svg, new ImageOptions { Security = SecurityProfile.Strict }));
        Assert.Equal(renderer.RenderSvg(scene), svg);
    }

    /// <summary>An SVG written into the host's buffer has the same limit, from either profile: exactly at it passes, and nothing over it is written.</summary>
    [Theory]
    [InlineData(LayoutMode.Pixels)]
    [InlineData(LayoutMode.Cells)]
    public void MaxOutputLength_HoldsForAnSvgInABuffer(LayoutMode mode) {
        var renderer = new ImageRenderer();
        var svg = new ImageOptions();
        PixelScene Under(SecurityProfile? profile) {
            return MermaidDiagram.Arrange(Links, new PixelLayoutOptions { Mode = mode, Security = profile });
        }

        PixelScene free = Under(null);
        var whole = new System.Buffers.ArrayBufferWriter<byte>();
        renderer.WriteSvg(free, whole, svg);
        SecurityProfile exact = SecurityProfile.Standard with { MaxOutputLength = whole.WrittenCount };
        SecurityProfile less = SecurityProfile.Standard with { MaxOutputLength = whole.WrittenCount - 1 };
        PixelScene limited = Under(less);

        Written(output => renderer.WriteSvg(free, output, svg with { Security = exact }));
        Refused(output => renderer.WriteSvg(free, output, svg with { Security = less }));
        Refused(output => renderer.WriteSvg(limited, output, svg with { Security = exact }));
        if (mode == LayoutMode.Cells) {
            TextScene cells = free.Cells!;
            whole.ResetWrittenCount();
            renderer.WriteSvg(cells, whole, svg);
            Written(output => renderer.WriteSvg(cells, output, svg with { Security = SecurityProfile.Standard with { MaxOutputLength = whole.WrittenCount } }));
            Refused(output => renderer.WriteSvg(cells, output, svg with { Security = SecurityProfile.Standard with { MaxOutputLength = whole.WrittenCount - 1 } }));
        }

        void Written(Action<System.Buffers.ArrayBufferWriter<byte>> write) {
            var output = new System.Buffers.ArrayBufferWriter<byte>();
            write(output);
            Assert.Equal(whole.WrittenSpan, output.WrittenSpan);
        }
        void Refused(Action<System.Buffers.ArrayBufferWriter<byte>> write) {
            var output = new System.Buffers.ArrayBufferWriter<byte>();
            Assert.Throws<MermaidException>(() => write(output));
            Assert.True(output.WrittenCount < whole.WrittenCount);
            Assert.True(whole.WrittenSpan.StartsWith(output.WrittenSpan));
        }
    }

    [Fact]
    public void MaxRasterPixels_LowersTheCapAndNeverRaisesIt() {
        var renderer = new ImageRenderer();
        PixelScene small = Arrange(Links, new PixelLayoutOptions()).Scene!;
        var low = new ImageOptions { Security = SecurityProfile.Standard with { MaxRasterPixels = 100 } };
        Assert.False(renderer.TryRenderPng(small, out _, low));
        Assert.Throws<MermaidException>(() => renderer.RenderPng(small, low));
        Assert.True(renderer.TryRenderPng(small, out _, new ImageOptions { Security = SecurityProfile.Stricter }));

        SecurityProfile raised = SecurityProfile.Standard with { MaxRasterPixels = long.MaxValue };
        Assert.Equal(PixelScene.MaxRasterPixels, SecurityProfile.RasterCap(raised));
        PixelScene huge = Arrange(Huge, new PixelLayoutOptions()).Scene!;
        Assert.False(renderer.TryRenderPng(huge, out _, new ImageOptions { Security = raised }));
    }

    /// <summary>The cap holds on every path that makes a raster: a cell scene, each terminal protocol, and frames.</summary>
    [Theory]
    [InlineData(ImageProtocol.Sixel)]
    [InlineData(ImageProtocol.Kitty)]
    [InlineData(ImageProtocol.ITerm2)]
    public void MaxRasterPixels_HoldsForCellScenesAndFrames(ImageProtocol protocol) {
        var renderer = new ImageRenderer();
        var low = new ImageOptions { Protocol = protocol, Security = SecurityProfile.Standard with { MaxRasterPixels = 100 } };
        var roomy = new ImageOptions { Protocol = protocol, Security = SecurityProfile.Stricter };
        PixelScene pixels = Arrange(Links, new PixelLayoutOptions()).Scene!;
        PixelScene cells = Arrange(Links, new PixelLayoutOptions { Mode = LayoutMode.Cells }).Scene!;
        Assert.NotNull(cells.Cells);

        Assert.Throws<MermaidException>(() => renderer.RenderTerminal(pixels, low));
        Assert.Throws<MermaidException>(() => renderer.RenderTerminal(cells, low));
        Assert.Throws<MermaidException>(() => renderer.RenderTerminal(cells.Cells, low));
        Assert.Throws<MermaidException>(() => renderer.RenderPng(cells, low));
        Assert.Throws<MermaidException>(() => renderer.RenderPng(cells.Cells, low));
        Assert.False(renderer.TryRenderPng(cells, out _, low));
        Assert.NotEmpty(renderer.RenderTerminal(cells, roomy));
        Assert.NotEmpty(renderer.RenderPng(cells, roomy));

        var frames = new FrameRenderer();
        var output = new System.Buffers.ArrayBufferWriter<char>();
        Assert.Throws<MermaidException>(() => frames.Render(pixels, 0, 0, output, low));
        Assert.Throws<MermaidException>(() => frames.Render(cells, 0, 0, output, low));
        Assert.Equal(0, output.WrittenCount);
        Assert.True(frames.Render(pixels, 0, 0, output, roomy));
        Assert.True(frames.Render(cells, 0, 0, output, roomy));
    }

    [Fact]
    public void Profile_RejectsNegativeCaps() {
        Assert.Throws<ArgumentOutOfRangeException>(() => Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { MaxSourceLength = -1 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Arrange(Links, new PixelLayoutOptions { Security = SecurityProfile.Standard with { Deadline = TimeSpan.Zero } }));
    }

    /// <summary>Hostile sources under Strict and Stricter: no unchecked link or callback, no BiDi override, no throw.</summary>
    [Theory]
    [InlineData("flowchart LR\nA[\"safe\u202Etxt.exe\"] --> B\nclick A href \"https://ok.example/\u202Egpj.exe\"\nclick B call x()")]
    [InlineData("flowchart LR\nA\nclick A href \" JaVaScRiPt:alert(1)\"")]
    [InlineData("flowchart LR\nA[\"<img src='//evil/x.png'> \u2066\u2069\u2069\u202Ex\"]")]
    public void StrictAndStricter_HoldOnHostileText(string source) {
        foreach (SecurityProfile profile in (ReadOnlySpan<SecurityProfile>)[SecurityProfile.Strict, SecurityProfile.Stricter]) {
            PixelScene scene = Arrange(source, new PixelLayoutOptions { ImageLabels = true, Security = profile }).Scene!;
            foreach (ScenePart part in scene.Parts) {
                Assert.True(part.Link is null || part.Link.TryGetSafeUrl(profile.Links == LinkPolicy.RelativeOnly, out _));
                Assert.Empty(part.Callbacks);
            }
            Assert.True(new ImageRenderer().TryRenderSvg(scene, out string? svg, new ImageOptions { Security = profile }));
            if (profile.Bidi == BidiPolicy.Strip)
                Assert.Equal(-1, svg.AsSpan().IndexOfAny(BidiText.Controls));
        }
    }
}
