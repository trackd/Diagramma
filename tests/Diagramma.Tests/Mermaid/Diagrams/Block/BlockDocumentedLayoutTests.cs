using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Block;

public sealed class BlockDocumentedLayoutTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OfficialExamples_PreserveAuthoredRowsSpansNestingAndConnections(bool modern) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "block-layout-intent.json")));
        foreach (var example in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            using var context = new MermaidParserContext();
            var document = context.Parse(example.GetProperty("source").GetString()!);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
            Assert.Empty(document.Diagnostics.ToArray());
            int Find(string id) => Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index;
            (System.Numerics.Vector2 Min, System.Numerics.Vector2 Max) Bounds(string id) => scene.PartBounds(Find(id));
            foreach (var row in example.GetProperty("rows").EnumerateArray()) {
                string[] ids = row.EnumerateArray().Select(value => value.GetString()!).ToArray();
                for (int i = 1; i < ids.Length; i++) {
                    var left = Bounds(ids[i - 1]);
                    var right = Bounds(ids[i]);
                    Assert.True(left.Max.X < right.Min.X, example.GetProperty("id").GetString());
                    Assert.Equal((left.Min.Y + left.Max.Y) / 2, (right.Min.Y + right.Max.Y) / 2, 1);
                }
            }
            if (example.TryGetProperty("aligned", out var aligned))
                foreach (var column in aligned.EnumerateArray()) {
                    var boxes = column.EnumerateArray().Select(id => Bounds(id.GetString()!)).ToArray();
                    Assert.All(boxes, box => Assert.Equal((boxes[0].Min.X + boxes[0].Max.X) / 2, (box.Min.X + box.Max.X) / 2, 1));
                }
            if (example.TryGetProperty("contains", out var groups))
                foreach (var group in groups.EnumerateObject()) {
                    var outer = Bounds(group.Name);
                    foreach (var id in group.Value.EnumerateArray()) {
                        var inner = Bounds(id.GetString()!);
                        Assert.True(inner.Min.X > outer.Min.X && inner.Max.X < outer.Max.X && inner.Min.Y > outer.Min.Y && inner.Max.Y < outer.Max.Y);
                    }
                }
            foreach (string relation in new[] { "before", "beside" })
                if (example.TryGetProperty(relation, out var pairs))
                    foreach (var pair in pairs.EnumerateArray()) {
                        var first = Bounds(pair[0].GetString()!);
                        var second = Bounds(pair[1].GetString()!);
                        Assert.True(relation == "before" ? first.Max.Y < second.Min.Y : first.Max.X < second.Min.X);
                    }
            var edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
            var expected = example.GetProperty("edges").EnumerateArray().ToArray();
            Assert.Equal(expected.Length, edges.Length);
            foreach (var edge in expected)
                Assert.Contains(edges, actual => actual.From == Find(edge[0].GetString()!) && actual.To == Find(edge[1].GetString()!) && actual.Text == edge[2].GetString());
        }
    }
}
