using Diagramma.Styling;

namespace Diagramma.Tests.Styling;

/// <summary>
/// Two color readers: a style's <c>color</c> (<see cref="StyleDirectives.StyleRegistry.Color"/>) and a quadrant
/// point's colors (<see cref="QuadrantLowering.Rgb"/>), which are hex only. Each row pins what they read; the last column is
/// what the shared <see cref="CssColor.TryRead"/> makes of the same text: a style differs only in its own words.
/// </summary>
public sealed class StrictColorReaderTests {
    [Theory]
    [InlineData("#f00", 0xff0000, 0xff0000)]
    [InlineData("#FF8000", 0xff8000, 0xff8000)]
    [InlineData("#000000", 0x000000, 0x000000)]
    [InlineData("default", -1, null)]
    [InlineData("DEFAULT", -1, null)]
    [InlineData("red", 0xff0000, 0xff0000)]
    [InlineData("RebeccaPurple", 0x663399, 0x663399)]
    [InlineData("rgb(255, 128, 0)", 0xff8000, 0xff8000)]
    [InlineData("rgb(255,128,0)", 0xff8000, 0xff8000)]
    [InlineData("rgb( 1 , 2 , 3 )", 0x010203, 0x010203)]
    // Mermaid 13's checkCssColor keeps every one of these, and an opacity with them.
    [InlineData("#f008", 0xff0000, 0xff0000)]
    [InlineData("#ff800080", 0xff8000, 0xff8000)]
    [InlineData("rgb(255 128 0)", 0xff8000, 0xff8000)]
    [InlineData("RGB(0, 0, 255)", 0x0000ff, 0x0000ff)]
    [InlineData("rgb(100%, 0%, 0%)", 0xff0000, 0xff0000)]
    [InlineData("rgba(1, 2, 3, 0.5)", 0x010203, 0x010203)]
    [InlineData("rgb(+1, 2, 3)", 0x010203, 0x010203)]
    [InlineData("rgb(1.0, 2, 3)", 0x010203, 0x010203)]
    [InlineData("transparent", 0x000000, 0x000000)]
    [InlineData("hsl(120, 100%, 50%)", 0x00ff00, 0x00ff00)]
    [InlineData(" red", 0xff0000, 0xff0000)]
    [InlineData("rgb(256, 0, 0)", 0xff0000, 0xff0000)]
    [InlineData("rgb(1, 2, 3, 4)", 0x010203, 0x010203)]
    // What neither reads.
    [InlineData("rgb(1, 2)", null, null)]
    [InlineData("rgb()", null, null)]
    [InlineData("f00", null, null)]
    [InlineData("", null, null)]
    public void StyleColor(string value, int? expected, int? css) {
        bool read = StyleDirectives.StyleRegistry.Color(value, out TextColor color);
        Assert.Equal(expected is not null, read);
        if (expected == -1)
            Assert.True(color.IsDefault);
        else if (expected is int rgb)
            Assert.Equal(rgb, color.Rgb);
        Assert.Equal(css, CssColor.TryRead(value, out RgbaColor ink) && ink.Alpha > 0 || value == "transparent" ? ink.Rgb : null);
    }

    [Theory]
    [InlineData("#f00", 0xff0000)]
    [InlineData("f00", 0xff0000)]
    [InlineData("ff8000", 0xff8000)]
    [InlineData("#FF8000", 0xff8000)]
    [InlineData("000000", 0x000000)]
    [InlineData("default", null)]
    [InlineData("#default", null)]
    [InlineData("red", null)]
    [InlineData("#f008", null)]
    [InlineData("f008", null)]
    [InlineData("ff800080", null)]
    [InlineData("rgb(1, 2, 3)", null)]
    [InlineData("##f00", null)]
    [InlineData(" f00", null)]
    [InlineData("-ff", null)]
    [InlineData("", null)]
    public void QuadrantColor(string value, int? expected) => Assert.Equal(expected, QuadrantLowering.Rgb(value));
}
