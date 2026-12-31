
namespace Diagramma.Tests.Mermaid.Parsing.Labels;

public sealed class PortableRichTagTests {
    [Theory]
    [InlineData("bold-lower")]
    [InlineData("bold-upper")]
    [InlineData("strong-mixed")]
    [InlineData("italic-upper")]
    [InlineData("nested-mixed")]
    [InlineData("literal-span")]
    [InlineData("literal-script")]
    [InlineData("literal-style")]
    [InlineData("unknown")]
    [InlineData("generic")]
    [InlineData("entity")]
    [InlineData("malformed")]
    [InlineData("unknown-break-prefix")]
    public void RecognizedTags_KeepCaseIndependentStylesAndShowOtherTagsAsWritten(string id) {
        (string Source, string Visible, LabelDecoration Decoration) expected = Case(id);
        Assert.True(RichLabel.TryRead(expected.Source, false, out List<PixelTextLine>? lines, out string plain));
        Assert.Equal(expected.Visible, plain);
        PixelTextRun run = Assert.Single(Assert.Single(lines).Runs);
        Assert.Equal(expected.Visible, run.Text);
        Assert.Equal(expected.Decoration, run.Decoration);
        Assert.False(run.Monospace);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("empty")]
    public void PlainInput_KeepsItsOriginalText(string id) {
        string source = id == "plain" ? "Read current account" : string.Empty;
        Assert.False(RichLabel.TryRead(source, false, out List<PixelTextLine>? lines, out string plain));
        Assert.Same(source, plain);
        Assert.Empty(lines);
    }

    [Theory]
    [InlineData("lower")]
    [InlineData("upper")]
    [InlineData("spaced")]
    public void BreakTags_KeepSeparateLogicalLines(string id) {
        string source = id switch {
            "lower" => "Read<br>write",
            "upper" => "Read<BR/>write",
            "spaced" => "Read<Br />write",
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };
        Assert.True(RichLabel.TryRead(source, false, out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("Read\nwrite", plain);
        Assert.Equal(["Read", "write"], lines.Select(line => Assert.Single(line.Runs).Text));
    }

    [Fact]
    public void MarkdownAndHtml_KeepIndependentRunDecorationsAndVisibleText() {
        const string source = "`Read` **bold** <I>italic</I>";
        Assert.True(RichLabel.TryRead(source, true, out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("Read bold italic", plain);
        PixelTextRun[] words = Assert.Single(lines).Runs.Where(run => !string.IsNullOrWhiteSpace(run.Text)).ToArray();
        Assert.Equal(["Read", "bold", "italic"], words.Select(run => run.Text.Trim()));
        Assert.True(words[0].Monospace);
        Assert.Equal(LabelDecoration.Bold, words[1].Decoration);
        Assert.Equal(LabelDecoration.Italic, words[2].Decoration);
    }

    private static (string Source, string Visible, LabelDecoration Decoration) Case(string id) => id switch {
        "bold-lower" => ("<b>Read</b>", "Read", LabelDecoration.Bold),
        "bold-upper" => ("<B>Read</B>", "Read", LabelDecoration.Bold),
        "strong-mixed" => ("<StRoNg>Read</sTrOnG>", "Read", LabelDecoration.Bold),
        "italic-upper" => ("<EM>Read</eM>", "Read", LabelDecoration.Italic),
        "nested-mixed" => ("<B><i>Read</I></b>", "Read", LabelDecoration.Bold | LabelDecoration.Italic),
        // Mermaid 13 shows a tag it does not draw as written, <script> and <style> included.
        "literal-span" => ("<SPAN class='quiet'>Read</SPAN>", "<SPAN class='quiet'>Read</SPAN>", LabelDecoration.None),
        "literal-script" => ("<SCRIPT>hidden()</SCRIPT>Read", "<SCRIPT>hidden()</SCRIPT>Read", LabelDecoration.None),
        "literal-style" => ("<StYlE>hidden{}</sTyLe>Read", "<StYlE>hidden{}</sTyLe>Read", LabelDecoration.None),
        "unknown" => ("<widget>Read</widget>", "<widget>Read</widget>", LabelDecoration.None),
        "generic" => ("List<T>", "List<T>", LabelDecoration.None),
        "entity" => ("&lt;b&gt;Read&lt;/b&gt;", "<b>Read</b>", LabelDecoration.None),
        "malformed" => ("<B Read", "<B Read", LabelDecoration.None),
        "unknown-break-prefix" => ("<brown>Read</brown>", "<brown>Read</brown>", LabelDecoration.None),
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };
}
