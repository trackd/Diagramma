using System.Numerics;

namespace Diagramma.Tests.Layout.Pixels.C4;

/// <summary>The C4 grid hands back every box and stretch a full scan finds crossing a query, each once.</summary>
public sealed class C4SpatialGridTests {
    [Fact]
    public void Queries_FindEveryItemAFullScanFinds() {
        var random = new Random(7);
        var grid = new C4SpatialGrid();
        var boxes = new (Vector2 Min, Vector2 Max)[300];
        var stretches = new (Vector2 From, Vector2 To)[300];
        for (int i = 0; i < boxes.Length; i++) {
            Vector2 min = Point(random);
            boxes[i] = (min, min + new Vector2(random.Next(1, 250), random.Next(1, 120)));
            // Upright, level and slanted stretches, some past the grid's bounds.
            Vector2 start = (Point(random) * 1.2f) - new Vector2(100);
            stretches[i] = (i % 3) switch {
                0 => (start, start with { Y = start.Y + random.Next(-900, 900) }),
                1 => (start, start with { X = start.X + random.Next(-900, 900) }),
                _ => (start, (Point(random) * 1.2f) - new Vector2(100)),
            };
        }
        grid.Reset(Vector2.Zero, new Vector2(2000), 64, 0);
        for (int i = 0; i < boxes.Length; i++)
            grid.Box(i, boxes[i].Min, boxes[i].Max);
        for (int i = 0; i < stretches.Length; i++)
            grid.Stretch(boxes.Length + i, stretches[i].From, stretches[i].To);
        for (int query = 0; query < 400; query++) {
            Vector2 min = (Point(random) * 1.1f) - new Vector2(100), max = min + new Vector2(random.Next(0, 300), random.Next(0, 300));
            var near = new HashSet<int>();
            foreach (int item in grid.Over(min, max))
                Assert.True(near.Add(item));
            for (int i = 0; i < boxes.Length; i++) {
                if (MathF.Min(max.X, boxes[i].Max.X) > MathF.Max(min.X, boxes[i].Min.X) && MathF.Min(max.Y, boxes[i].Max.Y) > MathF.Max(min.Y, boxes[i].Min.Y))
                    Assert.Contains(i, near);
            }

            for (int i = 0; i < stretches.Length; i++) {
                if (PixelRoutes.Crosses(stretches[i].From, stretches[i].To, min, max))
                    Assert.Contains(boxes.Length + i, near);
            }
            // Along a stretch, with room: every box the stretch crosses, grown by the room.
            Vector2 from = Point(random);
            Vector2 to = query % 2 == 0 ? Point(random) : new(from.X + 500, from.Y);
            float room = query % 3 * 3;
            var along = new HashSet<int>();
            foreach (int item in grid.Along(from, to, room))
                Assert.True(along.Add(item));
            for (int i = 0; i < boxes.Length; i++) {
                if (PixelRoutes.Crosses(from, to, boxes[i].Min - new Vector2(room), boxes[i].Max + new Vector2(room)))
                    Assert.Contains(i, along);
            }
        }
    }

    [Fact]
    public void Truncate_TakesTheLatestEntriesBackOut() {
        var grid = new C4SpatialGrid();
        grid.Reset(Vector2.Zero, new Vector2(500), 50, 0);
        grid.Box(0, new(10, 10), new(20, 20));
        int mark = grid.Entries;
        grid.Stretch(1, new(0, 15), new(400, 15));
        grid.Box(2, new(12, 12), new(14, 14));
        Assert.Equal([0, 1, 2], Items(grid.Over(new(0, 0), new(30, 30))).Order());
        grid.Truncate(mark);
        Assert.Equal([0], Items(grid.Over(new(0, 0), new(500, 500))));
        grid.Stretch(1, new(15, 0), new(15, 400));
        Assert.Equal([0, 1], Items(grid.Over(new(0, 0), new(30, 30))).Order());
    }

    private static List<int> Items(C4SpatialGrid.Items items) {
        var list = new List<int>();
        foreach (int item in items)
            list.Add(item);
        return list;
    }

    private static Vector2 Point(Random random) => new(random.Next(0, 2000), random.Next(0, 2000));
}
