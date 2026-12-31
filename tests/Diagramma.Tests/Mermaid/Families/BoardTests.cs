using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Families;

public sealed class BoardTests {
    [Theory]
    [InlineData(25)]
    [InlineData(40)]
    [InlineData(100)]
    public void Kanban_PreservesColumnMembershipCardsAndMetadataAtEveryWidth(int width) {
        TextScene scene = MermaidDiagram.ArrangeText("kanban\n  todo[Todo]\n    docs[Write docs]@{assigned: 'Alice', ticket: ISSUE-42, priority: 'High'}\n    code[Code]\n  done[Done]\n    tests[Tests]", new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Equal(5, shapes.Length);
        SceneShape column = Assert.Single(shapes, shape => shape.Id == "todo");
        foreach (SceneShape card in shapes.Where(shape => shape.Id is "docs" or "code")) {
            Assert.InRange(card.X, column.X + 1, column.X + column.Width - card.Width - 1);
            Assert.InRange(card.Y, column.Y + 1, column.Y + column.Height - card.Height - 1);
        }
        SceneShape docs = Assert.Single(shapes, shape => shape.Id == "docs");
        // Lines break between words; the words, in order, are the card.
        Assert.Equal("Writedocsassigned:Aliceticket:ISSUE-42priority:High", string.Concat(scene.Labels.ToArray()
            .Where(label => label.X > docs.X && label.X < docs.X + docs.Width && label.Y > docs.Y && label.Y < docs.Y + docs.Height)
            .OrderBy(label => label.Y).Select(label => label.Text.Replace(" ", "", StringComparison.Ordinal))));
        Assert.Equal(0xe45756, Assert.Single(shapes, shape => shape.Id == "docs").Style.Stroke.Rgb);
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void Kanban_AcceptsAnonymousNodesEmptyColumnsAndQuotedMetadataCommas() {
        TextScene scene = MermaidDiagram.ArrangeText("kanban\nTodo\n  [Anonymous]@{assigned: 'Alice, Bob'}\nempty[Empty]", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Shapes.Length);
        Assert.Contains("Alice, Bob", scene.ToText());
        Assert.Contains("Empty", scene.ToText());
    }

    [Theory]
    [InlineData(25)]
    [InlineData(40)]
    [InlineData(100)]
    public void Quadrants_PreserveAxisMeaningsPointPositionsAndColors(int width) {
        const string source = "quadrantChart\ntitle Priorities\nx-axis Low --> High\ny-axis Weak --> Strong\nquadrant-1 Expand\nquadrant-2 Promote\nquadrant-3 Revisit\nquadrant-4 Improve\nNorth East: [1, 1]\nSouth West: [0, 0]\nCenter: [0.5, 0.5]";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        // Mermaid 13's text: each point is its key's number in the frame, in the point's colour.
        string[] rows = scene.ToText().Split('\n');
        (int X, int Y) ne = Find('1'), sw = Find('2'), center = Find('3');
        Assert.True(ne.X > center.X && center.X > sw.X);
        Assert.True(ne.Y < center.Y && center.Y < sw.Y);
        Assert.Equal("Priorities", rows[0]);
        Assert.Equal("Strong", rows[1]);
        Assert.Equal("Weak", rows[15]);
        Assert.StartsWith("Low ", rows[16], StringComparison.Ordinal);
        Assert.EndsWith(" High", rows[16], StringComparison.Ordinal);
        Assert.Contains("1  North East (1, 1)", scene.ToText());
        Assert.Contains("2  South West (0, 0)", scene.ToText());
        Assert.NotEqual(scene.CellStyle(ne.X, ne.Y, TextStyle.Plain).Foreground.Rgb, scene.CellStyle(sw.X, sw.Y, TextStyle.Plain).Foreground.Rgb);
        Assert.All(rows, row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));

        (int X, int Y) Find(char key) {
            for (int y = 2; y < 15; y++) {
                if (rows[y].IndexOf(key) is >= 0 and int x)
                    return (x, y);
            }
            Assert.Fail($"No point {key} in the frame.");
            return default;
        }
    }

    [Theory]
    [InlineData("quadrantChart\nP: [NaN, .5]")]
    [InlineData("quadrantChart\nP: [-.1, .5]")]
    [InlineData("quadrantChart\nP: [.5, 1.1]")]
    [InlineData("quadrantChart\nP: [.5, .5, .5]")]
    [InlineData("quadrantChart\nP:::color: [.5, .5]")]
    public void UnsupportedBoardConstructs_RetainSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 100 }));
}
