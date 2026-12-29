using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlShortcodeTests {
    [Fact]
    public void Normalization_AllocatesOnlyTheRequestedResult() {
        const string source = "zenuml\nloop [clock] \"Read orders\" {Api.[check]read()}";
        using var parser = new MermaidParserContext();
        var document = parser.Parse(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (var statement in document.Descendants<ZenUmlStatement>()) {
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
        var document = parser.Parse(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length }));
        document = parser.Parse(source, ZenUmlParser.Instance);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxLabelLength = length - 1 }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.TextTooLong);
    }

    [Theory]
    [InlineData("[r\u0001] Api\nApi.x()")]
    [InlineData("Api.[r\u0001]x()")]
    [InlineData("loop [r\u0001] Read {Api.x()}")]
    [InlineData("group [r\u0001] X {Api}\nApi.x()")]
    public void Presentation_ValidatesPrefixTextBeforeRendering(string body) {
        using var parser = new MermaidParserContext();
        var document = parser.Parse("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Null(MermaidDiagram.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.InvalidLabelText);
    }

    [Fact]
    public void Prefixes_PreserveIdentityFirstMetadataAndRawSpans() {
        const string source = "zenuml\n[rocket] Api.read()\n[star] Api as \"Public API\"\nApi.[check]read()";
        using var parser = new MermaidParserContext();
        var document = parser.Parse(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int canonical = 0;
        foreach (var participant in document.Descendants<ZenUmlParticipant>()) {
            Assert.Equal("Api", participant.GetNameText());
            Assert.Equal("Public API", participant.GetLabelText());
            Assert.Equal("rocket", participant.Shortcode.ToString());
            Assert.Equal(new SourceSpan(7, 8), participant.ShortcodeSpan);
            if (participant.IsCanonical)
                canonical++;
        }
        Assert.Equal(1, canonical);
        int methods = 0;
        foreach (var statement in document.Descendants<ZenUmlStatement>()) {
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
        var document = parser.Parse("zenuml\r\n" + body, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        foreach (var diagnostic in document.Diagnostics)
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, document.SourceText.Length);
    }

    [Fact]
    public void QuotedTextAndComments_DoNotBecomeParticipantMetadata() {
        const string source = "zenuml\n// [rocket] Api\n\"[star] Api\"\nApi.read(\"[rocket] value\")";
        using var parser = new MermaidParserContext();
        var document = parser.Parse(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (var participant in document.Descendants<ZenUmlParticipant>())
            Assert.True(participant.ShortcodeSpan.IsEmpty);
    }

    [Fact]
    public void PrefixParsing_ReusesPooledStorage() {
        const string source = "zenuml\n@Actor [person] Client\ngroup [rocket] Backend {Api}\nClient.[check]read(){loop [clock] \"Read orders\" {Api.read()}}";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.Parse(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Shortcode parsing failed.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
