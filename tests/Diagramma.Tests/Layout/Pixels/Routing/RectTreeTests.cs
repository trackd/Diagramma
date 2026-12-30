using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>What <see cref="RectTree"/> finds is what a look at every rectangle finds, moved ones included.</summary>
public sealed class RectTreeTests {
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(65)]
    [InlineData(700)]
    public void Near_FindsEveryRectangleThatMeets(int count) {
        var random = new Random(count);
        var rects = new (Vector2 Min, Vector2 Max)[count];
        var places = new Vector2[count];
        var sizes = new Vector2[count];
        for (int i = 0; i < count; i++) {
            rects[i] = Any(random);
            (places[i], sizes[i]) = ((rects[i].Min + rects[i].Max) / 2, new(random.Next(5), random.Next(5)));
        }
        // One that is nowhere until it is set.
        if (count > 1)
            rects[1] = (new(float.PositiveInfinity), new(float.NegativeInfinity));
        using var tree = new RectTree(places, rects, sizes);
        Check(tree, rects, sizes, random);
        for (int i = 0; i < count; i += 3) {
            rects[i] = Any(random);
            tree.Set(i, rects[i].Min, rects[i].Max);
        }
        Check(tree, rects, sizes, random);
    }

    private static void Check(RectTree tree, (Vector2 Min, Vector2 Max)[] rects, Vector2[] sizes, Random random) {
        for (int round = 0; round < 40; round++) {
            (Vector2 min, Vector2 max) = Any(random);
            var wider = new Vector2(random.Next(-1, 4), random.Next(-1, 4));
            int[] expected = [.. Enumerable.Range(0, rects.Length).Where(i => rects[i].Min.X < max.X && rects[i].Max.X > min.X && rects[i].Min.Y < max.Y && rects[i].Max.Y > min.Y
                && (sizes[i].X > wider.X || sizes[i].Y > wider.Y))];
            List<int> found = [];
            int tests = 0;
            RectTree.Walk walk = tree.Near(min, max);
            for (int i = walk.Next(ref tests, wider); i >= 0; i = walk.Next(ref tests, wider))
                found.Add(i);
            found.Sort();
            Assert.Equal(expected, found);
        }
    }

    private static (Vector2 Min, Vector2 Max) Any(Random random) {
        Vector2 at = new(random.Next(1000), random.Next(1000));
        return (at, at + new Vector2(random.Next(200), random.Next(40)));
    }
}
