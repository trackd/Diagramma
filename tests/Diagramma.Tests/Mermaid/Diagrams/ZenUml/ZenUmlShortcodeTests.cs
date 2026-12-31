using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed partial class ZenUmlShortcodeTests {
    [Fact]
    public void Normalization_AllocatesOnlyTheRequestedResult() {
        const string source = "zenuml\nloop [clock] \"Read orders\" {Api.[check]read()}";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            string expected = statement.Kind == ZenUmlStatementKind.Fragment ? "[clock] Read orders" : "[check]read";
            string value = string.Empty;
            long baseline = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
            long actual = Allocations.Measure(() => value = statement.Kind == ZenUmlStatementKind.Fragment
                ? statement.GetLabelText() : statement.GetMethodText(), warmup: 256);
            Assert.Equal(baseline, actual);
            Assert.Equal(expected, value);
        }
    }

    [Theory]
    [InlineData("[r] Api\nApi.x()", 7)]
    [InlineData("Api.[r]x()", 6)]
    [InlineData("loop [r] Read {Api.x()}", 8)]
    [InlineData("group [r] X {Api}\nApi.x()", 5)]
    public void PresentationBudget_IncludesThePrefix(string body, int length) {
        using var parser = new MermaidParserContext();
        string source = "zenuml\n" + body;
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length }));
        document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length - 1 }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.TextTooLong);
    }

    [Theory]
    [InlineData("[r\u0001] Api\nApi.x()")]
    [InlineData("Api.[r\u0001]x()")]
    [InlineData("loop [r\u0001] Read {Api.x()}")]
    [InlineData("group [r\u0001] X {Api}\nApi.x()")]
    public void Presentation_ValidatesPrefixTextBeforeRendering(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Fact]
    public void Prefixes_PreserveIdentityFirstMetadataAndRawSpans() {
        const string source = "zenuml\n[rocket] Api.read()\n[star] Api as \"Public API\"\nApi.[check]read()";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int canonical = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            Assert.Equal("Api", participant.GetNameText());
            Assert.Equal("Public API", participant.GetLabelText());
            Assert.Equal("rocket", participant.Shortcode.ToString());
            Assert.Equal(new SourceSpan(7, 8), participant.ShortcodeSpan);
            if (participant.IsCanonical)
                canonical++;
        }
        Assert.Equal(1, canonical);
        int methods = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            Assert.Equal("read", document.Text(statement.MethodSpan).ToString());
            if (statement.GetMethodText() == "[check]read")
                methods++;
        }
        Assert.Equal(1, methods);
        Assert.True(document.SourceText.SequenceEqual(source));
    }

    [Theory]
    [InlineData("[unknown_name] Api\nApi.read()", false)]
    [InlineData("[rocket]\tApi\nApi.read()", false)]
    [InlineData("[rocket] \"Public API\"\n\"Public API\".read()", false)]
    [InlineData("[] Api\nEnd.read()", true)]
    [InlineData("[rocket\nEnd.read()", true)]
    [InlineData("[rocket] [star] Api\nEnd.read()", true)]
    [InlineData("[rocket] 123\nEnd.read()", true)]
    [InlineData("ref([rocket] Api)\nEnd.read()", true)]
    public void PrefixGrammar_UsesLexicalBoundaries(string body, bool errors) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\r\n" + body, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        foreach (Diagnostic diagnostic in document.Diagnostics)
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, document.SourceText.Length);
    }

    [Fact]
    public void QuotedTextAndComments_DoNotBecomeParticipantMetadata() {
        const string source = "zenuml\n// [rocket] Api\n\"[star] Api\"\nApi.read(\"[rocket] value\")";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>())
            Assert.True(participant.ShortcodeSpan.IsEmpty);
    }

    [Fact]
    public void Text_DrawsShortcodesInStereotypesButNotInReferences() {
        string text = MermaidDiagram.ToText("zenuml\n<<[rocket]>> A\nA->B: [check] x\nref(\"[star] R\", A, B)");
        Assert.Contains("<<🚀>>", text, StringComparison.Ordinal);
        Assert.Contains("✅ x", text, StringComparison.Ordinal);
        Assert.Contains("[star] R", text, StringComparison.Ordinal);
    }

    private const string EveryLabel = "zenuml\ntitle T [rocket] x\n[star] Api\n[nosuch] Web\ngroup Public [rocket] Backend {Db}\n// note [rocket] here\nApi.[fire]call([bug] x)\n"
        + "Api->Db: e[x] y [nope] [red] [x, nope] [:custom:]\n== part [rocket] ==\nif([zap] ok) {\n  return [check] done\n}\nref(\"[rocket] R\", Api)";

    private static string Drawn(PixelScene scene) {
        string svg = new ImageRenderer().RenderSvg(scene);
        return WebUtility.HtmlDecode(Tags().Replace(svg, "|"));
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    /// <summary>Every label but a comment and a reference's title, as Mermaid 13's SVG has them; what only looks like a shortcode stays.</summary>
    [Fact]
    public void Svg_DrawsShortcodesAsEmoji() {
        string drawn = Drawn(MermaidDiagram.Arrange(EveryLabel));
        foreach (string label in (string[])["|T 🚀 x|", "|⭐ Api|", "|nosuch Web|", "|note [rocket] here|", "|🔥call(🐛 x)|", "|e❌ y [nope] [red] ❌ custom|", "|part 🚀|", "|⚡ ok|", "|✅ done|", "|[rocket] R|"])
            Assert.Contains(label, drawn, StringComparison.Ordinal);
        Assert.Contains("Public 🚀", drawn, StringComparison.Ordinal);
    }

    /// <summary>The labels that Mermaid 13's SVG has.</summary>
    [Fact]
    public void Svg_HasMermaidsLabels() {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ZenUml", "shortcode-labels.json")));
        foreach (JsonElement entry in fixture.RootElement.GetProperty("cases").EnumerateArray()) {
            string svg = new ImageRenderer().RenderSvg(MermaidDiagram.Arrange(entry.GetProperty("source").GetString()!));
            // An SVG here has a name after its emoji in one text, and two texts for a label of two lines; the numbers have tests of their own.
            string drawn = string.Join(' ', Texts().Matches(svg).Select(match => WebUtility.HtmlDecode(Tags().Replace(match.Groups[1].Value, ""))));
            foreach (string label in entry.GetProperty("labels").EnumerateArray().Select(label => label.GetString()!).Where(label => !char.IsAsciiDigit(label[0])))
                Assert.Contains(string.Join(' ', label.Split(' ', StringSplitOptions.RemoveEmptyEntries)), string.Join(' ', drawn.Split(' ', StringSplitOptions.RemoveEmptyEntries)), StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("<text[^>]*>(.*?)</text>", RegexOptions.Singleline)]
    private static partial Regex Texts();

    /// <summary>The built-in font has no emoji: a picture keeps the word, which an empty box would lose.</summary>
    [Fact]
    public void Picture_KeepsTheWordItsFontHasNoEmojiFor() {
        string drawn = Drawn(MermaidDiagram.Arrange(EveryLabel, new PixelLayoutOptions { ForPicture = true }));
        foreach (string label in (string[])["|T [rocket] x|", "|[star] Api|", "|nosuch Web|", "|[fire]call([bug] x)|", "|e[x] y [nope] [red] [x, nope] custom|", "|part [rocket]|", "|[zap] ok|", "|[check] done|"])
            Assert.Contains(label, drawn, StringComparison.Ordinal);
        const string source = "zenuml\nA->B: [rocket] go";
        byte[] word = new ImageRenderer().RenderPng(MermaidDiagram.Arrange(source, new PixelLayoutOptions { ForPicture = true }));
        Assert.Equal(word, MermaidDiagram.ToPng(source));
        Assert.NotEqual(word, new ImageRenderer().RenderPng(MermaidDiagram.Arrange(source)));
        Assert.Equal(word, MermaidDiagram.ZenUml().Raw("A->B: [rocket] go").ToPng());
    }

    [Theory]
    [InlineData(true, "🚀 go|✨ [fire]")]
    [InlineData(false, "[rocket] go|[sparkles] [fire]")]
    public void Picture_AsksAHostFont(bool emoji, string expected) {
        var face = new EmojiFace(emoji);
        _ = MermaidDiagram.ToPng("zenuml\nA->B: [rocket] go\nB->A: [sparkles] [fire]", layout: new PixelLayoutOptions { Font = new LabelFont { Face = face } });
        foreach (string label in expected.Split('|'))
            Assert.Contains(label, face.Drawn);
    }

    /// <summary>An emoji that the author typed is drawn as in any diagram, whatever the font has.</summary>
    [Fact]
    public void Picture_LeavesATypedEmoji() =>
        Assert.Contains("|🚀 go|", Drawn(MermaidDiagram.Arrange("zenuml\nA->B: 🚀 go", new PixelLayoutOptions { ForPicture = true })), StringComparison.Ordinal);

    /// <summary>Has every emoji but the fire, or none.</summary>
    private sealed class EmojiFace(bool emoji) : ILabelFontFace {
        internal readonly List<string> Drawn = [];
        public string Family => "Emoji test";
        public bool HasGlyph(ReadOnlySpan<char> text) => emoji && !text.SequenceEqual("🔥");
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size / 2;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) => new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => Drawn.Add(label.Value);
    }

    [Fact]
    public void PrefixParsing_ReusesPooledStorage() {
        const string source = "zenuml\n@Actor [person] Client\ngroup [rocket] Backend {Api}\nClient.[check]read(){loop [clock] \"Read orders\" {Api.read()}}";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Shortcode parsing failed.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
