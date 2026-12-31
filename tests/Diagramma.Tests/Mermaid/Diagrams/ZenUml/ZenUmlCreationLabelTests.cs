using System.Numerics;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>Creations as Mermaid 13 draws them: a dashed open arrow labelled with the arguments or <c>create</c>.</summary>
public sealed class ZenUmlCreationLabelTests {
    private static PixelScene Arrange(string body) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\n" + body));

    [Theory]
    [InlineData("new A1()", "«create»")]
    [InlineData("new A1", "«create»")]
    [InlineData("new A1( )", "«create»")]
    [InlineData("new A2(with, parameters)", "«with, parameters»")]
    [InlineData("x = new A1()", "«create»|x")]
    [InlineData("x = new A1(a){B.m()}", "«a»|m()|x")]
    [InlineData("A.m(){new B(1)\nnew B()}", "m()|«1»|«create»")]
    [InlineData("A.m(){new A()}", "m()|«create»")]
    public void Label_ShowsTheArgumentsOrCreate(string body, string expected) =>
        Assert.Equal(expected, string.Join('|', Arrange(body).Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text)));

    [Fact]
    public void Creation_IsDashedWithAnOpenHead() {
        string call = SvgEncoder.EncodeToString(Arrange("@Starter(U)\nA.m()"), new RasterOptions());
        string creation = SvgEncoder.EncodeToString(Arrange("@Starter(U)\nnew A()"), new RasterOptions());
        Assert.Equal(Count(call, "stroke-dasharray=\"5 5") + 1, Count(creation, "stroke-dasharray="));
        Assert.Equal(1, Count(creation, "stroke-dasharray=\"6 4"));
        Assert.Equal(2, Count(call, "<polygon")); // the full head, filled and outlined
        Assert.Equal(0, Count(creation, "<polygon"));
        Assert.Equal(Count(call, "<polyline") + 1, Count(creation, "<polyline"));
    }

    [Fact]
    public void ExternalCaller_IsDrawnAsAnUnnamedActor() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nnew A1()", ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Equal(["1", "A1", "«create»"], drawing.Labels.Select(label => label.Value).Order(StringComparer.Ordinal));
        PixelScene scene = drawing.Build(size.X, size.Y);
        int caller = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Text == "External caller");
        Assert.Equal(caller, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge).From);
        (Vector2 min, Vector2 max) = scene.PartBounds(caller);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("<circle", svg, StringComparison.Ordinal); // the head
        Assert.DoesNotMatch("<circle[^>]*fill=\"#", svg); // not a filled dot
        Assert.True(max.X - min.X >= 32 && max.Y - min.Y >= 32);
    }

    private static int Count(string text, string part) => Regex.Count(text, Regex.Escape(part));
}
