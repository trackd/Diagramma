using Diagramma.Mermaid;
using System.Numerics;

namespace Diagramma.Tests.Rendering.Scenes;

/// <summary>The vector output built from the cell drawing draws an entity table's column dividers, as the cells do.</summary>
public sealed class EntityTableGeometryTests {
    private sealed class Lines {
        internal readonly List<(Vector2 Start, Vector2 Finish)> All = [];
    }

    private struct RecordingSink(Lines lines) : IGeometrySink {
        public readonly void BeginFrame(in GeometryFrame frame) { }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) { }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) { }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) => lines.All.Add((start, finish));
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public readonly void DrawLabel(in GeometryLabel label) { }
        public readonly void EndFrame() { }
    }

    [Fact]
    public void Draw_StrokesEachColumnDividerFromTheRuleToTheBottom() {
        using var context = new MermaidParserContext();
        TextScene scene = MermaidDiagram.ArrangeText(context.ParseReused("""
            erDiagram
                CUSTOMER {
                    string name PK "the full name"
                    int age
                }
            """));
        SceneShape table = Assert.Single(scene.Shapes.ToArray(), shape => shape.Id == "CUSTOMER");
        string[] rows = scene.ToText().Split('\n');
        int rule = table.Y + table.HeaderRows + 1, bottom = table.Y + table.Height - 1;
        // The type, name, keys and comment columns: three dividers, each a ┬ on the rule.
        int[] dividers = Enumerable.Range(table.X + 1, table.Width - 2).Where(x => rows[rule][x] == '┬').ToArray();
        Assert.Equal(3, dividers.Length);

        var options = new RasterOptions { CellWidth = 10, CellHeight = 20 };
        var lines = new Lines();
        var sink = new RecordingSink(lines);
        scene.Draw(options, ref sink);
        foreach (int x in dividers) {
            float cx = (x * 10) + 5.5f;
            Assert.Contains(lines.All, line => line.Start.X == cx && line.Finish.X == cx && line.Start.Y == (rule * 20) + 10.5f && line.Finish.Y == (bottom * 20) + 10.5f);
        }
    }

    [Fact]
    public void Rasterize_InksEachColumnDividerFromTheRuleToTheBottom() {
        using var context = new MermaidParserContext();
        TextScene scene = MermaidDiagram.ArrangeText(context.ParseReused("""
            erDiagram
                CUSTOMER {
                    string name PK "the full name"
                    int age
                }
            """));
        SceneShape table = Assert.Single(scene.Shapes.ToArray(), shape => shape.Id == "CUSTOMER");
        string[] rows = scene.ToText().Split('\n');
        int rule = table.Y + table.HeaderRows + 1, bottom = table.Y + table.Height - 1;
        int[] dividers = Enumerable.Range(table.X + 1, table.Width - 2).Where(x => rows[rule][x] == '┬').ToArray();
        Assert.Equal(3, dividers.Length);

        Raster raster = scene.Rasterize(10, 20);
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        foreach (int x in dividers) {
            int px = (x * 10) + 5;
            // Every pixel row from the rule's middle to the bottom border's middle is inked, through the attribute rows.
            for (int y = (rule * 20) + 10; y <= (bottom * 20) + 10; y++)
                Assert.NotEqual(0, pixels[(y * raster.Width) + px]);
        }
        // A column with no divider stays blank across an attribute row.
        int free = Enumerable.Range(table.X + 2, table.Width - 4).First(x => !dividers.Contains(x) && rows[rule + 1][x] == ' ');
        Assert.Equal(0, pixels[(((rule + 1) * 20) + 10) * raster.Width + (free * 10) + 5]);
    }
}
