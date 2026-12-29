using System.Buffers;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Generation;

public sealed class SettingsTests {
    private static readonly MermaidSettings s_all = new() {
        Theme = MermaidTheme.Base,
        FontFamily = "Courier New, monospace",
        FontSize = 20,
        Curve = MermaidCurve.Linear,
        ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = "#ff8800", ["lineColor"] = "#0000ff" },
    };

    /// <summary>One small diagram of each type, made with the given settings.</summary>
    internal static IEnumerable<(string Type, MermaidBuilder Builder)> Diagrams(MermaidSettings? settings) {
        yield return ("flowchart", MermaidDiagram.Flowchart(DiagramDirection.LeftToRight, settings).Nodes("a", "b", "c").Edge("a", "b").Edge("a", "c").Edge("c", "b"));
        yield return ("sequence", MermaidDiagram.Sequence(settings).Participant("a").Participant("b").Message("a", "b", "hi"));
        yield return ("pie", MermaidDiagram.PieChart(settings: settings).Slice("a", 1).Slice("b", 2));
        yield return ("entity", MermaidDiagram.EntityDiagram(settings: settings).Entity("a").Entity("b").OneToMany("a", "b", "has"));
        yield return ("class", MermaidDiagram.ClassDiagram(settings: settings).Class("a").Class("b").Inherits("a", "b"));
        yield return ("state", MermaidDiagram.StateDiagram(settings: settings).State("a").State("b").State("c").Transition("a", "b").Transition("a", "c").Transition("c", "b"));
        yield return ("gantt", MermaidDiagram.Gantt(settings).Task("a", new DateOnly(2026, 1, 5), TimeSpan.FromDays(2)));
        yield return ("xychart", MermaidDiagram.XyChart(settings: settings).Bar("a", 1, 2));
    }

    private sealed class Capture : IThemeValueResolver {
        internal Dictionary<string, string> Values { get; } = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Values[name] = resolved = value;
            return false;
        }
    }

    /// <summary>The font family and theme variables as the parser reads them back.</summary>
    private static Dictionary<string, string> ReadBack(MermaidBuilder builder) {
        var capture = new Capture();
        _ = ThemeReader.Apply(GeneratedDiagram.Parse(builder), new PixelLayoutOptions { ThemeValueResolver = capture });
        return capture.Values;
    }

    [Fact]
    public void AllSettings_AreWrittenAsFrontMatter() {
        Assert.StartsWith("""
            ---
            title: "Plan"
            config:
              theme: base
              fontFamily: "Courier New, monospace"
              themeVariables:
                primaryColor: "#ff8800"
                lineColor: "#0000ff"
                fontSize: "20px"
              flowchart:
                curve: linear
            ---
            flowchart LR

            """.ReplaceLineEndings("\n"), MermaidDiagram.Flowchart(DiagramDirection.LeftToRight, s_all).Title("Plan").Node("a").ToMermaid(), StringComparison.Ordinal);
        Assert.Contains("  state:\n    curve: linear\n---\nstateDiagram-v2", MermaidDiagram.StateDiagram(settings: s_all).State("a").ToMermaid(), StringComparison.Ordinal);
        Assert.DoesNotContain("curve", MermaidDiagram.Sequence(s_all).Participant("a").ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void NoSettings_ChangeNothing() {
        foreach (((string type, MermaidBuilder plain), (_, MermaidBuilder empty)) in Diagrams(null).Zip(Diagrams(new MermaidSettings())))
            Assert.True(plain.ToMermaid() == empty.ToMermaid() && !plain.ToMermaid().Contains("---", StringComparison.Ordinal), type);
        // A curve alone is nothing to a type without curves.
        Assert.StartsWith("pie\n", MermaidDiagram.PieChart(settings: new() { Curve = MermaidCurve.Step }).Slice("a", 1).ToMermaid(), StringComparison.Ordinal);
        Assert.StartsWith("flowchart TB\n", MermaidDiagram.Flowchart().Node("a").Settings(s_all).Settings(null).ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void NoSettings_AllocateNothingMore() {
        var buffer = new ArrayBufferWriter<char>(1 << 12);
        var plain = MermaidDiagram.Flowchart().Node("a");
        long created = Allocations.Measure(() => MermaidDiagram.Flowchart().Node("a").WriteTo(buffer), warmup: 64);
        Assert.Equal(created, Allocations.Measure(() => MermaidDiagram.Flowchart(settings: null).Node("a").WriteTo(buffer), warmup: 64));
        // With settings, writing again is still free, also with a dictionary of theme variables.
        var styled = MermaidDiagram.Flowchart(settings: s_all).Node("a");
        Assert.Equal(0, Allocations.Measure(() => {
            buffer.ResetWrittenCount();
            styled.WriteTo(buffer);
        }, warmup: 64));
    }

    [Fact]
    public void EveryType_ParsesWithItsSettings() {
        foreach (var (type, builder) in Diagrams(s_all)) {
            Dictionary<string, string> values = ReadBack(builder.Title("Title"));
            Assert.True(values.GetValueOrDefault("primaryColor") == "#ff8800" && values.GetValueOrDefault("fontSize") == "20px", type);
        }
    }

    public static TheoryData<string> Hostile() => [
        "a: b", "\"quoted\"", "'single'", "back\\slash", "line\nbreak", "\r\n---\ntitle: x", "---", "# comment", " leading", "trailing ",
        "tab\there", "\u0085\u2028\u2029", "\uFEFFbom", "\uD800 alone", "pair \uD83D\uDE00", "x\uDC00", "{a: 1}", "[1, 2]", "&anchor *alias",
        "!!binary x", "%%{init: {}}%%", "|\n  block", "> folded", "a <b> c", "@at `tick`", "\\u0041", "\u0000\u0001\u007F\u009F", "ﬂ° é 中文",
    ];

    [Theory]
    [MemberData(nameof(Hostile))]
    public void HostileValues_ReadBackAsTheyWere(string value) {
        // Half a surrogate pair cannot be written in UTF-8, so it becomes U+FFFD.
        string expected = string.Concat(value.EnumerateRunes().Select(rune => rune.ToString()));
        var settings = new MermaidSettings { FontFamily = value, ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = value, ["lineColor"] = "#123456" } };
        foreach (var (type, builder) in Diagrams(settings)) {
            string source = builder.Title(value).ToMermaid();
            // Each value stays on its own line: the front matter has eight, and no other line starts or ends it.
            string[] lines = source.Split('\n');
            Assert.True(lines[7] == "---" && lines[1..7].All(line => !line.StartsWith("---", StringComparison.Ordinal)), type + "\n" + source);
            // The settings are written as diagram text, and Mermaid 13 drops a string of diagram text that holds < or >
            // (core/src/config/resolve.ts walkValue, CONFIG_UNSAFE_VALUE): so does reading it back, with MD355 for each.
            if (value.AsSpan().ContainsAny('<', '>')) {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.Parse(source);
                Assert.Equal([DiagnosticCode.ConfigUnsafeValue, DiagnosticCode.ConfigUnsafeValue], document.Diagnostics.ToArray().Select(item => item.Code));
                var capture = new Capture();
                _ = ThemeReader.Apply(document, new PixelLayoutOptions { ThemeValueResolver = capture });
                Assert.True(!capture.Values.ContainsKey("fontFamily") && !capture.Values.ContainsKey("primaryColor"), type);
                Assert.Equal("#123456", capture.Values["lineColor"]);
                continue;
            }
            Dictionary<string, string> values = ReadBack(builder);
            Assert.Equal("#123456", values["lineColor"]);
            Assert.Equal(expected, values["fontFamily"]);
            Assert.Equal(expected, values["primaryColor"]);
        }
    }

    [Fact]
    public void EveryThemeAndCurve_ReadsBackAsMermaid13NamesIt() {
        // Mermaid 13's theme registry (core/src/theme/registry.ts THEME_NAMES) and `auto`, which draws as default on a light page.
        foreach (MermaidTheme theme in Enum.GetValues<MermaidTheme>()) {
            string name = theme switch {
                MermaidTheme.ClassicDark => "classic-dark",
                MermaidTheme.ReduxColor => "redux-color",
                MermaidTheme.ReduxDark => "redux-dark",
                MermaidTheme.ReduxDarkColor => "redux-dark-color",
                MermaidTheme.NeoDark => "neo-dark",
                _ => theme.ToString().ToLowerInvariant(),
            };
            MermaidBuilder builder = MermaidDiagram.Flowchart(settings: new() { Theme = theme }).Node("a");
            Assert.Contains($"\n  theme: {name}\n", builder.ToMermaid(), StringComparison.Ordinal);
            MermaidDocument document = GeneratedDiagram.Parse(builder);
            Assert.Equal(theme == MermaidTheme.Auto ? "default" : name, ThemeReader.Read(document).Theme);
            // A theme Diagramma did not know would warn here.
            _ = ThemeReader.Apply(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 });
            // Diagramma draws every one of them, the redux and neo themes as 13.0.0 does (core/src/theme/registry.ts).
            Assert.Empty(document.Diagnostics.ToArray());
        }
        foreach (MermaidCurve curve in Enum.GetValues<MermaidCurve>()) {
            EdgeCurve expected = curve switch {
                MermaidCurve.Basis => EdgeCurve.Basis,
                MermaidCurve.Linear => EdgeCurve.Linear,
                MermaidCurve.Step => EdgeCurve.Step,
                _ => EdgeCurve.RoundedStep,
            };
            var settings = new MermaidSettings { Curve = curve };
            Assert.Equal(expected, FlowchartConfiguration.FlowchartCurve(GeneratedDiagram.Parse(MermaidDiagram.Flowchart(settings: settings).Node("a"))).Curve);
            Assert.Equal(expected, StateConfiguration.StateGeometry(GeneratedDiagram.Parse(MermaidDiagram.StateDiagram(settings: settings).State("a"))).Curve.Curve);
        }
    }

    [Fact]
    public void Misuse_IsReported() {
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Flowchart(settings: new() { ThemeVariables = new Dictionary<string, string> { ["a b"] = "x" } }).Node("a").ToMermaid());
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Flowchart(settings: new() { ThemeVariables = new Dictionary<string, string> { ["a"] = null! } }).Node("a").ToMermaid());
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Flowchart(settings: new() { FontSize = float.NaN }).Node("a").ToMermaid());
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Flowchart(settings: new() { Theme = (MermaidTheme)99 }).Node("a").ToMermaid());
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Flowchart(settings: new() { Curve = (MermaidCurve)99 }).Node("a").ToMermaid());
    }

    [Fact]
    public void EachSetting_ChangesTheDrawing() {
        // Each setting where Diagramma draws it: a theme and theme variables everywhere, the font family in sequence and class
        // diagrams, the font size in those, and the curve in flowcharts and state diagrams.
        foreach (var (type, plain) in Diagrams(null)) {
            string svg = plain.ToSvg();
            // Auto is the default on a light page.
            Assert.True(Diagrams(new() { Theme = MermaidTheme.Default }).First(diagram => diagram.Type == type).Builder.ToSvg() ==
                Diagrams(new() { Theme = MermaidTheme.Auto }).First(diagram => diagram.Type == type).Builder.ToSvg(), type);
            foreach (MermaidTheme theme in Enum.GetValues<MermaidTheme>().Where(theme => theme is not (MermaidTheme.Default or MermaidTheme.Auto)))
                Assert.True(svg != Diagrams(new() { Theme = theme }).First(diagram => diagram.Type == type).Builder.ToSvg(), type + " " + theme);
            string primary = Diagrams(new() { Theme = MermaidTheme.Base, ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = "#ff8800" } })
                .First(diagram => diagram.Type == type).Builder.ToSvg();
            Assert.True(svg != primary, type);
        }
        string Svg(string type, MermaidSettings? settings) => Diagrams(settings).First(diagram => diagram.Type == type).Builder.ToSvg();
        foreach (string type in new[] { "sequence", "class" })
            Assert.NotEqual(Svg(type, null), Svg(type, new() { FontFamily = "monospace" }));
        // Mermaid 13's gantt gives every text its own size (gantt.fontSize and its metrics), so themeVariables.fontSize only
        // sets the root's font-size there and draws nothing differently.
        foreach (string type in new[] { "sequence", "class" })
            Assert.NotEqual(Svg(type, null), Svg(type, new() { FontSize = 30 }));
        Assert.Equal(Svg("gantt", null), Svg("gantt", new() { FontSize = 30 }));
        Assert.NotEqual(Svg("flowchart", null), Svg("flowchart", new() { Curve = MermaidCurve.Step }));
        Assert.NotEqual(Svg("state", null), Svg("state", new() { Curve = MermaidCurve.Linear }));
    }

    [Fact]
    public void Theme_FromSettings_WinsOverTheDefault_AndLosesToTheOutput() {
        var dark = MermaidDiagram.Flowchart(settings: new() { Theme = MermaidTheme.Dark }).Node("a");
        Assert.Equal(DiagramTheme.Mermaid13Dark.Background, dark.Arrange().Theme!.Background);
        Assert.Equal(DiagramTheme.Mermaid13.Background, MermaidDiagram.Flowchart().Node("a").Arrange().Theme!.Background);
        Assert.Equal(DiagramTheme.Classic.Background, dark.Arrange(DiagramTheme.Classic).Theme!.Background);
        Assert.Equal(DiagramTheme.Mermaid13.Background, dark.Arrange(DiagramTheme.Mermaid13).Theme!.Background);
    }
}
