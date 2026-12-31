using System.Buffers;
namespace Diagramma.Tests.Mermaid.Parsing.Labels;

public sealed class MermaidTextTests {
    private static T First<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        foreach (T node in document.Descendants<T>())
            return node;
        throw new InvalidOperationException();
    }

    [Theory]
    [InlineData("#quot;Hello#quot;", "\"Hello\"")]
    [InlineData("#9829; #128512;", "♥ 😀")]
    [InlineData("A #amp; B", "A & B")]
    [InlineData("&#9829; &quot;X&quot;", "♥ \"X\"")]
    [InlineData("C# and #unrecognised;", "C# and #unrecognised;")]
    [InlineData("one<br>two<BR/>three<br />four", "one\ntwo\nthree\nfour")]
    [InlineData("#60;br/#62;", "<br/>")]
    [InlineData("&lt;br&gt;", "<br>")]
    [InlineData("first<br/>#60;br#62;", "first\n<br>")]
    [InlineData("fa:fa-car plain", "fa:fa-car plain")]
    [InlineData("plain", "plain")]
    public void Decode_HandlesEntitiesAndBreaksButNotIcons(string text, string expected) {
        Assert.Equal(expected, MermaidText.Decode(text));
        var writer = new ArrayBufferWriter<char>();
        MermaidText.Decode(text, writer);
        Assert.Equal(expected, writer.WrittenSpan.ToString());
    }

    [Theory]
    [InlineData("\"a b\"", "a b", TextForm.Quoted)]
    [InlineData("'a'", "a", TextForm.SingleQuoted)]
    [InlineData("`a`", "a", TextForm.Backtick)]
    [InlineData("\"`**a**`\"", "**a**", TextForm.Quoted | TextForm.Markdown)]
    [InlineData("a", "a", TextForm.Plain)]
    [InlineData("\"a", "\"a", TextForm.Plain)]
    public void Unquote_ReportsTheForm(string text, string expected, TextForm form) {
        Assert.Equal(expected, MermaidText.Unquote(text, out TextForm actual).ToString());
        Assert.Equal(form, actual);
    }

    [Theory]
    [InlineData("fa:fa-car Drive", "fa", "fa-car", " Drive")]
    [InlineData("fab:fa-github", "fab", "fa-github", "")]
    [InlineData("fas:fa-arrow-up!", "fas", "fa-arrow-up", "!")]
    public void TryGetIcon_SplitsTheReference(string text, string prefix, string name, string rest) {
        Assert.True(MermaidText.TryGetIcon(text, out ReadOnlySpan<char> p, out ReadOnlySpan<char> n, out ReadOnlySpan<char> r));
        Assert.Equal((prefix, name, rest), (p.ToString(), n.ToString(), r.ToString()));
    }

    [Theory]
    [InlineData("fa:car")]
    [InlineData("fax:fa-car")]
    [InlineData("fa:fa-")]
    [InlineData("car")]
    public void TryGetIcon_RejectsOtherText(string text) => Assert.False(MermaidText.TryGetIcon(text, out _, out _, out _));

    [Fact]
    public void Decode_PlainTextToABufferAllocatesNothing() {
        var writer = new ArrayBufferWriter<char>(64);
        long bytes = Allocations.Measure(() => {
            writer.ResetWrittenCount();
            MermaidText.Decode("plain label", writer);
        });
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void WithoutMarkup_ProcessesSpanInputAndMarkdownLines() {
        Assert.Equal("one\ntwo", SyntaxReader.WithoutMarkup("  *one*  \n  **two**  ", markdown: true));
        Assert.Equal(" Text ", SyntaxReader.WithoutMarkup(" <b>Text</b> ", markdown: false));
    }

    [Fact]
    public void Parse_SpanInputRetainsAnOwnedSourceCopy() {
        using var context = new MermaidParserContext();
        char[] source = "flowchart TD\nA-->B".ToCharArray();

        MermaidDocument document = context.ParseReused(source.AsSpan());
        source[0] = 'x';

        Assert.Equal("flowchart TD\nA-->B", document.Source);
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void Parse_StringInputReusesItsSourceWithoutAllocating() {
        using var context = new MermaidParserContext();
        const string source = "flowchart TD\nA-->B";
        context.ParseReused(source);

        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }

    [Fact]
    public void Handles_ExposeSpansWithoutDelimitersAndTheirForm() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart TD\nA[\"`**bold**`\"] -->|\"quoted\"| B");
        FlowchartNode a = First<FlowchartNode>(document);
        Assert.Equal("**bold**", a.Label.ToString());
        Assert.Equal(TextForm.Quoted | TextForm.Markdown, a.LabelForm);
        FlowchartEdge edge = First<FlowchartEdge>(document);
        Assert.Equal(("quoted", TextForm.Quoted), (edge.Label.ToString(), edge.LabelForm));

        document = context.ParseReused("mindmap\n  root[\"`*md*`\"]");
        MindmapNode root = First<MindmapNode>(document);
        Assert.Equal(("*md*", TextForm.Quoted | TextForm.Markdown), (root.Label.ToString(), root.LabelForm));

        document = context.ParseReused("timeline\n\"Quoted period\" : \"event\"");
        TimelinePeriod period = First<TimelinePeriod>(document);
        TimelineEvent item = First<TimelineEvent>(document);
        Assert.Equal(("Quoted period", TextForm.Quoted), (period.Text.ToString(), period.TextForm));
        Assert.Equal(("event", TextForm.Quoted), (item.Text.ToString(), item.TextForm));
        Assert.Equal(item.Text.ToString(), document.Text(item.TextSpan).ToString());
    }
}
