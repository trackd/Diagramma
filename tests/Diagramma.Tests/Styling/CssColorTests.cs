using Diagramma.Styling;

namespace Diagramma.Tests.Styling;

/// <summary>The one CSS color reader: style values (<see cref="CssColor.TryRead"/>) and theme variables (<see cref="CssColor.TryReadComponents"/>).</summary>
[Collection(SerialAllocations.Name)]
public sealed class CssColorTests {
    [Theory]
    [InlineData("red", 0xff0000, 255)]
    [InlineData("RED", 0xff0000, 255)]
    [InlineData("RebeccaPurple", 0x663399, 255)]
    [InlineData("aqua", 0x00ffff, 255)]
    [InlineData("grey", 0x808080, 255)]
    [InlineData("darkgrey", 0xa9a9a9, 255)]
    [InlineData("LightSlateGrey", 0x778899, 255)]
    [InlineData("transparent", 0x000000, 0)]
    public void NamedColors(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    [Theory]
    [InlineData("#f00", 0xff0000, 255)]
    [InlineData("#FFF", 0xffffff, 255)]
    [InlineData("#f008", 0xff0000, 136)]
    [InlineData("#ff8000", 0xff8000, 255)]
    [InlineData("#ff800080", 0xff8000, 128)]
    [InlineData("#FF8000", 0xff8000, 255)]
    public void HexColors(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    [Theory]
    [InlineData("rgb(255, 128, 0)", 0xff8000, 255)]
    [InlineData("rgb(255 128 0)", 0xff8000, 255)]
    [InlineData("rgba(255, 128, 0, 0.5)", 0xff8000, 128)]
    [InlineData("rgb(255 128 0 / 50%)", 0xff8000, 128)]
    [InlineData("rgb(100%, 50%, 0%)", 0xff8000, 255)]
    [InlineData("RGB(0, 0, 255)", 0x0000ff, 255)]
    [InlineData("hsl(120, 100%, 50%)", 0x00ff00, 255)]
    [InlineData("hsl(120 100% 25%)", 0x008000, 255)]
    [InlineData("hsla(240, 100%, 50%, 0.25)", 0x0000ff, 64)]
    [InlineData("hsl(240deg 100% 50% / 25%)", 0x0000ff, 64)]
    public void FunctionalColors(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    [Theory]
    [InlineData("rgba(0,0,0,0.3)", 0x000000, 77)]
    [InlineData("rgb(300, 0, 0)", 0xff0000, 255)]
    [InlineData("hsl(0.5turn 100% 50%)", 0x00ffff, 255)]
    [InlineData("hwb(0 0% 0%)", 0xff0000, 255)]
    [InlineData("lab(50 40 30)", 0xbb5846, 255)]
    [InlineData("color-mix(in srgb, red, blue)", 0x800080, 255)]
    [InlineData("rgb(none 0 0)", 0x000000, 255)]
    public void EdgeForms(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    [Theory]
    [InlineData("  red  ", 0xff0000, 255)]
    [InlineData("\tred\n", 0xff0000, 255)]
    [InlineData(" #00ff00 ", 0x00ff00, 255)]
    [InlineData("rgb( 255 , 0 , 0 )", 0xff0000, 255)]
    [InlineData("rgb(\t255\n0 0)", 0xff0000, 255)]
    [InlineData("hsl(0,100%,50%)", 0xff0000, 255)]
    public void WhitespaceForms(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#ff")]
    [InlineData("#12345")]
    [InlineData("#ggg")]
    [InlineData("notacolor")]
    [InlineData("red;")]
    [InlineData("rgb(1, 2)")]
    [InlineData("rgb(1 2 3")]
    [InlineData("rgb(1, 2 3)")]
    [InlineData("hsl(0, 100%)")]
    [InlineData("color-mix(in srgb, red)")]
    [InlineData("rgb(255,,0,0)")]
    [InlineData("default")]
    [InlineData("Window")]
    [InlineData("hsl(none, 100%, 50%)")]
    [InlineData("hsl(none 100% / none)")]
    [InlineData("hsl(none 100% 50% / none / .5)")]
    [InlineData("lab(50 0)")]
    [InlineData("lab(50, 0, 0)")]
    [InlineData("lch(50 20 30% )")]
    [InlineData("oklab(.5 0 0 / 50% / 20%)")]
    [InlineData("oklch(from red l c h)")]
    [InlineData("lightsteelgrey")]
    [InlineData("rgb(10%, 0, 0)")]
    [InlineData("hsl(0, 100, 50%)")]
    [InlineData("hsl(0grads, 100%, 50%)")]
    [InlineData("hwb(0, 0%, 0%)")]
    [InlineData("hwb(0 10% 20% 50%)")]
    [InlineData("hwb(0 10% / 50%)")]
    [InlineData("hwb(0 0% 0% / none%)")]
    [InlineData("color(srgb 1 0)")]
    [InlineData("color(srgb 1. 0 0)")]
    [InlineData("color(unknown 1 0 0)")]
    [InlineData("color-mix(in srgb, red 120%, blue)")]
    [InlineData("color-mix(in srgb, red 20.%, blue)")]
    [InlineData("color-mix(in srgb, 20% red 30%, blue)")]
    [InlineData("color-mix(in oklab, red, blue)")]
    [InlineData("color-mix(in srgb, var(--unknown), blue)")]
    [InlineData("hsl(0, 100%, 50% / 0.5)")]
    [InlineData("hsla(0 1, 100%, 50%, 0.5)")]
    [InlineData("notgrey")]
    [InlineData("rgb(none, 0, 0)")]
    [InlineData("rgb(none 0)")]
    [InlineData("rgb(none 0 0 / none / 1)")]
    public void InvalidColors(string value) => Assert.False(CssColor.TryRead(value, out _));

    /// <summary>Missing (<c>none</c>) components, out-of-range values, angle units, legacy and modern syntax, and
    /// <c>color-mix</c> in sRGB, as CSS Color 4 computes them.</summary>
    [Theory]
    [InlineData("rgba(255, 0, 0, 0.5)", 0xff0000, 128)]
    [InlineData("#ff000080", 0xff0000, 128)]
    [InlineData("hsl(360deg, 100%, 50%)", 0xff0000, 255)]
    [InlineData("hsl(100grad, 100%, 50%)", 0x80ff00, 255)]
    [InlineData("hsl(3.141592653589793rad, 100%, 50%)", 0x00ffff, 255)]
    [InlineData("hsl(-0.25turn, 100%, 50%)", 0x8000ff, 255)]
    [InlineData("HSLA(240, 100%, 50%, 0.25)", 0x0000ff, 64)]
    [InlineData("hsl(0 100% 50% / 50%)", 0xff0000, 128)]
    [InlineData("hwb(120 20% 30%)", 0x33b333, 255)]
    [InlineData("HWB(360deg 20% 30% / 50%)", 0xb33333, 128)]
    [InlineData("hwb(-.25turn 0% 0%)", 0x8000ff, 255)]
    [InlineData("hwb(200grad 10% 20%)", 0x1acccc, 255)]
    [InlineData("hwb(3.141592653589793rad 25% 25%)", 0x40bfbf, 255)]
    [InlineData("hwb(0 80% 80%)", 0x808080, 255)]
    [InlineData("hwb(60.25 124.26% 16.29%)", 0xe1e1e1, 255)]
    [InlineData("hwb(0 -10% 110%)", 0x000000, 255)]
    [InlineData("hwb(0 20 30)", 0xb33333, 255)]
    [InlineData("hwb(none none none)", 0xff0000, 255)]
    [InlineData("hwb(0 0% 0% / none)", 0xff0000, 0)]
    [InlineData("color-mix(in srgb, hwb(0 0% 0% / none), blue)", 0x800080, 255)]
    [InlineData("color-mix(in srgb, hwb(0 0% 0% / none), rgba(0,0,255,0.4))", 0x800080, 102)]
    [InlineData("color-mix(in srgb, rgba(0,0,255,0.4), hwb(0 0% 0% / none))", 0x800080, 102)]
    [InlineData("color-mix(in srgb, hwb(0 0% 0% / none) 20%, blue 20%)", 0x800080, 102)]
    [InlineData("color-mix(in srgb, hwb(0 0% 0% / none), hwb(120 0% 0% / none))", 0x808000, 0)]
    [InlineData("color-mix(in srgb, color-mix(in srgb, hwb(0 0% 0% / none) 20%, hwb(120 0% 0% / none) 20%), blue)", 0x404080, 255)]
    [InlineData("color-mix(in srgb, hwb(0 0% .1%), black)", 0x7f0000, 255)]
    [InlineData("rgb(100% 0% 0% / 50%)", 0xff0000, 128)]
    [InlineData("rgb(none 127.5 0 / none)", 0x008000, 0)]
    [InlineData("color-mix(in srgb, rgb(none 0 0), rgb(255 0 255))", 0xff0080, 255)]
    [InlineData("color(srgb 1 0 0 / 50%)", 0xff0000, 128)]
    [InlineData("color(srgb 100% 0% 50% / 25%)", 0xff0080, 64)]
    [InlineData("color(srgb none 0.5 0)", 0x008000, 255)]
    [InlineData("color(srgb 1 0 0 / none)", 0xff0000, 0)]
    [InlineData("color-mix(in srgb, color(srgb none 0 0), red)", 0xff0000, 255)]
    [InlineData("color-mix(in srgb, color(srgb 1 none 0 / none), rgb(0 255 255 / 0.4))", 0x80ff80, 102)]
    [InlineData("color-mix(in srgb, color-mix(in srgb, color(srgb none 1 0), color(srgb none 0 1)), red)", 0xff4040, 255)]
    [InlineData("color-mix(in srgb, red 25%, blue)", 0x4000bf, 255)]
    [InlineData("color-mix(in srgb, 25% red, blue)", 0x4000bf, 255)]
    [InlineData("color-mix(in srgb, red 20%, blue 20%)", 0x800080, 102)]
    [InlineData("color-mix(in srgb, transparent, red)", 0xff0000, 128)]
    [InlineData("color-mix(in srgb, red 0%, blue 0%)", 0x800080, 0)]
    [InlineData("color-mix(in srgb, rgb(none 0 0 / none) 0%, blue 0%)", 0x000080, 0)]
    [InlineData("color-mix(in srgb, rgb(255 0 0 / none) 0%, rgb(0 0 255 / none) 0%)", 0x800080, 0)]
    [InlineData("color-mix(in srgb, color-mix(in srgb, rgb(255 0 0 / none) 0%, rgb(0 0 255 / none) 0%), white)", 0xbf80bf, 255)]
    [InlineData("color-mix(in srgb, color(srgb 2 0 0), blue)", 0xff0080, 255)]
    [InlineData("color-mix(in srgb, rgba(255, 0, 0, 0.5), blue)", 0x5500aa, 191)]
    [InlineData("color-mix(in srgb, rgb(0.6 0 0), black)", 0x000000, 255)]
    [InlineData("color-mix(in srgb, hsl(0 100% 0.1%), black)", 0x000000, 255)]
    [InlineData("hsl(0 100% 50% / none)", 0xff0000, 0)]
    [InlineData("color-mix(in srgb, hsl(none none none / none), rgb(none 255 255 / .4))", 0x00ffff, 102)]
    [InlineData("color-mix(in srgb, hwb(none none none / none), rgb(none 255 255 / .4))", 0x00ffff, 102)]
    [InlineData("color-mix(in srgb, color-mix(in srgb, red, blue), white)", 0xbf80bf, 255)]
    [InlineData("rgb(0.5 0 0)", 0x010000, 255)]
    [InlineData("rgb(2.5 0 0)", 0x030000, 255)]
    [InlineData("rgb(50% 0% 0%)", 0x800000, 255)]
    [InlineData("rgb(0.5, 0, 0)", 0x010000, 255)]
    [InlineData("DARKGREY", 0xa9a9a9, 255)]
    [InlineData("lightgrey", 0xd3d3d3, 255)]
    [InlineData("slategrey", 0x708090, 255)]
    [InlineData("darkslategrey", 0x2f4f4f, 255)]
    [InlineData("lightslategrey", 0x778899, 255)]
    [InlineData("dimgrey", 0x696969, 255)]
    [InlineData("lab(50 0 0)", 0x777777, 255)]
    [InlineData("lab(50 0 0 / 50%)", 0x777777, 128)]
    [InlineData("color(display-p3 1 0 0 / 50%)", 0xff0000, 128)]
    [InlineData("color-mix(in srgb, grey, white)", 0xc0c0c0, 255)]
    [InlineData("hsl(none 100% 50%)", 0xff0000, 255)]
    [InlineData("hsl(0 none 50%)", 0x808080, 255)]
    [InlineData("hsl(0 100% none)", 0x000000, 255)]
    [InlineData("hsl(0 200% 25%)", 0x800000, 255)]
    [InlineData("hsl(0 200% 75%)", 0xff8080, 255)]
    [InlineData("hsl(0 200% 25% / .5)", 0x800000, 128)]
    [InlineData("hsl(none 200% 25%)", 0xbf0000, 255)]
    [InlineData("color-mix(in srgb, hsl(0 200% 25%), black)", 0x600000, 255)]
    [InlineData("hsla(none 100% 50% / .5)", 0xff0000, 128)]
    [InlineData("color-mix(in srgb, hsl(none 100% 50%), blue)", 0x800080, 255)]
    [InlineData("color-mix(in srgb, hsl(0 100% 50% / none), rgb(0 0 255 / .4))", 0x800080, 102)]
    [InlineData("color-mix(in srgb, hwb(none none none), white)", 0xffffff, 255)]
    [InlineData("color-mix(in srgb, hwb(none none none), rgb(none none none))", 0x000000, 255)]
    [InlineData("color-mix(in srgb, color-mix(in srgb, hwb(none none none), rgb(none none none)), blue)", 0x0000ff, 255)]
    [InlineData("color-mix(in srgb, hsl(none 0% -10% / .4), rgb(100 50 200 / .3))", 0x2b1556, 89)]
    [InlineData("color-mix(in srgb, hsl(none 15.5% 150% / .4), rgb(100 50 200 / .3))", 0xfafbff, 89)]
    [InlineData("color-mix(in srgb, hsl(-30 150% 50% / 1), rgb(100 50 200 / .3))", 0xff0090, 166)]
    [InlineData("rgba(1 none 0)", 0x010000, 255)]
    [InlineData("color-mix(in srgb, rgb(255 0 0 / none), rgb(0 0 255 / .5))", 0x800080, 128)]
    [InlineData("color-mix(in srgb, rgb(none 300 0), rgb(255 0 255))", 0xff8080, 255)]
    [InlineData("color-mix(in srgb, rgb(none 100% -30), rgb(255 0 255))", 0xff8080, 255)]
    public void BrowserColors(string value, int rgb, int alpha) => AssertInk(value, rgb, alpha);

    private static void AssertInk(string value, int rgb, int alpha) {
        Assert.True(CssColor.TryRead(value, out RgbaColor ink));
        Assert.Equal((rgb, alpha), (ink.Rgb, ink.Alpha));
    }

    /// <summary>The name table is CSS's: every opaque, non-system <see cref="System.Drawing.KnownColor"/>, plus the <c>grey</c> spellings.</summary>
    [Fact]
    public void NamesMatchKnownColors() {
        int count = 0;
        foreach (System.Drawing.KnownColor known in Enum.GetValues<System.Drawing.KnownColor>()) {
            var color = System.Drawing.Color.FromKnownColor(known);
            string name = known.ToString();
            if (color.IsSystemColor || color.A != 255) {
                Assert.False(CssColor.TryName(name, out _), name);
                continue;
            }
            Assert.True(CssColor.TryName(name, out int rgb), name);
            Assert.Equal((color.R << 16) | (color.G << 8) | color.B, rgb);
            count++;
            if (name.EndsWith("Gray", StringComparison.Ordinal)) {
                Assert.True(CssColor.TryName(string.Concat(name.AsSpan(0, name.Length - 4), "grey"), out int grey), name);
                Assert.Equal(rgb, grey);
                count++;
            }
        }
        Assert.Equal(148, count);
    }

    [Theory]
    [InlineData("transparent")]
    [InlineData("re")]
    [InlineData("lightgoldenrodyellowx")]
    [InlineData("red ")]
    [InlineData("rëd")]
    [InlineData("blac\u212a")]
    [InlineData("\u017fnow")]
    public void NotNames(string value) => Assert.False(CssColor.TryName(value, out _));

    /// <summary>Alpha rounds half away from zero, as browsers do when they store it in a byte.</summary>
    [Theory]
    [InlineData("rgba(0, 0, 0, 0.5)", 128)]
    [InlineData("rgba(0, 0, 0, 0.3)", 77)]
    [InlineData("rgb(0 0 0 / 0.1%)", 0)]
    [InlineData("rgb(0 0 0 / 0.2%)", 1)]
    [InlineData("rgba(0, 0, 0, 1.5)", 255)]
    [InlineData("rgba(0, 0, 0, -1)", 0)]
    public void AlphaRounding(string value, int alpha) {
        Assert.True(CssColor.TryRead(value, out RgbaColor ink));
        Assert.Equal(alpha, ink.Alpha);
    }

    /// <summary>Theme variables: khroma's lenient reading, with the unrounded alpha and the exact channels.</summary>
    [Theory]
    [InlineData("#fff8", 0xffffff, 0x88 / 255.0)]
    [InlineData("  #123456  ", 0x123456, 1)]
    [InlineData("transparent", 0x000000, 0)]
    [InlineData("TRANSPARENT", 0x000000, 0)]
    [InlineData("SlateGrey", 0x708090, 1)]
    [InlineData("rgba(10, 20, 30, 0.25)", 0x0a141e, 0.25)]
    [InlineData("RGBA(10 20 30 / 25%)", 0x0a141e, 0.25)]
    [InlineData("rgb(1, 2 3)", 0x010203, 1)]
    [InlineData("hsl(120 100 50)", 0x00ff00, 1)]
    [InlineData("#123", 0x112233, 1)]
    [InlineData("#112233", 0x112233, 1)]
    [InlineData("#ffffff80", 0xffffff, 0x80 / 255.0)]
    [InlineData("red", 0xff0000, 1)]
    [InlineData("lightgrey", 0xd3d3d3, 1)]
    [InlineData(" darkgrey ", 0xa9a9a9, 1)]
    [InlineData("rgb(1, 2, 3)", 0x010203, 1)]
    [InlineData("RGB(1, 2, 3)", 0x010203, 1)]
    [InlineData("rgb(1\t2\t3)", 0x010203, 1)]
    [InlineData("rgb(100%, 0%, 0%)", 0xff0000, 1)]
    [InlineData("rgba(255, 255, 255, 0.5)", 0xffffff, 0.5)]
    [InlineData("rgb(255 255 255 / 50%)", 0xffffff, 0.5)]
    [InlineData("hsl(120, 100%, 50%)", 0x00ff00, 1)]
    [InlineData("Hsl(120, 100%, 50%)", 0x00ff00, 1)]
    [InlineData("hsla(-240deg, 100%, 50%, 1)", 0x00ff00, 1)]
    [InlineData("hsl(200grad, 100%, 50%)", 0x00ffff, 1)]
    [InlineData("hsl(0.5turn, 100%, 50%)", 0x00ffff, 1)]
    [InlineData("hsl(3.141592653589793rad, 100%, 50%)", 0x00ffff, 1)]
    [InlineData("hwb(194 10% 20%)", 0x1aa2cc, 1)]
    [InlineData("hwb(194 10% 20% / 0.5)", 0x1aa2cc, 0.5)]
    [InlineData("color-mix(in srgb, red, blue)", 0x800080, 1)]
    [InlineData("rgb(none 0 0)", 0x000000, 1)]
    public void ThemeComponents(string value, int rgb, double alpha) {
        Assert.True(CssColor.TryReadComponents(value, out int actual, out double actualAlpha, out _));
        Assert.Equal((rgb, alpha), (actual, actualAlpha));
    }

    [Theory]
    [InlineData("")]
    [InlineData("default")]
    [InlineData("rgb(1, 2)")]
    [InlineData("lab(50 40)")]
    [InlineData("hwb(194, 10%, 20%)")]
    [InlineData("rgb(1, 2, 3, 4, 5)")]
    [InlineData("nope")]
    [InlineData("#12")]
    [InlineData("#gggggg")]
    [InlineData("rgb(a, b, c)")]
    [InlineData("url(x)")]
    [InlineData("rgb(1, 2, 3")]
    public void NotThemeComponents(string value) => Assert.False(CssColor.TryReadComponents(value, out _, out _, out _));

    [Fact]
    public void ThemeComponentsArePrecise() {
        Assert.True(CssColor.TryReadComponents("rgb(127.5, 0, 0)", out int rgb, out _, out (double R, double G, double B) precise));
        Assert.Equal(0x800000, rgb);
        Assert.Equal(0.5, precise.R, 10);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void NestedSrgbMix_RespectsDepthBound(int depth, bool accepted) {
        string value = "red";
        for (int i = 0; i < depth; i++)
            value = $"color-mix(in srgb,red,{value})";
        Assert.Equal(accepted, CssColor.TryRead(value, out RgbaColor ink));
        if (accepted)
            Assert.Equal(0xff0000, ink.Rgb);
    }

    [Theory]
    [InlineData("lab(60 50 -30)", 0xd16bc7, 255)]
    [InlineData("lab(60% 40% -24% / 50%)", 0xd16bc7, 128)]
    [InlineData("lab(150 0 0)", 0xffffff, 255)]
    [InlineData("lch(50 50 30deg)", 0xbf544f, 255)]
    [InlineData("lch(60% 33.3333333333% 30 / .5)", 0xdc6f67, 128)]
    [InlineData("lch(60 50 .5turn)", 0x00a78f, 255)]
    [InlineData("oklab(.7 .1 -.1)", 0xbf81da, 255)]
    [InlineData("oklab(70% 25% -25%)", 0xbf81da, 255)]
    [InlineData("oklch(.7 .2 120deg)", 0x90ae00, 255)]
    [InlineData("oklch(70% 50% 120)", 0x90ae00, 255)]
    [InlineData("color-mix(in srgb, lab(60 50 -30), blue)", 0x6835e3, 255)]
    [InlineData("color-mix(in srgb, lab(60% 40% -24%), blue)", 0x6835e3, 255)]
    [InlineData("color-mix(in srgb, lab(none none none / none), rgb(none 255 255 / .4))", 0x00ffff, 102)]
    [InlineData("color-mix(in srgb, rgb(100% 0% 0%), blue)", 0x800080, 255)]
    public void LabFamilies_MatchBrowserWithinOneChannelValue(string value, int expected, int alpha) {
        Assert.True(CssColor.TryRead(value.AsSpan(), out RgbaColor ink));
        Assert.InRange(Math.Abs(((ink.Rgb >> 16) & 255) - ((expected >> 16) & 255)), 0, 1);
        Assert.InRange(Math.Abs(((ink.Rgb >> 8) & 255) - ((expected >> 8) & 255)), 0, 1);
        Assert.InRange(Math.Abs((ink.Rgb & 255) - (expected & 255)), 0, 1);
        Assert.Equal(alpha, ink.Alpha);
    }

    [Fact]
    public void LabMix_UsesNoWarmAllocations() {
        const string color = "color-mix(in srgb, lab(60% 40% -24% / 50%), oklch(.7 .2 120deg))";
        Assert.True(CssColor.TryRead(color.AsSpan(), out _));
        Assert.Equal(0, Allocations.Measure(() => CssColor.TryRead(color.AsSpan(), out _)));
    }

    [Theory]
    [InlineData("color(srgb-linear .25 .5 .75)", 0x89bce1)]
    [InlineData("color(display-p3 .43313 .50108 .37950)", 0x6a805d)]
    [InlineData("color(a98-rgb .44091 .49971 .37408)", 0x6a805d)]
    [InlineData("color(prophoto-rgb .36589 .41717 .31333)", 0x6a805d)]
    [InlineData("color(rec2020 .47428 .52316 .41425)", 0x7f9274)]
    [InlineData("color(xyz .2 .3 .4)", 0x00a7a4)]
    [InlineData("color(xyz-d65 .2 .3 .4)", 0x00a7a4)]
    [InlineData("color(xyz-d50 .2 .3 .4)", 0x00a8bd)]
    [InlineData("color(display-p3 100% 0% 0%)", 0xff0000)]
    [InlineData("color-mix(in srgb, color(display-p3 1 0 0), blue)", 0x8b006c)]
    [InlineData("color-mix(in srgb, color(display-p3 none .2 .3), rgb(255 100 200))", 0xff4c8b)]
    [InlineData("color-mix(in srgb, color(xyz-d65 none .2 .3), rgb(255 100 200))", 0xff86ac)]
    [InlineData("color-mix(in srgb, color(srgb-linear none .2 .3), rgb(255 100 200))", 0xff70ae)]
    [InlineData("color-mix(in srgb, color(prophoto-rgb none .2 .3), rgb(255 100 200))", 0xff5795)]
    [InlineData("color-mix(in srgb, color(display-p3 none none none), rgb(none 100 200))", 0x0064c8)]
    public void PredefinedSpaces_MatchBrowserWithinOneChannelValue(string value, int expected) {
        Assert.True(CssColor.TryRead(value.AsSpan(), out RgbaColor ink));
        Assert.InRange(Math.Abs(((ink.Rgb >> 16) & 255) - ((expected >> 16) & 255)), 0, 1);
        Assert.InRange(Math.Abs(((ink.Rgb >> 8) & 255) - ((expected >> 8) & 255)), 0, 1);
        Assert.InRange(Math.Abs((ink.Rgb & 255) - (expected & 255)), 0, 1);
        Assert.Equal(255, ink.Alpha);
    }

    [Fact]
    public void PredefinedSpaceMix_UsesNoWarmAllocations() {
        const string color = "color-mix(in srgb, color(display-p3 .3 .4 .5 / 50%), color(xyz-d50 .2 .3 .4))";
        Assert.True(CssColor.TryRead(color.AsSpan(), out _));
        Assert.Equal(0, Allocations.Measure(() => CssColor.TryRead(color.AsSpan(), out _)));
    }

    [Fact]
    public void Mix_AcceptsFormFeedWhitespaceInRgbOperands() {
        Assert.True(CssColor.TryRead(
            "color-mix(in srgb, rgb(255\f0\f0), blue)", out RgbaColor ink));
        Assert.Equal(0x800080, ink.Rgb);
    }

    [Fact]
    public void Normalization_UsesNoWarmAllocations() {
        const string color = "RGB(255\t0\f0 / 50%)";
        Assert.True(CssColor.TryRead(color, out RgbaColor ink));
        Assert.Equal(0xff0000, ink.Rgb);
        Assert.Equal(128, ink.Alpha);
        Assert.Equal(0, Allocations.Measure(() =>
            CssColor.TryRead(color, out _)));
    }

    [Theory]
    [InlineData("grey", 0x808080)]
    [InlineData("DARKGREY", 0xa9a9a9)]
    [InlineData("dimgrey", 0x696969)]
    [InlineData("lightgrey", 0xd3d3d3)]
    [InlineData("slategrey", 0x708090)]
    [InlineData("darkslategrey", 0x2f4f4f)]
    [InlineData("lightslategrey", 0x778899)]
    public void GreyAliases_AllocateNothing(string color, int expected) {
        Assert.True(CssColor.TryRead(color.AsSpan(), out RgbaColor ink));
        Assert.Equal(expected, ink.Rgb);
        Assert.Equal(0, Allocations.Measure(() => CssColor.TryRead(color.AsSpan(), out _)));
    }

    [Fact]
    public void GreyAliasInsideMix_AllocatesNothing() {
        const string color = "color-mix(in srgb, grey, rgb(255 255 255))";
        Assert.True(CssColor.TryRead(color.AsSpan(), out RgbaColor ink));
        Assert.Equal(0xc0c0c0, ink.Rgb);
        Assert.Equal(0, Allocations.Measure(() => CssColor.TryRead(color.AsSpan(), out _)));
    }

    [Fact]
    public void HwbMix_UsesNoWarmAllocations() {
        const string color = "color-mix(in srgb, hwb(120deg 20% 30% / 50%), color(srgb 0 0 1))";
        Assert.True(CssColor.TryRead(color, out _));
        Assert.Equal(0, Allocations.Measure(() =>
            CssColor.TryRead(color, out _)));
    }

    [Fact]
    public void MissingComponents_UseNoWarmAllocations() {
        const string color = "color-mix(in srgb, color(srgb none .5 0 / none), color(srgb 1 0 1 / .5))";
        Assert.True(CssColor.TryRead(color, out _));
        Assert.Equal(0, Allocations.Measure(() =>
            CssColor.TryRead(color, out _)));
    }

    [Fact]
    public void RgbMissingMix_UsesNoWarmAllocations() {
        const string color = "color-mix(in srgb, rgb(none 0 0 / none), rgb(255 0 255 / .5))";
        Assert.True(CssColor.TryRead(color.AsSpan(), out _));
        Assert.Equal(0, Allocations.Measure(() => CssColor.TryRead(color.AsSpan(), out _)));
    }

    [Fact]
    public void LongNormalization_UsesPooledBuffer() {
        string color = "RGB(255" + new string(' ', 300) + "0 0 / 50%)";
        Assert.True(CssColor.TryRead(color, out RgbaColor ink));
        Assert.Equal(0xff0000, ink.Rgb);
        Assert.Equal(128, ink.Alpha);
        Assert.Equal(0, Allocations.Measure(() =>
            CssColor.TryRead(color, out _)));
    }
}
