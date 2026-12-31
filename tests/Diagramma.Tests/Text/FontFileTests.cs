using Diagramma.Text.Fonts;

namespace Diagramma.Tests.Text;

[Collection(SerialAllocations.Name)]
public sealed class FontFileTests {
    private const int Width = 48, Height = 32;

    public static TheoryData<string> Kinds => ["glyf", "cff", "cff parts", "collection"];

    private static byte[] Data(string kind) => kind switch {
        "cff" => TestFont.Compact(),
        "cff parts" => TestFont.Compact(parts: true),
        "collection" => TestFont.Collection(TestFont.Compact("Other"), TestFont.TrueType()),
        _ => TestFont.TrueType(),
    };

    private static FontFile Font(string kind) => new(Data(kind), kind == "collection" ? 1 : 0);

    /// <summary>A text drawn at 20 pixels, from the left edge, with its baseline at 20: where it has ink, and how much.</summary>
    private static (int Left, int Top, int Right, int Bottom, int Ink) Draw(ILabelFontFace font, string text, LabelDecoration decoration = default) {
        byte[] coverage = new byte[Width * Height];
        float width = font.Measure(text, 20, decoration);
        font.Rasterize(new GeometryLabel {
            X = 0,
            Y = 14,
            Anchor = GeometryAnchor.Start,
            Width = width,
            FontSize = 20,
            LineHeight = 20,
            Value = text,
            Decoration = decoration,
            Color = new(0),
            FontFamily = font.Family,
            FontFace = font,
        }, coverage, Width, Height);
        (int left, int top, int right, int bottom, int ink) = (Width, Height, 0, 0, 0);
        for (int i = 0; i < coverage.Length; i++) {
            ink += coverage[i];
            if (coverage[i] > 127)
                (left, top, right, bottom) = (Math.Min(left, i % Width), Math.Min(top, i / Width), Math.Max(right, (i % Width) + 1), Math.Max(bottom, (i / Width) + 1));
        }
        return (left, top, right, bottom, ink / 255);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void DrawsTheLettersOfTheFile(string kind) {
        FontFile font = Font(kind);
        Assert.Equal(10, font.Measure("A", 20, default));
        Assert.Equal(20, font.Measure("你", 20, default));
        Assert.Equal((0, 4, 10, 20, 160), Draw(font, "A"));
        Assert.Equal((0, 12, 5, 20, 40), Draw(font, "B"));
        Assert.Equal((0, 4, 40, 20, 640), Draw(font, "你😀"));
        Assert.True(font.HasGlyph("A你"));
    }

    [Fact]
    public void ReadsTheSmallerTableOfCharactersToo() {
        FontFile font = new(TestFont.TrueType(mono: true));
        Assert.Equal((0, 4, 30, 20, 480), Draw(font, "x你"));
        Assert.Contains("monospace", font.Family, StringComparison.Ordinal);
    }

    [Fact]
    public void ALetterThatTheFontLacks_ComesFromTheFallback_ThenFromTheBuiltInFont() {
        FontFile font = new(TestFont.TrueType());
        // 'g' is not in the test font: the built-in one draws it, which reaches under the baseline.
        Assert.True(Draw(font, "g").Bottom > 21);
        Assert.Equal(new LabelFont { Size = 20 }.Measure("g"), font.Measure("g", 20, default), 3);
        Assert.False(font.HasGlyph("水"));

        var chinese = new FontFile(TestFont.TrueType("Second"));
        var latin = new FontFile(Without(TestFont.TrueType(mono: true), 0x4F60)) { Fallback = chinese };
        Assert.Equal((0, 4, 20, 20, 320), Draw(latin, "你"));
        Assert.True(latin.HasGlyph("你"));
    }

    // The character in the small table of characters becomes another.
    private static byte[] Without(byte[] font, int character) {
        for (int i = 0; i + 1 < font.Length; i++) {
            if (font[i] == character >> 8 && font[i + 1] == (byte)character)
                font[i + 1]++;
        }
        return font;
    }

    [Fact]
    public void BoldAndItalicText_HasItsOwnFont_OrIsMadeFromThisOne() {
        FontFile plain = new(TestFont.TrueType());
        Assert.True(Draw(plain, "A", LabelDecoration.Bold).Ink > 160);
        (int left, int top, int right, int bottom, _) = Draw(plain, "A", LabelDecoration.Italic);
        Assert.True(right > 11, "slanted to the right");
        Assert.Equal((4, 20), (top, bottom));
        Assert.InRange(left, 0, 2);

        FontFile narrow = new(TestFont.TrueType("Narrow", block: 200)), tiny = new(TestFont.TrueType("Tiny", block: 100));
        FontFile family = new(TestFont.TrueType()) { Bold = narrow, Italic = tiny };
        Assert.Equal((0, 4, 4, 20, 64), Draw(family, "A", LabelDecoration.Bold));
        Assert.Equal((0, 4, 2, 20, 32), Draw(family, "A", LabelDecoration.Italic));
        Assert.Equal((0, 4, 10, 20, 160), Draw(new FontFile(TestFont.TrueType()) { BoldItalic = plain }, "A", LabelDecoration.Bold | LabelDecoration.Italic));
    }

    [Fact]
    public void AFileThatIsNoFont_IsRefusedWithTheReason() {
        Assert.Contains("WOFF", Assert.Throws<InvalidDataException>(static () => new FontFile("wOF2 and more"u8.ToArray())).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(static () => new FontFile("Hello"u8.ToArray()));
        Assert.Throws<InvalidDataException>(static () => new FontFile(Array.Empty<byte>()));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new FontFile(TestFont.TrueType(), 1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new FontFile(Data("collection"), 2));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new FontFile(Data("collection"), -1));
        Assert.Throws<FileNotFoundException>(static () => new FontFile("no such font.ttf"));
    }

    [Fact]
    public void FindsAnInstalledFamily_WithItsStyles() {
        string folder = Directory.CreateTempSubdirectory("fonts").FullName;
        try {
            Directory.CreateDirectory(Path.Combine(folder, "more", "deep"));
            void Save(string name, byte[] font) {
                File.WriteAllBytes(Path.Combine(folder, name), font);
            }

            Save("a.ttf", TestFont.TrueType("Mine", block: 100, weight: 300));
            Save("b.ttf", TestFont.TrueType("Mine", block: 500));
            Save("more/c.TTF", TestFont.TrueType("Mine", block: 200, weight: 700));
            Save("more/deep/d.ttc", TestFont.Collection(TestFont.TrueType("Other", block: 400), TestFont.TrueType("Mine", block: 300, italic: true)));
            Save("e.otf", TestFont.Compact("Compact One"));
            Save("broken.ttf", [0, 1, 0, 0, 255, 255, 1]);
            Save("empty.ttc", []);
            Save("notes.txt", TestFont.TrueType("In no font file"));

            FontFile font = SystemFonts.Find("mine", [folder, Path.Combine(folder, "missing")])!;
            Assert.Equal((0, 4, 10, 20, 160), Draw(font, "A"));
            Assert.Equal((0, 4, 4, 20, 64), Draw(font, "A", LabelDecoration.Bold));
            Assert.Equal((0, 4, 6, 20, 96), Draw(font, "A", LabelDecoration.Italic));
            Assert.Null(font.BoldItalic);
            // All styles in one file and without an OS/2 table, as Courier of macOS.
            Save("old.ttc", TestFont.Collection(TestFont.TrueType("Old", block: 300, weight: 700, old: true), TestFont.TrueType("Old", block: 200, italic: true, old: true), TestFont.TrueType("Old", old: true)));
            FontFile old = SystemFonts.Find("Old", [folder])!;
            Assert.Equal(Draw(font, "A"), Draw(old, "A"));
            Assert.NotEqual(Draw(old, "A"), Draw(old, "A", LabelDecoration.Bold));
            Assert.NotEqual(Draw(old, "A"), Draw(old, "A", LabelDecoration.Italic));
            Assert.NotNull(old.Bold);
            Assert.NotNull(old.Italic);
            Assert.Null(old.BoldItalic);
            Assert.StartsWith("\"Compact One\"", SystemFonts.Find("Compact One", [folder])!.Family, StringComparison.Ordinal);
            Assert.Null(SystemFonts.Find("In no font file", [folder]));
            Assert.Null(SystemFonts.Find("", [folder]));
        }
        finally {
            Directory.Delete(folder, true);
        }
        Assert.Null(FontFile.FromSystem("No such font 1", "No such font 2"));
        Assert.Null(FontFile.FromSystem());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ABrokenFile_IsRefusedOrDrawn_ButNeverFails(string kind) {
        byte[] good = Data(kind);
        var random = new Random(1);
        for (int round = 0; round < 4000; round++) {
            byte[] bad = round % 4 == 0 ? good[..random.Next(good.Length)] : [.. good];
            for (int i = 0, changes = 1 + random.Next(8); i < changes && bad.Length > 0; i++)
                bad[random.Next(bad.Length)] = (byte)random.Next(256);
            FontFile font;
            try {
                font = new FontFile(bad, kind == "collection" ? 1 : 0);
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException) {
                continue;
            }
            Assert.True(float.IsFinite(font.Measure("AB你😀g", 20, default)));
            Draw(font, "AB你😀g", LabelDecoration.Bold | LabelDecoration.Italic);
            font.HasGlyph("你");
        }
    }

    public static TheoryData<string> Types => [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd").Select(static path => Path.GetFileName(path))];

    [Theory]
    [MemberData(nameof(Types))]
    public void AsResolver_ItIsTheFontOfEveryDiagram(string file) {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison", file));
        var options = new PixelLayoutOptions { FontResolver = new FontFile(TestFont.TrueType()), IncludeSource = false };
        string svg = MermaidDiagram.ToSvg(source, layout: options);
        if (svg.Contains("<text", StringComparison.Ordinal))
            Assert.Contains("Test Sans", svg, StringComparison.Ordinal);
        string redux = MermaidDiagram.ToSvg(source, layout: options with { DefaultTheme = DiagramTheme.Default });
        Assert.DoesNotContain("Recursive", redux, StringComparison.Ordinal);
    }

    [Fact]
    public void AStyleThatNamesAFont_KeepsTheFile_UnlessItIsMonospace() {
        var options = new PixelLayoutOptions { FontResolver = new FontFile(TestFont.TrueType()), IncludeSource = false };
        string Style(string family) {
            return MermaidDiagram.ToSvg("flowchart LR\nA\nstyle A font-family:" + family, layout: options);
        }

        Assert.Contains("Test Sans", Style("Arial"), StringComparison.Ordinal);
        Assert.DoesNotContain("Test Sans", Style("monospace"), StringComparison.Ordinal);
    }

    [Fact]
    public void DrawsInAPng_WithoutAllocatingMoreThanTheBuiltInFont() {
        var font = new FontFile(TestFont.Compact());
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA[AB你] --> B[**xx** *A* g]", new PixelLayoutOptions { FontResolver = font });
        PixelScene plain = MermaidDiagram.Arrange("flowchart LR\nA[AB你] --> B[**xx** *A* g]");
        var renderer = new ImageRenderer();
        var output = new System.Buffers.ArrayBufferWriter<byte>(1 << 20);
        void Render(PixelScene which) {
            output.ResetWrittenCount();
            renderer.WritePng(which, output);
        }
        Render(plain);
        byte[] builtIn = output.WrittenSpan.ToArray();
        Render(scene);
        Assert.False(output.WrittenSpan.SequenceEqual(builtIn));
        Assert.Equal(Allocations.Measure(() => Render(plain)), Allocations.Measure(() => Render(scene)));
    }
}
