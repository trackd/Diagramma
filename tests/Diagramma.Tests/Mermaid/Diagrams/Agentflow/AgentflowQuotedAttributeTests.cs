using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

public sealed class AgentflowQuotedAttributeTests {
    [Theory]
    [InlineData("<b title=\"a > b\">Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<b title='a > b'>Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<i title=\"a < b\">Italic</i>", "Italic", LabelDecoration.Italic)]
    [InlineData("<i title='a < b'>Italic</i>", "Italic", LabelDecoration.Italic)]
    [InlineData("<b title=\"a < b > c\">Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<b title=\"a ' > b\">Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<b title='a \" > b'>Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<b title=\"a &quot; > b\">Bold</b>", "Bold", LabelDecoration.Bold)]
    [InlineData("<STRONG title='a > b' data-value=\"c < d\">Bold</STRONG>", "Bold", LabelDecoration.Bold)]
    public void QuotedAngleAttributes_KeepStyledTextWithoutLeakingAttributeValues(string raw, string expected, LabelDecoration decoration) {
        Assert.True(RichLabel.TryRead(raw, false, out List<PixelTextLine>? portable, out string portableText));
        Assert.Equal(expected, portableText);
        PixelTextRun portableRun = Assert.Single(Assert.Single(portable).Runs);
        Assert.Equal(expected, portableRun.Text);
        Assert.Equal(decoration, portableRun.Decoration);
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out List<PixelTextLine>? sequence, out string sequenceText));
        Assert.Equal(expected, sequenceText);
        Assert.Equal(portableRun, Assert.Single(Assert.Single(sequence).Runs));
    }

    [Fact]
    public void QuotedAttributes_ShowTagsMermaidDoesNotDrawAsWritten() {
        // Mermaid 13 draws only its formatting tags; any other tag is shown as written, in every profile.
        const string raw = "<span title=\"a > b\">Text</span>";
        Assert.True(RichLabel.TryRead(raw, false, out List<PixelTextLine>? portable, out string plain));
        Assert.Equal(raw, plain);
        Assert.Equal(LabelDecoration.None, Assert.Single(Assert.Single(portable).Runs).Decoration);
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out _, out string literal));
        Assert.Equal(raw, literal);
    }

    [Fact]
    public void SequenceLiteralTags_ReadAttributeQuotesAsMermaidDoes() {
        // Mermaid 13 shows a tag it does not draw as written, its `="…"` attribute quotes as `'`.
        Assert.True(RichLabel.TryReadSequence("<span style=\"c\">t</span>".AsMemory(), out _, out string literal));
        Assert.Equal("<span style='c'>t</span>", literal);
    }

    [Theory]
    [InlineData("<br title=\"a > b\">")]
    [InlineData("<br title='a < b'>")]
    public void QuotedBreakAttributes_CreateOnlyTheIntendedLogicalLines(string tag) {
        Assert.True(RichLabel.TryReadSequence(("First" + tag + "Second").AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("First\nSecond", plain);
        Assert.Equal(2, lines.Count);
        Assert.Equal("First", Assert.Single(lines[0].Runs).Text);
        Assert.Equal("Second", Assert.Single(lines[1].Runs).Text);
    }

    [Theory]
    [InlineData("missing-double")]
    [InlineData("missing-single")]
    [InlineData("unquoted-less")]
    public void IncompleteOrUnquotedAttributes_StayLiteralWithoutLeakingStyleIntoFollowingLines(string scenario) {
        string opening = scenario switch {
            "missing-double" => "<b title=\"a > b",
            "missing-single" => "<b title='a > b",
            _ => "<b title=a < b>"
        };
        string raw = opening + "\nFollowing</b>";
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal(opening + "\nFollowing", plain);
        Assert.All(lines, line => Assert.All(line.Runs, run => Assert.Equal(LabelDecoration.None, run.Decoration)));
    }

    [Theory]
    [InlineData("sequence", false)]
    [InlineData("sequence", true)]
    [InlineData("class", false)]
    [InlineData("class", true)]
    [InlineData("zen-participant", false)]
    [InlineData("zen-participant", true)]
    [InlineData("zen-title", false)]
    [InlineData("zen-title", true)]
    public void QuotedAttributes_RenderAcrossConsumersWithOriginalSourceRanges(string consumer, bool modern) {
        string source = consumer switch {
            "sequence" => "sequenceDiagram\nparticipant A\nNote over A: <b title='a > b'>Overview</b>",
            "class" => "classDiagram\nclass A[\"<b title='a > b'>Overview</b>\"]\nA --> B",
            "zen-participant" => "zenuml\nApi as \"<b title='a > b'>Overview</b>\"\nApi.read()",
            _ => "zenuml\ntitle <b title='a > b'>Overview</b>\nApi.read()"
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600
        }));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Overview");
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value.Contains("title=", StringComparison.Ordinal));
        Assert.All(scene.Parts, part => Assert.InRange(part.SourceSpan!.Value.End, 0, source.Length));
        if (consumer == "sequence") {
            ScenePart part = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
            Assert.Equal("Note over A: <b title='a > b'>Overview</b>", document.Text(part.SourceSpan!.Value).ToString());
        }
        if (consumer == "zen-title") {
            Assert.True(document.TryGetTitle(out SourceSpan span));
            Assert.Equal("<b title='a > b'>Overview</b>", document.Text(span).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
