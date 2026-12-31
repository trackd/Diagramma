using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Text;

[Collection(SerialAllocations.Name)]
public sealed class LabelFontTests {
    // Expected widths are the advances of Windows' arial.ttf in 1/1000 em.
    [Theory]
    [InlineData("", 0)]
    [InlineData("A", 667)]
    [InlineData("iW", 222 + 944)]
    [InlineData("Start", 667 + 278 + 556 + 333 + 278)]
    [InlineData("é", 556)]
    [InlineData("·", 333)]
    [InlineData("@", 1015)]
    [InlineData("ÿ", 500)]
    [InlineData("→", 1000)]
    [InlineData("Ж", 923)]
    [InlineData("łΩ", 222 + 748)]
    [InlineData("\u0E01", LabelFont.FallbackAdvance)]
    [InlineData("漢字", 2 * LabelFont.WideAdvance)]
    [InlineData("😀", LabelFont.WideAdvance)]
    [InlineData("á", 556)]
    public void Sans_MeasuresArialAdvances(string text, int thousandths) =>
        Assert.Equal(thousandths * 20 / 1000f, new LabelFont { Size = 20 }.Measure(text), 3);

    /// <summary>A character the font has no glyph for is as wide as in 13.0.0: Arimo's mean a–z advance of its weight (<c>other</c> in core/src/text/table.ts).</summary>
    [Theory]
    [InlineData("♥", false, 489)]
    [InlineData("♥", true, 539)]
    [InlineData("├──", false, 3 * 489)]
    [InlineData("├──", true, 3 * 539)]
    public void Sans_MissingGlyph_AdvancesAsInMermaid(string text, bool bold, int thousandths) =>
        Assert.Equal(thousandths * 20 / 1000f, new LabelFont { Size = 20 }.Measure(text, bold), 3);

    [Fact]
    public void Table_CoversLatin1() => Assert.Equal(256, LabelFont.Advances.Length);

    // 13.0.0 measures a soft hyphen as nothing (core/src/text/table.ts isZeroWidth): a git branch named "fea\u00ADture" has the
    // box of "feature" (80.68 px), and Arimo's own advance for it is 0; the table gave it Arial's 333.
    [Fact]
    public void Sans_SoftHyphenAdvancesNothing() {
        var font = new LabelFont { Size = 14 };
        Assert.Equal(0, LabelFont.Advances[0xAD]);
        Assert.Equal(font.Measure("feature"), font.Measure("fea\u00ADture"));
        Assert.Equal(font.Measure("feature", true), font.Measure("fea\u00ADture", true));
    }

    [Fact]
    public void Monospace_MeasuresCells() {
        var font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 10 };
        Assert.Equal(18, font.Measure("abc"), 3);
        Assert.Equal(12, font.Measure("漢"), 3);
        Assert.Equal(LabelFont.MonospaceFamily, font.Family);
    }

    [Fact]
    public void Measuring_AllocatesNothing() {
        var sans = new LabelFont();
        var mono = new LabelFont { Kind = LabelFontKind.Monospace };
        Assert.Equal(0, Allocations.Measure(() => _ = sans.Measure("Plain é 漢字 😀 →") + mono.Measure("Plain é 漢字")));
    }

    [Fact]
    public void Size_IsValidated() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabelFont { Size = 0.5f }.Validate());

    /// <summary>A font that nobody made, as in an array, is the default one.</summary>
    [Fact]
    public void ZeroValue_IsTheDefaultFont() {
        Assert.Equal(new LabelFont(), default);
        Assert.Equal(new LabelFont { Size = 16 }, default);
        Assert.Equal(16, default(LabelFont).Size);
        Assert.Equal(0, new LabelFont { Size = 0 }.Size);
    }

    [Fact]
    public void Kind_IsValidated() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new LabelFont { Kind = (LabelFontKind)5 }.Validate());

    // Mermaid 13's own numbers for its published tables: mermaid/src/opt-in-font-tables.spec.ts (16 px, regular and bold)
    // and mermaid/src/font-tables.spec.ts (Recursive's "Meas" at 10 px).
    [Theory]
    [InlineData(LabelFontKind.Trebuchet, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", false, 291.296)]
    [InlineData(LabelFontKind.Trebuchet, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", true, 311.776)]
    [InlineData(LabelFontKind.Verdana, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", false, 337.472)]
    [InlineData(LabelFontKind.Verdana, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", true, 375.2)]
    [InlineData(LabelFontKind.Recursive, 10, "Meas", false, 25.5)]
    [InlineData(LabelFontKind.Recursive, 10, "Meas", true, 25.5)]
    // Arimo, Mermaid 13's built-in row (core/src/text/metrics.ts FACES.arimo; table.ts takes its bold half for bold text).
    [InlineData(LabelFontKind.Sans, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", false, 293.504)]
    [InlineData(LabelFontKind.Sans, 16, "The quick brown fox: 0123456789 ÀÉÎõü!", true, 310.32)]
    [InlineData(LabelFontKind.Sans, 14, "develop", true, 52.906)]
    public void Tables_MeasureAsMermaid(LabelFontKind kind, float size, string text, bool bold, double width) =>
        Assert.Equal(width, new LabelFont { Kind = kind, Size = size }.Measure(text, bold), 3);

    [Theory]
    [InlineData(LabelFontKind.Trebuchet, 18.576, LabelFont.TrebuchetStack)]
    [InlineData(LabelFontKind.Verdana, 19.44, LabelFont.VerdanaStack)]
    [InlineData(LabelFontKind.Recursive, 19.2, LabelFont.RecursiveStack)]
    [InlineData(LabelFontKind.Sans, 18.4, LabelFont.SansStack)]
    public void Tables_HaveTheirLineAndFamily(LabelFontKind kind, double lineHeight, string family) {
        var font = new LabelFont { Kind = kind };
        Assert.Equal(lineHeight, font.LineHeight, 3);
        Assert.Equal(family, font.Family);
    }

    [Fact]
    public void Families_AreMermaids() {
        Assert.Equal("Arimo, Arial, \"Liberation Sans\", Helvetica, sans-serif", LabelFont.SansFamily);
        Assert.Equal("\"Recursive Variable\", Recursive, Arimo, Arial, \"Liberation Sans\", Helvetica, sans-serif", LabelFont.RecursiveFamily);
    }

    // Past Latin-1 a table face measures as Mermaid's table measurer does: a wide character 1 em, a zero-width one nothing,
    // anything else the face's mean a–z advance.
    [Fact]
    public void Tables_MeasureOtherCharactersByRule() {
        var font = new LabelFont { Kind = LabelFontKind.Verdana, Size = 1000 };
        Assert.Equal(LabelFont.WideAdvance, font.Measure("漢"), 3);
        Assert.Equal(LabelFontTables.VerdanaOtherRegular, font.Measure("Ж"), 3);
        Assert.Equal(LabelFontTables.VerdanaOtherBold, font.Measure("Ж", bold: true), 3);
        Assert.Equal(font.Measure("e"), font.Measure("e\u0301"), 3);
    }

    [Fact]
    public void MeasuringTables_AllocatesNothing() {
        var trebuchet = new LabelFont { Kind = LabelFontKind.Trebuchet };
        var recursive = new LabelFont { Kind = LabelFontKind.Recursive };
        Assert.Equal(0, Allocations.Measure(() => _ = trebuchet.Measure("Plain é 漢字 😀 →", bold: true) + recursive.Measure("Plain é 漢字")));
    }

    /// <summary>
    /// A browser draws nothing for U+2028 and U+2029, which Mermaid 13 keeps in a label's text, so they advance nothing in every
    /// face: a box is as wide as the text it holds and a label measured to its middle is drawn there.
    /// </summary>
    [Theory]
    [InlineData(LabelFontKind.Sans)]
    [InlineData(LabelFontKind.Monospace)]
    [InlineData(LabelFontKind.Trebuchet)]
    [InlineData(LabelFontKind.Verdana)]
    [InlineData(LabelFontKind.Recursive)]
    public void Measure_LineAndParagraphSeparatorsAdvanceNothing(LabelFontKind kind) {
        var font = new LabelFont { Kind = kind };
        foreach (bool bold in (bool[])[false, true]) {
            Assert.Equal(font.Measure("abcd", bold), font.Measure("ab\u2028cd", bold));
            Assert.Equal(font.Measure("ab漢cd", bold), font.Measure("\u2029ab\u2028漢\u2029cd\u2028", bold));
            Assert.Equal(0, font.Measure("\u2028\u2029", bold));
        }
    }

    [Fact]
    public void Layout_LineSeparatorWidensNoBox() {
        static string ViewBox(string source) {
            string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
            int at = svg.IndexOf("viewBox=\"", StringComparison.Ordinal);
            return svg[at..svg.IndexOf('"', at + 9)];
        }
        Assert.Equal(ViewBox("treeView-beta\n  abcd"), ViewBox("treeView-beta\n  ab\u2028cd"));
        Assert.Equal(ViewBox("treeView-beta\n  abcd"), ViewBox("treeView-beta\n  ab\u2029cd"));
    }
}
