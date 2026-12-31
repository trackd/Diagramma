namespace Diagramma.Tests.Rendering;

public class RgbaColorTests {
    [Theory]
    [InlineData("#E8F5E9", 0xE8F5E9, 255)]
    [InlineData("#e8f5e980", 0xE8F5E9, 128)]
    [InlineData("#f80", 0xFF8800, 255)]
    [InlineData("#f808", 0xFF8800, 0x88)]
    [InlineData("SteelBlue", 0x4682B4, 255)]
    [InlineData("transparent", 0, 0)]
    public void Parse_ReadsHexadecimalAndNames(string text, int rgb, byte alpha) {
        Assert.Equal(new RgbaColor(rgb, alpha), RgbaColor.Parse(text));
        Assert.True(RgbaColor.TryParse(text, out RgbaColor color));
        Assert.Equal(new RgbaColor(rgb, alpha), color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#")]
    [InlineData("#12345")]
    [InlineData("#gggggg")]
    [InlineData("E8F5E9")]
    [InlineData("bluish")]
    public void Parse_RefusesOtherTexts(string text) {
        Assert.False(RgbaColor.TryParse(text, out RgbaColor color));
        Assert.Equal(RgbaColor.Transparent, color);
        Assert.Contains($"'{text}' is not a color", Assert.Throws<FormatException>(() => RgbaColor.Parse(text)).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0xE8F5E9, 255, "#E8F5E9")]
    [InlineData(0x00000A, 128, "#00000A80")]
    public void ToString_IsWhatParseReads(int rgb, byte alpha, string text) {
        var color = new RgbaColor(rgb, alpha);
        Assert.Equal(text, color.ToString());
        Assert.Equal(color, RgbaColor.Parse(text));
    }

    [Fact]
    public void FromRgb_IsOpaque() => Assert.Equal(0xE8F5E9, RgbaColor.FromRgb(0xE8, 0xF5, 0xE9));

    [Fact]
    public void Themes_WithTheSameColors_AreEqual() {
        DiagramTheme one = DiagramTheme.Default with { Pie = [0x112233, 0x445566] }, two = DiagramTheme.Default with { Pie = [0x112233, 0x445566] };
        Assert.Equal(one, two);
        Assert.Equal(one.GetHashCode(), two.GetHashCode());
        Assert.NotEqual(one, DiagramTheme.Default with { Pie = [0x112233, 0x445567] });
    }
}
