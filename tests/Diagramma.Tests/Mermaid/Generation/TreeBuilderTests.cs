
namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The builders of trees and boards: what they write, how deep, and what they refuse.</summary>
public sealed class TreeBuilderTests {
    private sealed record Part(string Name, params Part[] Parts);

    private static readonly Part[] s_parts = [new("a", new Part("b", new Part("c")), new Part("d")), new("e")];

    [Fact]
    public void Mindmap_WritesATree() {
        MindmapBuilder map = MermaidDiagram.Mindmap("Root (x)", MindmapNodeShape.Circle, "fa fa-tree").Topic("Bare [text]").Topics("a", "b");
        MindmapBuilder late = map.InTopic("Design", MindmapNodeShape.Hexagon, "fa fa-pen");
        map.Topic("Last");
        late.Topic(MermaidLabel.Markdown("**Model** (new)"), topic => topic.Topic("x", MindmapNodeShape.Bang)).Topic("x", MindmapNodeShape.Cloud);
        Assert.Equal("""
            mindmap
            (("Root (x)"))
            ::icon(fa fa-tree)
              Bare #91;text#93;
              a
              b
              {{"Design"}}
                ::icon(fa fa-pen)
                **Model** #40;new#41;
                  ))"x"((
                )"x"(
              Last

            """.ReplaceLineEndings("\n"), map.ToMermaid());
        Assert.Equal(9, GeneratedDiagram.All<MindmapNode>(map).Count);
    }

    [Fact]
    public void Trees_TakeNestedItems() {
        static string[] Written(MermaidBuilder builder) {
            return [.. builder.ToMermaid().Split('\n').Skip(1).Select(line => line.Replace("\"", "", StringComparison.Ordinal).Replace("/", "", StringComparison.Ordinal))];
        }

        Assert.Equal(["x", "  a", "    b", "      c", "    d", "  e", ""], Written(MermaidDiagram.Mindmap("x").Topics(s_parts, part => part.Name, part => part.Parts)));
        Assert.Equal(["x", "  a", "    b", "      c", "    d", "  e", ""], Written(MermaidDiagram.Ishikawa("x").Causes(s_parts, part => part.Name, part => part.Parts)));
        Assert.Equal(["a", "  b", "    c", "  d", "e", ""], Written(MermaidDiagram.TreeView().Entries(s_parts, part => part.Name, part => part.Parts)));
    }

    [Fact]
    public void ADeepTree_KeepsItsLevels() {
        const int Depth = 80;
        MindmapBuilder map = MermaidDiagram.Mindmap("root");
        MindmapBuilder inner = map;
        for (int level = 0; level < Depth; level++)
            inner = inner.InTopic($"t{level}");
        List<MindmapNode> nodes = GeneratedDiagram.All<MindmapNode>(map);
        Assert.Equal(Depth + 1, nodes.Count);
        for (int level = 1; level <= Depth; level++)
            Assert.Equal(nodes[level - 1].Node, nodes[level].Node.Parent);
    }

    [Fact]
    public void Clear_KeepsTheRoot() {
        MindmapBuilder map = MermaidDiagram.Mindmap("Root").Topic("a");
        MindmapBuilder inner = map.InTopic("b");
        map.Clear();
        Assert.Equal("mindmap\nRoot\n  c\n", map.Topic("c").ToMermaid());
        Assert.Throws<InvalidOperationException>(() => inner.Topic("d"));
        Assert.Throws<InvalidOperationException>(inner.Clear);
    }

    [Fact]
    public void Sections_StandAfterWhatHasNone() {
        TimelineBuilder timeline = MermaidDiagram.Timeline(DiagramDirection.TopToBottom).Section("One", one => one.Period("2001", "a: b", "c")).Period("2000: first");
        timeline.InSection("One").Period("2002", MermaidLabel.Markdown("**d**: e"));
        Assert.Equal("timeline TD\n2000#58; first\nsection One\n  2001 : a#58; b : c\n  2002 : \"`**d**#58; e`\"\n", timeline.ToMermaid());
        JourneyBuilder journey = MermaidDiagram.Journey().Section("One", one => one.Task("Title it", 4.5, "Ann, Bo")).Task("First", 0);
        Assert.Equal("journey\nFirst: 0\nsection One\n  #84;itle it: 4.5: Ann#44; Bo\n", journey.ToMermaid());
        Assert.Throws<InvalidOperationException>(() => journey.InSection("One").InSection("Two"));
    }

    [Fact]
    public void Kanban_NamesItsCards() {
        KanbanBuilder board = MermaidDiagram.Kanban().Columns("To do", "Done").Column("To do", todo => todo
            .Card("docs", "Write \"docs\"", assigned: "Ann", ticket: "MC-1", priority: KanbanPriority.VeryHigh).Cards("a", "b c"));
        Assert.Equal("kanban\nTo_do[\"To do\"]\n  docs[\"Write #quot;docs#quot;\"]@{ assigned: \"Ann\", ticket: \"MC-1\", priority: \"Very High\" }\n  a[\"a\"]\n  b_c[\"b c\"]\nDone[\"Done\"]\n", board.ToMermaid());
        Assert.Throws<ArgumentException>(() => board.InColumn("Done").Card("docs"));
        Assert.Throws<ArgumentException>(() => board.InColumn("Done", "Finished"));
    }

    [Fact]
    public void Treemap_StylesABoxByAClassOfItsOwn() {
        TreemapBuilder map = MermaidDiagram.Treemap().Group("Budget", budget => budget.Leaf("a", 700.5, new MermaidStyle { Fill = 0xff0000 }).Leaf("b", 1), new MermaidStyle { Bold = true });
        Assert.Equal("treemap-beta\n\"Budget\":::s1\n  \"a\": 700.5:::s2\n  \"b\": 1\nclassDef s1 font-weight:bold\nclassDef s2 fill:#ff0000\n", map.ToMermaid());
        Assert.Contains("#ff0000", map.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void WhatMermaidCannotDraw_IsRefused() {
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Mindmap("a", icon: "fa)\nx"));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.TreeView().File("a", icon: "a:b:c"));
        Assert.Throws<ArgumentNullException>(() => MermaidDiagram.Mindmap(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Mindmap("a", (MindmapNodeShape)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Journey().Task("a", 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Treemap().Leaf("a", double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Timeline(DiagramDirection.RightToLeft));
    }
}
