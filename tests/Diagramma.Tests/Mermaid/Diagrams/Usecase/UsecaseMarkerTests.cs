using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

/// <summary>Every relation keeps the marker at its ends, whatever kind of node it meets and whatever else is in the diagram.</summary>
public sealed class UsecaseMarkerTests {
    private static PixelSceneBuilder Draw(string body) => DrawAll("usecase\n" + body, out _);

    private static PixelSceneBuilder DrawAll(string source, out Vector2 size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out size));
        return scene;
    }

    private static int Count(PixelSceneBuilder scene, PixelCommandKind kind) => scene.Commands.Count(command => command.Kind == kind);

    public static TheoryData<string, string, bool> Ends() {
        var data = new TheoryData<string, string, bool>();
        foreach (string direction in (string[])["LR", "TB", "RL", "BT"]) {
            foreach (string node in (string[])["json X@{\"a\": 1}", "actor X", "actor X@{type: hollow}", "actor X@{type: awesome}", "actor X@{business: true}", "X(\"x\")", "X[x]", "X(\"x\")@{business: true}"]) {
                data.Add(direction, node, true);
                data.Add(direction, node, false);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Ends))]
    public void Arrowhead_IsDrawnAtEveryKindOfNode(string direction, string node, bool into) {
        string body = $"direction {direction}\n{node}\nA(\"a\")\n";
        string from = into ? "A" : "X", to = into ? "X" : "A";
        int plain = Count(Draw(body + $"{from} -- {to}"), PixelCommandKind.FillPolygon);
        Assert.Equal(plain + 1, Count(Draw(body + $"{from} --> {to}"), PixelCommandKind.FillPolygon));
        Assert.Equal(plain + 1, Count(Draw(body + $"{from} <-- {to}"), PixelCommandKind.FillPolygon));
    }

    [Theory]
    [InlineData("B --> C", PixelCommandKind.FillPolygon)]
    [InlineData("B ..> : include C", PixelCommandKind.FillPolygon)]
    [InlineData("B --|> C", PixelCommandKind.StrokePolygon)]
    [InlineData("B --o C", PixelCommandKind.FillEllipse)] // a dot in the line's colour (diagram-usecase render/markers.ts)
    [InlineData("B --x C", PixelCommandKind.StrokeLine)]
    public void JsonTable_LeavesTheMarkersOfOtherRelations(string relation, object kind) {
        const string nodes = "json X@{\"a\": 1}\nB(\"b\")\nC(\"c\")\n";
        Assert.True(Count(Draw(nodes + relation), (PixelCommandKind)kind) > Count(Draw(nodes + "B -- C"), (PixelCommandKind)kind));
    }

    /// <summary>Bold and italic words of an actor, a use case, a relation, a note and a boundary keep their styles, and each label is written once (diagram-usecase layout/prepare.ts).</summary>
    [Fact]
    public void MarkdownLabels_KeepBoldAndItalic() {
        PixelSceneBuilder scene = Draw("actor A(\"`**man** x`\")\nB(\"`*slanted* y`\") <<Role>>\nA -- \"`**said** z`\" --> B\nnote for B \"`**noted** w`\"\n");
        GeometryLabel Word(string word) {
            return Assert.Single(scene.Labels, label => label.Value.Contains(word, StringComparison.Ordinal));
        }

        Assert.Equal(LabelDecoration.Bold, Word("man").Decoration);
        Assert.Equal(LabelDecoration.Italic, Word("slanted").Decoration);
        Assert.Equal(LabelDecoration.Bold, Word("said").Decoration);
        Assert.Equal(LabelDecoration.Bold, Word("noted").Decoration);
        Assert.Equal(LabelDecoration.None, Word("Role").Decoration);
    }

    [Fact]
    public void MarkdownLabels_KeepBoldInsideABoundaryWithOne() {
        PixelSceneBuilder scene = Draw("systemBoundary S[\"`**frame** x`\"]\nactor A(\"`**man** x`\")\nB(\"`**oval** y`\")\nend\nA -- \"`**said** z`\" --> B\n");
        foreach (string word in (string[])["frame", "man", "oval", "said"])
            Assert.Equal(LabelDecoration.Bold, Assert.Single(scene.Labels, label => label.Value.Contains(word, StringComparison.Ordinal)).Decoration);
    }

    /// <summary>A JSON table's lines are 1 px, where a use case's outline is 2 (render/metrics.ts DRAW); an author's width wins.</summary>
    [Theory]
    [InlineData("", 1)]
    [InlineData("classDef wide stroke-width:4px\nclass X wide\n", 4)]
    public void JsonTable_HasLinesOfOnePixel(string style, float width) {
        PixelSceneBuilder scene = Draw("json X@{\"a\": 1, \"b\": 2}\n" + style);
        Assert.All(scene.Commands.Where(command => command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeLine), command => Assert.Equal(width * PixelScene.LinePixel, command.Width, 0.01f));
    }

    /// <summary><c>classDef default</c> styles a note, which no class reaches (layout/prepare.ts noteView).</summary>
    [Fact]
    public void ANote_TakesTheDefaultClass() {
        PixelSceneBuilder scene = Draw("B(\"b\")\nnote for B \"told\"\njson X@{\"a\": 1}\nclassDef default fill:#123456,stroke-dasharray:5 5,font-size:18px");
        Assert.Equal(2, scene.Commands.Count(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == 0x123456));
        // Its outline and a JSON table's lines are dashed, and all their text has the class's size.
        Assert.All(scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle), command => Assert.True(command.Dotted));
        Assert.All(scene.Labels, label => Assert.Equal(18, label.FontSize));
    }

    /// <summary>A JSON table does not make the drawing an ER diagram: its outlines stay the theme's border colour and its boxes are counted.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("\njson T@{\"a\": 1}")]
    public void JsonTable_LeavesTheOutlinesAndTheLimitsAsTheyAre(string table) {
        MermaidDocument document = SceneParser.Parse("---\nconfig:\n  theme: neo\n---\nusecase-beta\nA(\"a\")\nB(\"b\")\nC(\"c\")" + table);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document.Source));
        Assert.DoesNotContain("radient", Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.False(MermaidDiagram.TryArrange(document.Source, out _, new PixelLayoutOptions { MaxNodes = 2 }));
    }

    /// <summary>With <c>markdownAlwaysOn</c>, code and bold words of every kind of label are drawn so, and a name used as its own label stays as written.</summary>
    [Theory]
    [InlineData("actor A(\"**x** `y`\")")]
    [InlineData("A(\"**x** `y`\")")]
    [InlineData("A[**x** `y`]")]
    [InlineData("A(\"a\") -- \"**x** `y`\" --> B(\"b\")")]
    [InlineData("A(\"a\")\nnote for A \"**x** `y`\"")]
    [InlineData("systemBoundary B[\"**x** `y`\"]\nA(\"a\")\nend")]
    public void Labels_AreMarkdownWhereItIsAlwaysOn(string body) {
        PixelSceneBuilder plain = Draw(body), always = DrawAll("---\nconfig:\n  usecase:\n    markdownAlwaysOn: true\n---\nusecase\nactor _n_\n" + body, out _);
        Assert.Contains(plain.Labels, label => label.Value.Contains("**x** `y`", StringComparison.Ordinal));
        Assert.Contains(always.Labels, label => label.Value.Trim() == "x" && label.Decoration == LabelDecoration.Bold);
        Assert.Contains(always.Labels, label => label.Value == "y" && label.FontFamily == LabelFont.MonospaceFamily);
        Assert.Contains(always.Labels, label => label.Value == "_n_");
    }

    /// <summary>A boundary's title is wrapped at 200 px (diagram-usecase layout/metrics.ts titleWrap), and the frame has room for its lines.</summary>
    [Fact]
    public void BoundaryTitle_IsWrapped() {
        DrawAll("usecase\nsystemBoundary B[\"a long name\"]\nA(\"a\")\nend", out Vector2 one);
        DrawAll("usecase\nsystemBoundary B[\"a long name of a boundary that goes on and on past anything\"]\nA(\"a\")\nend", out Vector2 two);
        Assert.Equal(one.Y + 16, two.Y, 0.5f);
        Assert.InRange(two.X, 240, 290);
    }

    [Fact]
    public void EntityCodesOfAStereotype_AreRead() =>
        Assert.Contains("\u00ABa & <b> <br>\u00BB", MermaidDiagram.ArrangeText("usecase\nactor A <<a #amp; #lt;b#gt; <br> >>")!.ToText(CellCharset.Unicode), StringComparison.Ordinal);

    /// <summary>Mermaid 13 reads the entity codes of a label before it looks for tags and breaks in it. An escaped tag stays text all the same.</summary>
    [Theory]
    [InlineData("#lt;b#gt;x#60;/b#62;", "<b>x</b>")]
    [InlineData("#amp;lt#59;b#amp;gt#59;", "<b>")]
    [InlineData("a #35;lt; b", "a #lt; b")]
    [InlineData("a#amp;#35;92#59;nb", "a\\nb")]
    public void EntityCodesOfALabel_AreReadBeforeItsTags(string label, string drawn) =>
        Assert.Contains($" {drawn} ", MermaidDiagram.ArrangeText($"usecase\nA(\"{label}\")")!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
}
