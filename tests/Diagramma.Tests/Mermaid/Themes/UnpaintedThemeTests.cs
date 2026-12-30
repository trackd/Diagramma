using System.Collections;
using System.Numerics;
using System.Reflection;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Themes;

/// <summary>A theme's color that paints nothing is kept as a marked number inside; a host reads plain RGB everywhere.</summary>
public sealed class UnpaintedThemeTests {
    private static readonly string[] s_variables = [.. typeof(DiagramTheme).GetProperties().Select(static property => char.ToLowerInvariant(property.Name[0]) + property.Name[1..]),
        "background", "primaryColor", "secondaryColor", "tertiaryColor", "primaryBorderColor", "primaryTextColor", "lineColor", "textColor", "mainBkg", "nodeBorder", "nodeTextColor",
        "titleColor", "clusterBkg", "clusterBorder", "edgeLabelBackground", "noteBkgColor", "noteBorderColor", "noteTextColor", "actorBkg", "actorBorder", "actorTextColor", "actorLineColor",
        "signalColor", "signalTextColor", "labelBoxBkgColor", "labelBoxBorderColor", "labelTextColor", "loopTextColor", "activationBkgColor", "activationBorderColor", "sectionBkgColor",
        "altSectionBkgColor", "sectionBkgColor2", "excludeBkgColor", "taskBkgColor", "taskBorderColor", "activeTaskBkgColor", "doneTaskBkgColor", "critBkgColor", "critBorderColor",
        "gridColor", "todayLineColor", "vertLineColor", "taskTextColor", "taskTextOutsideColor", "personBkg", "personBorder", "classText", "labelColor", "arrowheadColor", "transitionColor",
        "stateBkg", "compositeBackground", "altBackground", "specialStateColor", "requirementBackground", "requirementBorderColor", "requirementTextColor", "relationColor",
        "pieStrokeColor", "pieOuterStrokeColor", "quadrant1Fill", "quadrant2Fill", "quadrantPointFill", "tagLabelColor", "tagLabelBackground", "commitLabelColor", "commitLabelBackground",
        "canvasBkg", "canvasItemBkg", "pie1", "pie2", "git0", "git1", "gitInv0", "cScale0", "cScale1", "cScalePeer1", "cScaleInv1", "fillType0", "fillType1", "venn1"];

    private static Dictionary<string, string> All(string value) => s_variables.Distinct().ToDictionary(static name => name, _ => value);

    [Theory]
    [InlineData(-1)]
    [InlineData(0x1000000)]
    [InlineData(0x1234567)]
    [InlineData(0x1ffffff)]
    [InlineData(int.MinValue)]
    public void FromRgb_OutsideRgb_Throws(int rgb) => Assert.Throws<ArgumentOutOfRangeException>(() => TextColor.FromRgb(rgb));

    [Theory]
    [InlineData("default")]
    [InlineData("base")]
    [InlineData("dark")]
    [InlineData("forest")]
    [InlineData("neutral")]
    public void FromMermaid_UnpaintedColors_AreTheColorBehindAndCanBePassedBack(string name) {
        DiagramTheme theme = DiagramTheme.FromMermaid(name, All("none"))!;
        AssertPlain(theme);
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { DefaultTheme = theme }));
    }

    public static TheoryData<string> Types => [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd")
        .Select(static file => Path.GetFileNameWithoutExtension(file).Split('-')[0]).Distinct().Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Types))]
    public void SceneAndSink_GetPlainRgb(string type) {
        string config = "%%{init: {\"theme\": \"base\", \"themeVariables\": {" + string.Join(',', All("transparent").Select(static pair => $"\"{pair.Key}\": \"{pair.Value}\"")) + "}}}%%\n";
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), type + "*.mmd")) {
            string source = File.ReadAllText(file);
            if (source.StartsWith("---", StringComparison.Ordinal) || !MermaidDiagram.TryArrange(config + source, out PixelScene? scene, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }))
                continue;
            AssertPlain(scene.Theme!);
            var sink = new PlainSink();
            scene.Draw(new RasterOptions(), ref sink);
            Assert.True(sink.Seen > 0, file);
        }
    }

    /// <summary>Mermaid 13 draws no text in such a colour; here the theme's own stays, and the written one is reported.</summary>
    [Theory]
    [InlineData("themeVariables", "nodeTextColor", "none", "flowchart LR\nA[Word]")]
    [InlineData("themeVariables", "textColor", "transparent", "flowchart LR\nA[Word]")]
    [InlineData("themeVariables", "noteTextColor", "rgba(1, 2, 3, 0)", "sequenceDiagram\nA->>B: x\nNote over A: Word")]
    [InlineData("themeVariables", "jsonStringColor", "none", "json\n{ \"a\": \"Word\" }")]
    [InlineData("themeVariables", "treeViewLabelColor", "none", "treeView-beta\n\"Word\"")]
    [InlineData("journey", "titleColor", "none", "journey\ntitle Word\nsection S\n  Tea: 5: Me")]
    [InlineData("railroad", "terminalTextColor", "transparent", "railroad-beta\na = terminal(\"Word\");")]
    public void TextColorThatPaintsNothing_KeepsTheThemes(string section, string name, string value, string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"---\nconfig: {{\"{section}\": {{\"{name}\": \"{value}\"}}}}\n---\n{source}");
        string Draw(MermaidDocument parsed) => SvgEncoder.EncodeToString(MermaidDiagram.Arrange(parsed, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        string svg = Draw(document);
        Assert.Single(document.Diagnostics.ToArray(), static item => item.Severity == DiagnosticSeverity.Warning);
        using var plain = new MermaidParserContext();
        Assert.Equal(Draw(plain.Parse($"---\nconfig: {{}}\n---\n{source}")), svg);
    }

    private static void AssertPlain(DiagramTheme theme) {
        foreach (PropertyInfo property in typeof(DiagramTheme).GetProperties(BindingFlags.Instance | BindingFlags.Public)) {
            object? value = property.GetValue(theme);
            foreach (object? item in value as IEnumerable ?? new[] { value })
                if (item is int color)
                    Assert.True(color is >= 0 and <= 0xffffff, $"{property.Name} {color:x}");
        }
    }

    private struct PlainSink : IGeometrySink {
        internal int Seen;
        public readonly bool SupportsGradientFills => true;

        private void See(RgbaColor ink) {
            Assert.True(ink.Rgb is >= 0 and <= 0xffffff, $"{ink.Rgb:x}");
            Seen++;
        }
        public readonly void BeginFrame(in GeometryFrame frame) => Assert.True(frame.Background is >= -1 and <= 0xffffff, $"{frame.Background:x}");
        public void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) => See(ink);
        public void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) => See(ink);
        public void FillGradientPolygon(scoped ReadOnlySpan<Vector2> points, in GeometryGradient gradient) { See(gradient.From); See(gradient.To); }
        public void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) => See(ink);
        public void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) => See(ink);
        public void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) => See(ink);
        public void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) => See(stroke.Ink);
        public void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) => See(stroke.Ink);
        public void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) => See(stroke.Ink);
        public void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) => See(stroke.Ink);
        public void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) => See(stroke.Ink);
        public void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) => See(stroke.Ink);
        public void DrawLabel(in GeometryLabel label) => See(new(label.Color));
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) => Assert.True(background is >= -1 and <= 0xffffff, $"{background:x}");
        public void DrawText(in GeometryText text) => See(new(text.Color));
        public readonly void EndFrame() { }
    }
}
