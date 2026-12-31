using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>The text on calls, returns and their comments, as Mermaid 13 draws it.</summary>
public sealed class ZenUmlCallLabelTests {
    private static PixelScene Arrange(string body) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n" + body));

    private static string Edges(string body) {
        PixelScene scene = Arrange(body);
        return string.Join(" | ", scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => scene.Parts[part.From].Id + ">" + scene.Parts[part.To].Id + " " + part.Text));
    }

    [Theory]
    [InlineData("A.m", ">A m")]
    [InlineData("A.m()", ">A m()")]
    [InlineData("A->B.m", "A>B m")]
    [InlineData("A.m.n(1).o", ">A m.n(1).o")]
    [InlineData("A.m.n(1).o()", ">A m.n(1).o()")]
    [InlineData("a = A.m", ">A m | A> a")]
    public void Call_ShowsParenthesesOnlyWhereWritten(string body, string expected) => Assert.Equal(expected, Edges(body));

    [Theory]
    [InlineData("a = A.m(){return b}", ">A m() | A> b | A> a")] // also after a written return
    [InlineData("A.m(){a = B.n(){return b}}", ">A m() | A>B n() | B>A b | B>A a")]
    [InlineData("A.m(){a = n()}", ">A m() | A>A a = n()")] // a call to itself has no return
    [InlineData("A.m(){T a = n(){B.o()}}", ">A m() | A>A a:T = n() | A>B o()")]
    [InlineData("x = new A(){return b}", ">x:A «create» | x:A> b | x:A> x")]
    public void AssignedCall_ShowsItsResult(string body, string expected) => Assert.Equal(expected, Edges(body));

    [Theory]
    [InlineData("**Markdown** is *read*", "Markdown is read", "Markdown")]
    [InlineData("**First**\n// second", "First\nsecond", "First")]
    [InlineData("<b>Tag</b> text", "Tag text", "Tag")]
    [InlineData("**a** [link](http://x.y)", "a [link](http://x.y)", "a")]
    [InlineData("plain a_b_c 2 * 3 * 4", "plain a_b_c 2 * 3 * 4", null)]
    public void Comment_IsReadAsMarkdown(string comment, string expected, string? bold) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nA\nB\n// " + comment + "\nA->B: **x**", ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Equal(expected, Assert.Single(drawing.Build(size.X, size.Y).Parts, part => part.Kind == ScenePartKind.Note).Text);
        Assert.Contains(drawing.Labels, label => label.Value == "**x**"); // a message is not
        Assert.Equal(bold, drawing.Labels.FirstOrDefault(label => label.Value is not ("A" or "B") && (label.Decoration & LabelDecoration.Bold) != 0).Value);
    }
}
