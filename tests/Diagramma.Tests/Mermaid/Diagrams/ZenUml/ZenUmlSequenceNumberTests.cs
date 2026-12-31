using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Sequence numbers as Mermaid 13 draws them: on by default, and nested like the statements.</summary>
public sealed class ZenUmlSequenceNumberTests {
    private static GeometryLabel[] Draw(string source, out Vector2 size, float? width = null, int depth = 64) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Width = width, MaxDepth = depth }, null, out PixelSceneBuilder? drawing, out size));
        return [.. drawing.Labels];
    }

    private static string Numbers(string source) =>
        string.Join(' ', Draw(source, out _).Select(label => label.Value).Where(value => char.IsAsciiDigit(value[0])));

    [Theory]
    [InlineData("A->B: x\nB->A: y", "1 2")]
    [InlineData("A.m(){B.n(){C.o()}\nC.p()}\nA.q()", "1 1.1 1.1.1 1.2 2")] // calls nest
    [InlineData("A.m(){m2()}", "1 1.1")] // self call
    [InlineData("A.m(){return x}", "1 1.1")] // written return
    [InlineData("a = A.m(){B.n()}", "1 1.1 1.2")] // return of an assignment
    [InlineData("new A()\nnew B(){C.m()}", "1 2 2.1")] // creation
    [InlineData("A->B: x\n// note\nB->A: y", "1 2")] // a comment is not counted
    [InlineData("A->B: x\n== part ==\nB->A: y", "1 3")] // a divider counts, and shows none
    [InlineData("try{A->B: x}catch(e){A->B: y\nA->B: z}finally{A->B: w}", "1 1.1 1.2 1.3 1.4")] // sections count on
    [InlineData("if(a){A->B: x\nloop(b){B->A: y}}else{A->B: z}\nA->B: w", "1 1.1 1.2 1.2.1 1.3 2")]
    [InlineData("A->B: x\nref(Other,A,B)", "1 2")]
    public void Numbers_FollowTheNestingOfStatements(string body, string expected) => Assert.Equal(expected, Numbers("zenuml\n" + body));

    [Theory]
    [InlineData("", true)]
    [InlineData("%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\n", true)]
    [InlineData("%%{init:{'zenuml':{'showSequenceNumbers':false}}}%%\n", false)]
    public void Numbers_AreShownUnlessTurnedOff(string directive, bool shown) =>
        Assert.Equal(shown ? "1 1.1 2" : "", Numbers(directive + "zenuml\nA.m(){B.n()}\nref(X,A,B)"));

    [Theory]
    [InlineData(null)]
    [InlineData(200f)]
    [InlineData(320f)]
    public void Numbers_OverlapNoTextAndStayInside(float? width) {
        const string source = "zenuml\nif(someLongCondition){Client.run(){Service.readCurrentAccount(id){\nloop(x){Store.load()\nload()}\nref(R,Store)}}}";
        GeometryLabel[] labels = Draw(source, out Vector2 size, width);
        Assert.Contains(labels, label => label.Value == "1.1.1.1.1");
        Assert.All(labels, label => Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X + 0.01f, label.Value));
        for (int i = 0; i < labels.Length; i++) {
            for (int j = 0; j < i; j++) {
                Assert.False(MathF.Abs(labels[i].Y - labels[j].Y) < 16 && labels[i].Left < labels[j].Left + labels[j].Width - 0.01f
                    && labels[j].Left < labels[i].Left + labels[i].Width - 0.01f, labels[i].Value + " / " + labels[j].Value);
            }
        }
    }

    [Fact]
    public void DeeplyNestedNumber_WrapsInsteadOfWideningAFullHost() {
        string source = "zenuml\n" + string.Concat(Enumerable.Range(0, 40).Select(index => index % 2 == 0 ? "A.m(){" : "B.n(){")) + new string('}', 40);
        GeometryLabel[] labels = Draw(source, out Vector2 size, 300);
        Assert.InRange(size.X, 1, 400);
        Assert.All(labels, label => Assert.True(label.Left + label.Width <= size.X, label.Value));
    }
}
