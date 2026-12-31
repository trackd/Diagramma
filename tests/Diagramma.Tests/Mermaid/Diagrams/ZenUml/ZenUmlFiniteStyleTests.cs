using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlFiniteStyleTests {
    public static TheoryData<string, string, LabelDecoration> RolesAndTags() {
        var result = new TheoryData<string, string, LabelDecoration>();
        foreach (string role in new[] { "participant", "message", "comment", "reference", "fragment", "divider", "group", "title" }) {
            result.Add(role, "u", LabelDecoration.Underline);
            result.Add(role, "ins", LabelDecoration.Underline);
            result.Add(role, "s", LabelDecoration.Strikethrough);
            result.Add(role, "strike", LabelDecoration.Strikethrough);
            result.Add(role, "del", LabelDecoration.Strikethrough);
            result.Add(role, "sub", LabelDecoration.None);
            result.Add(role, "sup", LabelDecoration.None);
        }
        return result;
    }

    [Theory]
    [MemberData(nameof(RolesAndTags))]
    public void FiniteStyles_ReachEveryDrawnLabelRoleWithOriginalSources(string role, string tag, LabelDecoration decoration) {
        string markup = $"<{tag}>Probe</{tag}>";
        string source = Source(role, markup);
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            Assert.False(document.HasErrors);
            var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 600 };
            Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
            GeometryLabel target = Assert.Single(drawing.Labels, label => label.Value.Contains("Probe", StringComparison.Ordinal));
            Assert.Equal("Probe", target.Value);
            Assert.Equal(decoration, target.Decoration & decoration);
            if (role == "title") {
                Assert.True(document.TryGetTitle(out SourceSpan span));
                Assert.Equal(markup, document.Text(span).ToString());
            }
            PixelScene scene = drawing.Build(size.X, size.Y);
            Assert.All(scene.Parts, part => Assert.InRange(part.SourceSpan!.Value.End, 0, source.Length));
            Assert.Empty(document.Diagnostics.ToArray());
            MermaidDocument control = context.ParseReused(Source(role, "Probe"));
            Assert.True(ZenUmlPixelLayout.Arrange(control, options, null, out PixelSceneBuilder? plain, out _));
            GeometryLabel baseline = Assert.Single(plain.Labels, label => label.Value.Contains("Probe", StringComparison.Ordinal));
            Assert.Equal(tag is "sub" or "sup" ? baseline.FontSize / 1.2f : baseline.FontSize, target.FontSize, 4);
            System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        }
    }

    [Fact]
    public void Profiles_DrawFormattingTagsAndShowOtherTagsAsWritten() {
        // Mermaid 13 underlines <u> in every profile and shows any tag it does not draw as written.
        const string raw = "<u>Probe</u><span>Literal</span>";
        Assert.True(RichLabel.TryRead(raw, false, out List<PixelTextLine>? portable, out string portableText));
        Assert.Equal("Probe<span>Literal</span>", portableText);
        Assert.True(RichLabel.TryReadSequence(raw.AsMemory(), out _, out string sequenceText));
        Assert.Equal(portableText, sequenceText);
        Assert.True(RichLabel.TryReadZenUml(raw.AsMemory(), out List<PixelTextLine>? zen, out string zenText));
        Assert.Equal(portableText, zenText);
        foreach (List<PixelTextLine>? lines in new[] { portable, zen }) {
            Assert.Equal(LabelDecoration.Underline, lines[0].Runs[0].Decoration);
            Assert.Equal(LabelDecoration.None, lines[0].Runs[1].Decoration);
        }
    }

    [Fact]
    public void RawTabs_AreNormalizedInBothRetainedRunsAndLogicalText() {
        Assert.True(RichLabel.TryReadZenUml("<u>First\tSecond</u>".AsMemory(), out List<PixelTextLine>? lines, out string plain));
        Assert.Equal("First Second", plain);
        PixelTextRun run = Assert.Single(Assert.Single(lines).Runs);
        Assert.Equal(plain, run.Text);
        Assert.Equal(LabelDecoration.Underline, run.Decoration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedStylesAndBreaks_KeepScriptsAndSourceFontContext(bool modern) {
        const string comment = "// <u>A<sub>2</sub></u><br/><s>B<sup>3</sup></s>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"themeVariables\":{\"fontSize\":24}}}%%\nzenuml\n" + comment + "\nApi.read()");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel sub = Assert.Single(drawing.Labels, label => label.Value == "2");
        GeometryLabel sup = Assert.Single(drawing.Labels, label => label.Value == "3");
        Assert.Equal(20, sub.FontSize);
        Assert.Equal(20, sup.FontSize);
        Assert.True(sub.Decoration.HasFlag(LabelDecoration.Underline));
        Assert.True(sup.Decoration.HasFlag(LabelDecoration.Strikethrough));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("A2\nB3", note.Text);
        Assert.Equal(comment, document.Text(note.SourceSpan!.Value).ToString());
        string before = SvgEncoder.EncodeToString(scene, new RasterOptions());
        context.ParseReused("zenuml\nOther.read()");
        Assert.Equal(before, SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void EncodedTags_StayLiteralAfterOneDecode() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nClient->Api: &lt;u&gt;Literal&lt;/u&gt;");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value.Contains("Literal", StringComparison.Ordinal));
        Assert.Equal("<u>Literal</u>", label.Value);
        Assert.False(label.Decoration.HasFlag(LabelDecoration.Underline));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Source(string role, string text) => role switch {
        "participant" => "zenuml\nApi as \"" + text + "\"\nApi.read()",
        "message" => "zenuml\nClient->Api: " + text,
        "comment" => "zenuml\n// " + text + "\nApi.read()",
        "reference" => "zenuml\nref(\"" + text + "\",Api)",
        "fragment" => "zenuml\nloop \"" + text + "\" {Api.read()}",
        "divider" => "zenuml\n== " + text + " ==",
        "group" => "zenuml\ngroup \"" + text + "\" {\nApi\nStore\n}\nApi.read()",
        _ => "zenuml\ntitle " + text + "\nApi.read()"
    };
}
