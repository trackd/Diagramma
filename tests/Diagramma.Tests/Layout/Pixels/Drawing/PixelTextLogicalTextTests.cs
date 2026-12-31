namespace Diagramma.Tests.Layout.Pixels.Drawing;

[Collection(SerialAllocations.Name)]
public sealed class PixelTextLogicalTextTests {
    [Theory]
    [InlineData("Alpha", "Alpha")]
    [InlineData("Alpha\nBeta", "Alpha Beta")]
    [InlineData("Alpha\n\nBeta", "Alpha  Beta")]
    [InlineData("\nAlpha\n", " Alpha ")]
    [InlineData("", "")]
    public void LogicalText_PreservesAuthoredEmptyLinesAsSeparators(string source, string expected) {
        var text = new PixelText(source.AsMemory(), new LabelFont { Size = 16 }, float.PositiveInfinity, false);
        Assert.Equal(expected, text.Whole);
    }

    [Theory]
    [InlineData("https://a.example/averylongfoldername/b?c=d&e=f")]
    [InlineData("Averyveryverylongword and the next one")]
    public void WordBrokenOverLines_IsOneWord(string source) {
        var text = new PixelText(source.AsMemory(), new LabelFont { Size = 16 }, 60, false);
        Assert.True(text.Lines.Count > 1);
        Assert.Equal(source, text.Whole);
    }

    [Fact]
    public void ScriptRun_KeepsEveryLineOneLineTall() {
        // Mermaid 13 core text measuredBox: height = lines × lineHeight; a <sub> or <sup> run is only shifted.
        var font = new LabelFont { Size = 16 };
        static PixelTextLine Line(params PixelTextRun[] runs) {
            return new([.. runs]);
        }

        var scripted = new PixelText([Line(new PixelTextRun("H"), new PixelTextRun("2", Script: PixelTextScript.Subscript), new PixelTextRun("O")), Line(new PixelTextRun("water"))],
            font, float.PositiveInfinity, false, 16 * 1.15f);
        var plain = new PixelText([Line(new PixelTextRun("HO")), Line(new PixelTextRun("water"))], font, float.PositiveInfinity, false, 16 * 1.15f);
        Assert.Equal(plain.Size.Y, scripted.Size.Y);
        Assert.Equal(2 * 16 * 1.15f, scripted.Size.Y, 0.01f);
    }

    [Fact]
    public void SingleMeasuredLine_ReusesItsOwnedTextWithoutAllocating() {
        var text = new PixelText("Preserve this label".AsMemory(), new LabelFont { Size = 16 }, float.PositiveInfinity, false);
        string? value = null;
        Assert.Same(text.Lines[0].Text, text.Whole);
        Assert.Equal(0, Allocations.Measure(() => value = text.Whole, warmup: 256));
        GC.KeepAlive(value);
    }

    [Fact]
    public void MultipleMeasuredLines_AllocateOnlyTheirJoinedResult() {
        var text = new PixelText("Alpha\nBeta\nGamma".AsMemory(), new LabelFont { Size = 16 }, float.PositiveInfinity, false);
        string? value = null;
        long baseline = Allocations.Measure(() => value = new string('x', 16), warmup: 256);
        long actual = Allocations.Measure(() => value = text.Whole, warmup: 256);
        Assert.Equal("Alpha Beta Gamma", value);
        Assert.Equal(baseline, actual);
        GC.KeepAlive(value);
    }

    [Fact]
    public void EmptyRichText_ReturnsTheSharedEmptyString() {
        var text = new PixelText(Array.Empty<PixelTextLine>(), new LabelFont { Size = 16 }, float.PositiveInfinity, false);
        string? value = null;
        Assert.Same(string.Empty, text.Whole);
        Assert.Equal(0, Allocations.Measure(() => value = text.Whole, warmup: 256));
        GC.KeepAlive(value);
    }

    /// <summary>A chart's label breaks where Mermaid 13's do: after <c>?</c>, after a hyphen and between two Chinese characters, but not before what closes.</summary>
    [Theory]
    [InlineData("https//a.example/b?c=d&e=f", "https//a.example/b?|c=d&e=f")]
    [InlineData("payment-provider-callback", "payment-provider-|callback")]
    [InlineData("宽字符標籤宽字符標籤宽字符標籤", "宽字符標籤宽字符標|籤宽字符標籤")]
    [InlineData("宽字符標籤宽字符標。籤宽字", "宽字符標籤宽字符|標。籤宽字")]
    [InlineData("averylongwordwithoutabreak", "averylongwordwithoutabreak")]
    public void Wrap_BreaksInsideWordsAsMermaid13(string text, string lines) {
        var block = new PixelText(text.AsMemory(), new LabelFont { Size = 16 }, 150, false);
        Assert.Equal(lines, string.Join('|', block.Lines.ToArray().Select(static line => line.Text)));
    }
}
