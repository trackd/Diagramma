using System.Numerics;

namespace Diagramma.Tests.Mermaid.Themes;

/// <summary>
/// The font each Mermaid 13 theme draws with (core/src/theme/specs): the redux family Recursive before the default stack,
/// every other theme the default stack, Arimo first.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ThemeFontTests {
    private static List<GeometryLabel> Labels(string theme, string body, PixelLayoutOptions options) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused($"---\nconfig:\n  theme: {theme}\n---\n{body}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.False(document.HasErrors);
        var sink = new Recorder();
        scene.Draw(new RasterOptions(), ref sink);
        return sink.Labels!;
    }

    private static string[] Families(string theme, PixelLayoutOptions options) =>
        [.. Labels(theme, "flowchart LR\n  A[Measured iiii] --> B[x]\n", options).Select(label => label.FontFamily).Distinct()];

    [Theory]
    [InlineData("redux")]
    [InlineData("redux-color")]
    [InlineData("redux-dark")]
    [InlineData("redux-dark-color")]
    public void ReduxThemes_DrawAndMeasureWithRecursive(string theme) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.Equal([LabelFont.RecursiveFamily], Families(theme, options));
    }

    [Theory]
    [InlineData("default")]
    [InlineData("neo")]
    [InlineData("neo-dark")]
    [InlineData("classic")]
    [InlineData("dark")]
    public void OtherThemes_KeepTheDefaultStack(string theme) =>
        Assert.Equal([LabelFont.SansFamily], Families(theme, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));

    [Fact]
    public void ReduxNodes_AreWiderThanArialMeasuresThem() {
        static float Width(string theme) {
            return Assert.Single(Labels(theme, $"flowchart LR\n  A[{new string('i', 20)}]\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).Width;
        }
        // Recursive's i is 0.35 em, Arimo's 0.222 em (mermaid/src/font-tables.spec.ts).
        Assert.Equal(Width("neo") * 350 / 222, Width("redux"), 1);
    }

    [Fact]
    public void HostFace_StaysUnderRedux() {
        var face = new LabelFont { Kind = LabelFontKind.Monospace };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = face };
        Assert.Equal([LabelFont.MonospaceFamily], Families("redux", options));
    }

    private struct Recorder : IGeometrySink {
        public List<GeometryLabel>? Labels;

        public void BeginFrame(in GeometryFrame frame) => Labels = [];
        public readonly void EndFrame() { }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) { }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) { }
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public readonly void DrawLabel(in GeometryLabel label) => Labels!.Add(label);
    }
}
