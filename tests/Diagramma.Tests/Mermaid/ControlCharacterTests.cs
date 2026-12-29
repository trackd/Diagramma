using Diagramma.Layout;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Generation;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// No control character of a source reaches what a program prints, whatever the profile: a terminal obeys ESC, U+009B and the others.
/// Every type (<c>Fixtures/Comparison</c> has them all) gets each one written in each way a source can write it, and everything that
/// comes out is read: text, images for terminals, accessible titles and descriptions, diagnostics, code frames and exceptions.
/// </summary>
public sealed class ControlCharacterTests {
    private const string Marker = "Zq";

    private static readonly string[] s_files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd").Order(StringComparer.Ordinal).ToArray();

    private static readonly string[] s_written = [
        "\x1b", "\u009b", "\a", "\b", "\x7f", "\r", "\0", "&#27;", "&#x1b;", "&#155;", "&#x9b;", "&#127;", "&#7;", "&#13;", "&#27", "#27;", "#155;", "#x1b;",
        "&amp;#27;", "\\e", "\\x1b", "\\u001b", "\\u009b", "\\U0000001b", "\\33",
    ];

    public static TheoryData<int> Ways() => [.. Enumerable.Range(0, s_written.Length)];

    private static bool IsControl(char c) => c is < ' ' and not '\n' or >= '\x7f' and <= '\x9f';

    private static bool IsHidden(char c) => IsControl(c) || c is '\u2028' or '\u2029' or '\u061c' or '\u200b' or '\u200e' or '\u200f' or >= '\u202a' and <= '\u202e'
        or >= '\u2060' and <= '\u2069' and not '\u2065' or '\ufeff';

    private static void Clean(string where, string? text, bool message = false) {
        int at = text is null ? -1 : text.AsSpan().IndexOfAny(message ? s_hidden : s_controls);
        Assert.True(at < 0, at < 0 ? "" : $"{where} has U+{(int)text![at]:X4} at {at}");
    }

    private static readonly System.Buffers.SearchValues<char> s_controls = Set(IsControl), s_hidden = Set(IsHidden);

    private static System.Buffers.SearchValues<char> Set(Func<char, bool> has) =>
        System.Buffers.SearchValues.Create([.. Enumerable.Range(0, 0x10000).Select(static c => (char)c).Where(has)]);

    /// <summary>An image is escape sequences; the text of a label, with or without a control character before it, is not in one.</summary>
    private static void CleanImage(string where, string image) {
        for (int at = -1; (at = image.IndexOf(Marker, at + 1, StringComparison.Ordinal)) >= 0;)
            Assert.False(at > 0 && IsControl(image[at - 1]), where);
    }

    /// <summary><paramref name="source"/> with the character and the marker inside a word, and every fourth time inside two.</summary>
    private static string Insert(string source, string written, Random random, bool twice) {
        for (int times = twice ? 2 : 1; times > 0; times--) {
            int at = random.Next(1, source.Length);
            while (at < source.Length && !(char.IsAsciiLetterOrDigit(source[at - 1]) && char.IsAsciiLetterOrDigit(source[at])))
                at++;
            source = source.Insert(at, written + Marker);
        }
        return source;
    }

    private static int Check(string name, string source, bool images) {
        int drawn = 0;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        if (MermaidDiagram.ArrangeText(document) is { } cells) {
            string text = cells.ToText(CellCharset.Unicode);
            drawn = text.Contains(Marker, StringComparison.Ordinal) ? 1 : 0;
            Clean(name + " text", text);
            Clean(name + " ASCII", cells.ToText(CellCharset.Ascii));
            Clean(name + " title", cells.AccessibleTitle);
            Clean(name + " description", cells.AccessibleDescription);
            if (images && cells is { Width: > 0, Height: > 0 })
                foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
                    CleanImage($"{name} cells {protocol}", new ImageRenderer().RenderToString(cells, new ImageOptions { Protocol = protocol }));
        }
        ReadDiagnostics(name, source, document);

        document = context.Parse(source);
        if (MermaidDiagram.Arrange(document, new PixelLayoutOptions { Now = new DateTime(2026, 1, 7) }) is { } scene) {
            Clean(name + " pixel title", scene.AccessibleTitle);
            Clean(name + " pixel description", scene.AccessibleDescription);
            _ = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            if (images)
                foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
                    CleanImage($"{name} pixels {protocol}", new ImageRenderer().RenderToString(scene, new ImageOptions { Protocol = protocol }));
        }
        ReadDiagnostics(name, source, document);
        try {
            _ = MermaidDiagram.ArrangeText(source);
        }
        catch (MermaidException exception) {
            Clean(name + " exception", exception.Message, message: true);
            Clean(name + " short message", exception.ShortMessage, message: true);
        }
        return drawn;
    }

    private static void ReadDiagnostics(string name, string source, MermaidDocument document) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            Clean($"{name} {diagnostic.Code}", diagnostic.Message, message: true);
            Clean($"{name} {diagnostic.Code} ToString", diagnostic.ToString(), message: true);
            Clean($"{name} {diagnostic.Code} frame", DiagnosticFormatter.Format(source, diagnostic), message: true);
            foreach (DiagnosticRelatedInformation related in diagnostic.Related.Span)
                Clean($"{name} {diagnostic.Code} related", related.Message, message: true);
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void EveryType_PrintsNoControlCharacter(int way) {
        var random = new Random(way);
        int drawn = 0;
        for (int i = 0; i < s_files.Length; i++) {
            string source = Insert(File.ReadAllText(s_files[i]), s_written[way], random, twice: (i + way) % 4 == 3);
            // Images cost the most, so each file is drawn as one for one way of writing.
            drawn += Check($"{Path.GetFileName(s_files[i])} way {way}", source, images: i % s_written.Length == way);
        }
        // A raw one is refused in most places; one written as an entity or an escape is part of a label that is drawn.
        if (way >= Array.IndexOf(s_written, "&#27;"))
            Assert.True(drawn > 20, $"Only {drawn} drawings show the place.");
    }

    /// <summary>The places where a value is decoded before it is shown or quoted.</summary>
    [Theory]
    [InlineData("---\ntitle: \"a\\e[31mZq\"\n---\nflowchart LR\nA")]
    [InlineData("---\ntitle: \"a\\x9b31mZq\"\n---\nsequenceDiagram\nA->>B: x")]
    [InlineData("---\ntitle: a\n\"b\\u001bZq\": c\nconfig:\n  \"d\\nZq\": 1\n---\nflowchart LR\nA")]
    [InlineData("%%{init: {\"th\\u001bZq\": 1, \"flow\\u009bchart\": {\"a\\nb\": 2}}}%%\nflowchart LR\nA")]
    [InlineData("%%{init: {\"th\\u202eZq\\u2028\": 1}}%%\nflowchart LR\nA")]
    [InlineData("flowchart LR\naccTitle: a&#155;Zq\naccDescr {\n b\rc&#27;\n d\n}\nA")]
    [InlineData("eventmodeling\naccTitle: a&#155;Zq&#127;\naccDescr: b&#155;\ntf 01 evt A")]
    [InlineData("info\naccTitle: a\rZq\naccDescr: b\u009bZq")]
    [InlineData("json\n{\"a\\u001b[31mZq\": \"b\\u009bZq\\n\"}")]
    [InlineData("yaml\n\"a\\eZq\": \"b\\x9bZq\"")]
    [InlineData("flow\u001b]0;Zq\achart LR\nA")]
    public void DecodedValue_PrintsNoControlCharacter(string source) => Check(source, source, images: true);

    [Theory]
    [InlineData("json\n{\"a\\u009b\": \"b\\u0085\"}")]
    [InlineData("yaml\n\"a\\x9b\": \"b\\x85\"")]
    public void DataInText_ShowsItsControlCharactersEscaped(string source) {
        string text = MermaidDiagram.ToText(source);
        Assert.Contains("a\\u009b", text, StringComparison.Ordinal);
        Assert.Contains("b\\u0085", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Builders_PrintNoControlCharacter() {
        foreach (string character in (string[])["\x1b", "\u009b", "\a", "\x7f", "\r", "\u0085"])
            foreach ((string place, MermaidBuilder builder) in LiteralTextTests.Places($"a{character}{Marker}b")) {
                string name = $"{place} U+{(int)character[0]:X4}";
                Read(name, () => Clean(name, builder.ToText()));
                Read(name, () => CleanImage(name, builder.ToTerminal(protocol: ImageProtocol.Kitty)));
                Read(name, () => _ = XDocument.Parse(builder.ToSvg()));
            }

        static void Read(string name, Action draw) {
            try {
                draw();
            }
            catch (InvalidOperationException exception) {
                Clean(name + " exception", exception.Message, message: true);
            }
        }
    }

    /// <summary>A builder's failure quotes the line of a source that its caller has not seen, and its checks the name they were given.</summary>
    [Fact]
    public void BuilderExceptions_ShowTheCharacter() {
        const string name = "a\x1b[31m\nb\u202e";
        const string shown = "a␛[31m␊b\ufffd";
        Assert.Contains(shown, Assert.Throws<ArgumentException>(() => MermaidDiagram.PieChart().Slice(name, 1).Slice(name, 2)).Message, StringComparison.Ordinal);
        Assert.Contains(shown, Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Sequence().Participant(name).Deactivate(name)).Message, StringComparison.Ordinal);

        MermaidException failure = Assert.Throws<MermaidException>(() => MermaidDiagram.Flowchart().Raw("a --> [b\x1b[31mc").ToText());
        Assert.Contains("line 2, column 9", failure.Message, StringComparison.Ordinal);
        Assert.Contains("b␛[31mc", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>One character for one, so the carets stay under their column; the span still counts in the source.</summary>
    [Fact]
    public void CodeFrame_KeepsItsColumns() {
        const string source = "a\t\x1b\u009b\u202e\u2028b";
        var diagnostic = new Diagnostic(DiagnosticSeverity.Error, new SourceSpan(6, 1), DiagnosticCode.UnexpectedToken) { SpecificMessage = "x\ry\nz" };
        Assert.Equal("Error at line 1, column 7: x␍y␊z\n1 | a ␛\ufffd\ufffd\ufffdb\n  |       ^", DiagnosticFormatter.Format(source, diagnostic));
        Assert.Equal((1, 7), DiagnosticFormatter.GetPosition(source, diagnostic));
        Assert.Equal("x\ry\nz", diagnostic.SpecificMessage);
    }

    /// <summary>Joiners, variation selectors and tags build words and emoji, so they stay as they are.</summary>
    [Theory]
    [InlineData("\u0645\u06cc\u200c\u062e\u0648\u0627\u0647\u0645")]
    [InlineData("\u0915\u094d\u200d\u0937")]
    [InlineData("👩\u200d💻 ❤\ufe0f")]
    [InlineData("🏴\U000E0067\U000E0062\U000E0065\U000E006E\U000E0067\U000E007F")]
    public void Joiners_Stay(string text) => Assert.Same(text, ControlText.Visible(text));

    [Fact]
    public void Accessible_KeepsLineBreaks() {
        const string same = "one\ntwo";
        Assert.Same(same, ControlText.Accessible(same));
        Assert.Equal("a\nb\nc de", ControlText.Accessible("a\r\nb\rc\td\u009b\u007fe"));
    }
}
