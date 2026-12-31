using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlEmptyFrameBoundsTests {
    [Theory]
    [InlineData("Owner.run(){Store.open(){if(ready){}}}", "Store", "Owner")]
    [InlineData("Owner.run(){if(ready){}}", "Owner", "Left")]
    [InlineData("Owner.run(){Owner.again(){if(ready){}}}", "Owner", "Left")]
    [InlineData("Owner.run(){new Store(){if(ready){}}}", "Store", "Owner")]
    [InlineData("Owner.run(){Store.open(){if(ready)", "Store", "Owner")]
    public void EmptyNestedFrames_UseTheirActiveCallerAndOriginalSource(string body, string caller, string before) {
        string source = "zenuml\nLeft\nOwner\nStore\nRight\n" + body;
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            foreach (int width in new[] { 300, 600 }) {
                PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }));
                int frame = Find(scene, part => part.Kind == ScenePartKind.Group && part.Text == "alt [if ready]");
                (Vector2 min, Vector2 max) = scene.PartBounds(frame);
                (Vector2 callerMin, Vector2 callerMax) = scene.PartBounds(Find(scene, part => part.Id == caller));
                (Vector2 beforeMin, Vector2 beforeMax) = scene.PartBounds(Find(scene, part => part.Id == before));
                Assert.True(min.X > (beforeMin.X + beforeMax.X) / 2, "An empty nested frame must not span unrelated earlier lifelines.");
                float callerX = (callerMin.X + callerMax.X) / 2;
                Assert.InRange(callerX, min.X, max.X);
                Assert.Equal(frame, scene.HitTest(new Vector2(min.X + 2, min.Y + 2), 0));
                SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[frame].SourceSpan);
                Assert.Equal(body.EndsWith("if(ready)", StringComparison.Ordinal) ? "if(ready)" : "if(ready){}", document.Text(span).ToString());
                Assert.True(document.SourceText.SequenceEqual(source));
            }
        }
    }

    [Theory]
    [InlineData("if(outer){while(ready){}}")]
    [InlineData("if(outer){section \"A long <b>caption</b> that needs measured room\" {}}")]
    [InlineData("if(outer){}else if(aLongConditionThatNeedsMeasuredRoom){}")]
    public void NestedEmptyFrames_ContainTheirCaptionsAndChildren(string frameBody) {
        string source = "zenuml\nLeft\nOwner\nStore\nRight\nOwner.run(){Store.open(){" + frameBody + "}}";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            foreach (int width in new[] { 300, 600 }) {
                Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = width }, null, out PixelSceneBuilder? drawing, out Vector2 size));
                PixelScene scene = drawing.Build(size.X, size.Y);
                int outer = Find(scene, part => part.Kind == ScenePartKind.Group && part.Text == "alt [if outer]");
                (Vector2 min, Vector2 max) = scene.PartBounds(outer);
                (Vector2 ownerMin, Vector2 ownerMax) = scene.PartBounds(Find(scene, part => part.Id == "Owner"));
                Assert.True(min.X > (ownerMin.X + ownerMax.X) / 2);
                foreach (GeometryLabel label in drawing.Labels) {
                    if (label.Y <= min.Y || label.Y >= max.Y)
                        continue;
                    Assert.True(label.Left >= min.X && label.Left + label.Width <= max.X, "Frame captions must fit inside the frame.");
                }
                for (int child = 0; child < scene.Parts.Count; child++) {
                    if (child == outer || scene.Parts[child].Kind != ScenePartKind.Group || scene.Parts[child].Text == "External caller")
                        continue;
                    (Vector2 childMin, Vector2 childMax) = scene.PartBounds(child);
                    Assert.True(childMin.X >= min.X && childMax.X <= max.X && childMin.Y >= min.Y && childMax.Y <= max.Y);
                }
                Assert.True(max.X <= size.X);
            }
        }
    }

    [Fact]
    public void EmptyFrames_ContainDeepSelfCallActivations() {
        string source = "zenuml\nLeft\nOwner\nRight\n" + string.Concat(Enumerable.Repeat("Owner.again(){", 16))
            + "if(ready){}" + new string('}', 16);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        (Vector2 min, Vector2 max) = scene.PartBounds(Find(scene, part => part.Kind == ScenePartKind.Group && part.Text == "alt [if ready]"));
        (Vector2 callerMin, Vector2 callerMax) = scene.PartBounds(Find(scene, part => part.Id == "Owner"));
        float activation = ((callerMin.X + callerMax.X) / 2) + (15 * 5);
        Assert.True(min.X <= activation - 5 && max.X >= activation + 5);
    }

    [Fact]
    public void EmptyRootFrames_KeepTheirDiagramScope() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("zenuml\nLeft\nOwner\nStore\nRight\nif(ready){}"));
        (Vector2 min, Vector2 max) = scene.PartBounds(Find(scene, part => part.Kind == ScenePartKind.Group && part.Text == "alt [if ready]"));
        (Vector2 first, Vector2 _) = scene.PartBounds(Find(scene, part => part.Id == "Left"));
        (Vector2 _, Vector2 last) = scene.PartBounds(Find(scene, part => part.Id == "Right"));
        Assert.True(min.X <= first.X && max.X >= last.X);
    }

    private static int Find(PixelScene scene, Func<ScenePart, bool> predicate) =>
        Enumerable.Range(0, scene.Parts.Count).Single(index => predicate(scene.Parts[index]));
}
