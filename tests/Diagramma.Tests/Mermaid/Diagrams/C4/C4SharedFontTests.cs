using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4SharedFontTests {
    [Fact]
    public void SharedRoles_ReuseOverridesWithoutMixingFieldsOrRoles() {
        C4Fonts.Cache cache = default;
        float?[] sizes = new float?[C4Configuration.C4FontCount];
        LabelFont?[] families = new LabelFont?[C4Configuration.C4FontCount];
        int?[] weights = new int?[C4Configuration.C4FontCount];
        for (int role = 0; role < sizes.Length; role++) {
            sizes[role] = 12 + role;
            weights[role] = role % 2 == 0 ? 700 : 400;
            var actual = Assert.IsType<PixelFontOverride>(C4Fonts.Resolve(role, sizes, families, weights, cache));
            Assert.Equal(sizes[role], actual.Size);
            Assert.Equal(weights[role] == 700, actual.Bold);
            Assert.Same(actual, C4Fonts.Resolve(role, sizes, families, weights, cache));
            if (role > 0)
                Assert.NotSame(cache[role - 1], actual);
        }
        Assert.Equal(0, Allocations.Measure(() => {
            for (int role = 0; role < sizes.Length; role++)
                C4Fonts.Resolve(role, sizes, families, weights, cache);
        }));
    }

    [Fact]
    public void AbsentOverrides_KeepInheritanceAndAllocateNothing() {
        C4Fonts.Cache cache = default;
        Assert.Null(C4Fonts.Resolve(C4Configuration.C4MessageFontIndex, [], [], [], cache));
        Assert.Equal(0, Allocations.Measure(() => C4Fonts.Resolve(C4Configuration.C4MessageFontIndex, [], [], [], cache)));
    }
}
