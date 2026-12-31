using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Sequence;
namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>An init directive's <c>config</c> key belongs to the detected diagram's section (Mermaid 13's <c>applyInitConfig</c>).</summary>
public sealed class InitConfigSectionTests {
    private static MermaidDocument Parse(MermaidParserContext context, string source) => context.ParseReused(source);

    [Theory]
    [InlineData("%%{init: {\"config\": {\"mirrorActors\": false, \"wrap\": true}}}%%\n", false, true)]
    [InlineData("%%{init: {'config': {'mirrorActors': true}}}%%\n", true, null)]
    [InlineData("", null, null)]
    public void Sequence_ReadsTheConfigKeyAsItsSection(string preamble, bool? mirror, bool? wrap) {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, preamble + "sequenceDiagram\nAlice->>Bob: Hi");
        Assert.Equal(mirror, SequenceConfiguration.SequenceMirrorActors(document));
        Assert.Equal(wrap, SequenceConfiguration.SequenceWrap(document).Value);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void Sequence_ConfigMirrorActorsFalse_DrawsNoBottomActors() {
        const string body = "sequenceDiagram\nA->>B: hello";
        static int Footers(string source) => Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source)).Shapes.ToArray()
            .Count(static shape => shape.Id.EndsWith("$footer", StringComparison.Ordinal));
        Assert.Equal(2, Footers(body));
        Assert.Equal(0, Footers("%%{init: {\"config\": {\"mirrorActors\": false}}}%%\n" + body));
    }

    [Fact]
    public void OtherTypes_TakeTheConfigKeyToo() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "%%{init: {\"config\": {\"showBranches\": false}}}%%\ngitGraph\ncommit");
        Assert.False(GitConfiguration.GitOptions(document).ShowBranches);
        MermaidDocument mindmap = Parse(context, "%%{init: {\"config\": {\"colorBy\": \"depth\"}}}%%\nmindmap\n  root");
        Assert.True(MindmapConfiguration.MindmapColorByDepth(mindmap));
    }

    [Fact]
    public void FrontMatter_KeepsAConfigKeyUnderConfigAsWritten() {
        using var context = new MermaidParserContext();
        MermaidDocument document = Parse(context, "---\nconfig:\n  config:\n    mirrorActors: false\n---\nsequenceDiagram\nAlice->>Bob: Hi");
        Assert.Null(SequenceConfiguration.SequenceMirrorActors(document));
    }
}
