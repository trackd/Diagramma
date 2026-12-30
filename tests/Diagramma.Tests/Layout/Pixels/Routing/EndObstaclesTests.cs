using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

public sealed class EndObstaclesTests {
    /// <summary>Many obstacles are looked up by where they are; the answer is that of looking at each one alone.</summary>
    [Theory]
    [InlineData(1, 1f)]
    [InlineData(2, 1f)]
    [InlineData(3, 40f)]
    [InlineData(4, 0.02f)]
    public void ManyObstacles_AnswerAsEachOneAlone(int seed, float flat) {
        var random = new Random(seed);
        var shift = new Vector2(random.Next(-50, 50), random.Next(-50, 50));
        var all = new EndObstacles();
        var alone = new List<EndObstacles>();
        for (int i = 0; i < 300; i++) {
            Vector2 at = Point(), to = random.Next(3) switch { 0 => Point(), 1 => at with { X = Point().X }, _ => at with { Y = Point().Y } }, half = new(random.Next(2, 40), random.Next(2, 20));
            Action<EndObstacles> add = (i % 3) switch { 0 => one => one.AddLine(at, to), 1 => one => one.AddBox(at, half), _ => one => one.AddLabel(at, half) };
            var single = new EndObstacles();
            alone.Add(single);
            // The last ones come after the rest is in, as the labels placed before a label do.
            if (i < 200 || i % 3 != 2) {
                if (i < 200) {
                    add(all);
                    add(single);
                }
                single.Fill(shift);
            }
            else {
                single.Fill(shift);
                add(single);
            }
            if (i == 199)
                all.Fill(shift);
            if (i >= 200 && i % 3 == 2)
                add(all);
        }
        int clear = 0;
        for (int i = 0; i < 4_000; i++) {
            Vector2 center = Point() * 1.1f, half = new(random.Next(1, 12), random.Next(1, 8));
            bool expected = alone.TrueForAll(one => one.IsClear(center, half));
            Assert.Equal(expected, all.IsClear(center, half));
            clear += expected ? 1 : 0;
        }
        Assert.InRange(clear, 1, 3_999);
        all.Clear();
        all.Fill(shift);
        Assert.True(all.IsClear(Vector2.Zero, Vector2.One));

        Vector2 Point() => new(random.NextSingle() * 3_000 * flat, random.NextSingle() * 3_000 / flat);
    }
}
