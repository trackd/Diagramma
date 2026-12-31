using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlRichLabelTests {
    [Theory]
    [InlineData("<b>Bold API</b>", "Bold API")]
    [InlineData("First<br>second", "First\nsecond")]
    [InlineData("Read &amp; write", "Read & write")]
    [InlineData("&lt;b&gt;literal&lt;/b&gt;", "<b>literal</b>")]
    [InlineData("**Bold API**", "**Bold API**")]
    public void ParticipantMarkup_KeepsRawSyntaxAndVisibleHitText(string label, string expected) {
        string source = "zenuml\nApi as \"" + label + "\"\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.False(document.HasErrors);
        Assert.Equal(expected, Assert.Single(scene.Parts, part => part.Id == "Api").Text);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                Assert.Equal(label, participant.Label.ToString());
        }

        XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void MessageMarkup_RetainsEmphasisAndUnnumberedVisibleMetadata() {
        const string source = "%%{init:{\"zenuml\":{\"showSequenceNumbers\":true}}}%%\nzenuml\nClient->Api: **Read** <b>value</b>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("**Read** value", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        Assert.Contains(drawing.Labels, label => label.Value.Contains("value", StringComparison.Ordinal) && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "1");
    }

    [Theory]
    [InlineData("zenuml\nApi.\"<b>read</b>\"()", "read()")]
    [InlineData("zenuml\nref(\"<b>Read</b>\",Api)", "Read")]
    [InlineData("zenuml\n// <b>Important</b> request\nClient->Api: Read", "Important request")]
    public void StatementMarkup_UsesVisibleTextWithOriginalOwnership(string source, string expected) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        Assert.Contains(scene.Parts, part => part.Text == expected && part.SourceSpan is { } span && span.End <= source.Length);
        XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void GenericArgumentText_RemainsLiteralCode() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\nApi.read(List<T>)"));
        Assert.Equal("read(List<T>)", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).Text);
    }
}
