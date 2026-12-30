using System.Xml;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Security;

/// <summary>The inputs of the published advisories for Mermaid and its renderers, each by its id (docs/internal/reviews/security-2026-12-29.md).</summary>
public sealed class AdvisoryTests {
    private static readonly HashSet<string> s_forbidden = new(StringComparer.OrdinalIgnoreCase) {
        "script", "style", "foreignObject", "iframe", "image", "img", "div", "use", "animate", "set", "object", "embed",
    };

    public static TheoryData<string, string> Injections => new() {
        { "GHSA-w32g-5hqp-gg6q", "flowchart LR\nA[\"<img src=invalid onerror=alert('XSS')></img>\"] --> B" },
        { "CVE-2021-43861", "flowchart LR\nA[\"<iframe srcdoc='<script>alert(1)</script>'></iframe>\"] --> B\nclick A href \"javascript:alert(1)\"" },
        { "CVE-2022-31108 textColor", "%%{init: {\"themeVariables\": {\"textColor\": \"green;} #target { background-color: crimson }\"}}}%%\nflowchart LR\nA --> B" },
        { "CVE-2025-54881", "sequenceDiagram\nparticipant A as Alice<img src=\"x\" onerror=\"document.write(`xss on ${document.domain}`)\">$$\\\\text{Alice}$$\nA->>John: Hello John, how are you?\nAlice-)John: See you later!" },
        { "CVE-2025-54880", "architecture-beta\n    group api(cloud)[API]\n    service db \"<img src=x onerror=\\\"document.write(`xss on ${document.domain}`)\\\">\" [Database] in api" },
        { "CVE-2026-41159", "%%{init: {\"fontFamily\": \"x;a{b} :not(&){background:green !important} c{d}\"}}%%\nflowchart LR\n    A --> B" },
        { "CVE-2026-41149", "stateDiagram-v2\n  classDef xss fill:red</style></svg><style>*{x:x;y:y}</style><div style=\"x:x;color:red;position:fixed\">HACKED</div><svg><style>a:b\n  [*] --> A:::xss" },
        { "CVE-2026-41148", "stateDiagram-v2\n  classDef x }*{ background-image: url(\"http://media.giphy.com/media/SggILpMXO7Xt6/giphy.gif\")}\n  [*] --> A:::x" },
        { "CVE-2026-50159", "---\nconfig:\n  themeCSS: |-\n    & + * { background:red !important; position:fixed !important; }\n---\nflowchart LR\nA --> B" },
        { "CVE-2024-38527", "zenuml\n// p<img onerror=alert(1) src=\"\"/>\nA->B:hi" },
        { "CVE-2026-26226 refused", "flowchart LR\nA --> B\nstyle A fill:red\" onload=\"alert(1)\nclassDef c stroke:\"/><script>alert(1)</script>\nclass B c" },
        { "CVE-2026-77346 href", "flowchart LR\nA --> B\nclick A href \"https://x/' onclick='alert(1)\"" },
        { "CVE-2026-77346 link refused", "flowchart LR\nA --> B\nlinkStyle 0 stroke:red\"/><script>alert(1)</script>" },
        { "CVE-2026-77346 theme", "%%{init: {\"themeVariables\": {\"primaryColor\": \"red\\\" onload=\\\"alert(1)\", \"fontFamily\": \"a\\\" onload=\\\"alert(1)\"}}}%%\nflowchart LR\nA --> B" },
        { "CVE-2026-77346 quadrant", "quadrantChart\ny-axis \"</text><script>alert(1)</script>\" --> \"<img src=x onerror=alert(1)>\"\nA: [0.5, 0.5]" },
        { "CVE-2026-40107", "flowchart LR\nA[\"<img src='//attacker.example/image.png'>\"] --> B" },
        { "CVE-2026-102356", "flowchart LR\nA@{ img: \"http://169.254.169.254/latest/meta-data\", label: \"x\" } --> B" },
        { "CVE-2026-40322", "%%{init: {\"securityLevel\": \"loose\"}}%%\nflowchart LR\nA --> B\nclick A \"javascript:alert(1)\"" },
        { "CVE-2026-130866", "%%{init: {\"securityLevel\": \"loose\", \"dompurifyConfig\": {\"ADD_ATTR\": [\"onerror\"]}}}%%\nflowchart LR\nA[\"<img src=x onerror=alert(1)>\"] --> B" },
        { "CVE-2024-28246", "flowchart LR\nA[\"$$\\\\href{JavaScript:alert(1)}{x}$$\"] --> B" },
        { "CVE-2024-28245", "flowchart LR\nA[\"$$\\\\includegraphics{x' onerror='alert(1)}$$\"] --> B" },
        { "CVE-2025-23207", "flowchart LR\nA[\"$$\\\\htmlData{x onmouseover=alert(1)=1}{y}$$\"] --> B" },
    };

    [Theory]
    [MemberData(nameof(Injections))]
    public void Injection_LeavesNoMarkupInTheSvg(string advisory, string source) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        bool drawn = MermaidDiagram.TryArrange(source, out PixelScene? scene, options);
        // A style that is no colour refuses the whole diagram.
        Assert.Equal(!advisory.EndsWith("refused", StringComparison.Ordinal), drawn);
        if (scene is null)
            return;
        string svg = new ImageRenderer().RenderSvg(scene);
        using var reader = XmlReader.Create(new StringReader(svg), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        foreach (XElement element in XDocument.Load(reader).Descendants()) {
            Assert.False(s_forbidden.Contains(element.Name.LocalName), $"{advisory}: <{element.Name.LocalName}>");
            foreach (XAttribute attribute in element.Attributes()) {
                string name = attribute.Name.LocalName, value = attribute.Value;
                Assert.False(name.StartsWith("on", StringComparison.OrdinalIgnoreCase), $"{advisory}: {name}");
                if (name == "href")
                    Assert.True(value.StartsWith('#') || value.StartsWith("https://", StringComparison.Ordinal), $"{advisory}: {value}");
                if (name is "style" or "class" or "fill" or "stroke" or "font-family")
                    Assert.True(value.IndexOfAny(['{', '}', '<', '>']) < 0 && !value.Contains("url(h", StringComparison.OrdinalIgnoreCase), $"{advisory}: {name}={value}");
            }
        }
    }

    /// <summary>A diagram that never ended, or grew without bound, in the advisory: drawn or refused here, within seconds and a bounded output.</summary>
    [Theory]
    [InlineData("CVE-2026-41150", "gantt\n  excludes monday,tuesday,wednesday,thursday,friday,saturday,sunday\n  DoS :2025-01-01, 1d")]
    [InlineData("CVE-2026-71436", "xychart\n  x-axis 1 --> 1\n  line [1, 2]")]
    [InlineData("CVE-2026-71439", "radar-beta\n  axis a, b\n  curve c {1, 1}\n  ticks 1000000000")]
    [InlineData("CVE-2026-71437", "architecture-beta\n group m(cloud)[Marker]\n service a(server)[A] in __proto__\n service b(server)[B] in m\n a:R -- L:b")]
    [InlineData("CVE-2024-28243", "flowchart LR\nA[\"$$\\\\edef\\\\a{x}\\\\edef\\\\a{\\\\a\\\\a}\\\\edef\\\\a{\\\\a\\\\a}\\\\a$$\"] --> B")]
    [InlineData("CVE-2026-59869", "---\na: &a {x: 1}\nb: &b {<<: [*a, *a]}\nc: {<<: [*b, *b]}\n---\nflowchart LR\nA --> B")]
    public async Task EndlessDiagram_Ends(string advisory, string source) {
        Task<int> work = Task.Run(() => {
            var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
            return MermaidDiagram.TryArrange(source, out PixelScene? scene, options) ? new ImageRenderer().RenderSvg(scene).Length : 0;
        });
        Assert.True(await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(10))) == work, advisory);
        Assert.True(await work < 1_000_000, advisory);
    }

    /// <summary>CVE-2026-77347: 193 items in a grid, and states 200 deep, ran past fixed arrays in another renderer.</summary>
    [Fact]
    public void ManyItemsAndDeepStates_DrawOrAreRefused() {
        foreach (string source in (string[])[
            "classDiagram\n" + string.Concat(Enumerable.Range(0, 400).Select(static i => $"class C{i}\n")),
            "erDiagram\n" + string.Concat(Enumerable.Range(0, 400).Select(static i => $"E{i} {{\nint a\n}}\n")),
            "requirementDiagram\n" + string.Concat(Enumerable.Range(0, 400).Select(static i => $"element e{i} {{\n}}\n")),
            "C4Context\n" + string.Concat(Enumerable.Range(0, 400).Select(static i => $"Person(p{i}, \"p\")\n")),
        ])
            Assert.True(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions()), source[..20]);
        string deep = "stateDiagram-v2\n" + string.Concat(Enumerable.Range(0, 200).Select(static i => $"state s{i} {{\n")) + "a\n" + string.Concat(Enumerable.Repeat("}\n", 200));
        Assert.False(MermaidDiagram.TryArrange(deep, out _, new PixelLayoutOptions()));
    }

    /// <summary>CVE-2024-32036, CVE-2026-106111: bytes of an earlier picture came out of a pooled buffer. Dirty the pool, then encode again.</summary>
    [Theory]
    [InlineData(PngCompression.Fastest)]
    [InlineData(PngCompression.Optimal)]
    [InlineData(PngCompression.Stored)]
    public void DirtyPool_ChangesNoByteOfAnImage(PngCompression compression) {
        Assert.True(MermaidDiagram.TryArrange("flowchart LR\nA --> B", out PixelScene? scene, new PixelLayoutOptions()));
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        var options = new PngOptions { Compression = compression };
        byte[] png = PngEncoder.Encode(raster, options);
        foreach (int size in (int[])[256, 1024, 4096, 8192, 16_384, 32_768, 65_536, 262_144, 1_048_576]) {
            byte[] dirty = System.Buffers.ArrayPool<byte>.Shared.Rent(size);
            dirty.AsSpan().Fill(0xA5);
            System.Buffers.ArrayPool<byte>.Shared.Return(dirty);
        }
        Assert.Equal(png, PngEncoder.Encode(raster, options));
    }
}
