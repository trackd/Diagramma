using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Xunit;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

/// <summary>An event model under <c>layout: swimlane</c>: its lanes, turned titles and frames in columns, as Mermaid 13.0.0 draws them.</summary>
public sealed class EventModelingSwimlaneTests {
    private const string Swimlane = "%%{init: {\"layout\": \"swimlane\"}}%%\n";
    private const string Translation = "eventmodeling\ntf 01 ui CartScreen\ntf 02 cmd AddItem\ntf 03 evt ItemAdded\ntf 04 rmo CartItems ->> 03\ntf 05 evt AccountingItemAdded\n";
    private const string Dense = "eventmodeling\ntf 01 cmd Start\ntf 02 evt Started ->> 01\ntf 03 evt Continued ->> 02\ntf 04 evt Finished ->> 03 ->> 02\ntf 05 rmo Status ->> 04 ->> 02\n"
        + "tf 06 ui Screen ->> 05 ->> 06\ntf 07 cmd Retry ->> 06\nrf 08 evt Retried ->> 07\ntf 09 rmo Again\n";

    // Mermaid 13.0.0's own boxes, from the corner of the first lane.
    [Theory]
    [InlineData(Translation, new[] { 51, 36, 56.4f, 201.74f, 52.55f, 400.56f, 234.9f, 201.74f, 196.76f, 400.56f })]
    [InlineData(Dense, new[] { 66, 203.8f, 66, 373.5f, 214.73f, 373.5f, 367.27f, 373.5f, 367.27f, 203.8f, 367.27f, 36, 517.91f, 203.8f, 517.91f, 373.5f, 668.54f, 203.8f })]
    public void Frames_StandAsInMermaid13(string source, float[] corners) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Swimlane + source);
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (Vector2 Min, Vector2 Max)[] boxes = Boxes(scene);
        Assert.Equal(corners.Length, boxes.Length * 2);
        for (int i = 0; i < boxes.Length; i++) {
            Vector2 at = boxes[i].Min - new Vector2(30);
            Assert.True(MathF.Abs(at.X - corners[i * 2]) <= 1.5f && MathF.Abs(at.Y - corners[(i * 2) + 1]) <= 1.5f, $"frame {i + 1} is at {at}");
        }
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static found => found.Code == DiagnosticCode.SwimlaneLanesNotDrawn);
    }

    // A frame is never left of the one before it, and no relation runs through a frame that is not its own, at any width.
    [Theory]
    [InlineData(null)]
    [InlineData(500)]
    public void Time_RunsToTheRight_AndRelationsKeepOffOtherFrames(int? width) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.Parse(Swimlane + Dense), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
        (Vector2 Min, Vector2 Max)[] boxes = Boxes(scene);
        for (int i = 1; i < boxes.Length; i++)
            Assert.True(Middle(boxes[i]) >= Middle(boxes[i - 1]) - 1, $"frame {i + 1} stands before frame {i}");
        int[] parts = [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node)];
        int lines = 0;
        foreach (SceneArea area in scene.PartAreas) {
            if (!area.Line || scene.Parts[area.Part].Kind != ScenePartKind.Edge)
                continue;
            lines++;
            for (int n = 1; n < area.Points!.Length; n++) {
                Vector2 low = Vector2.Min(area.Points[n - 1], area.Points[n]), high = Vector2.Max(area.Points[n - 1], area.Points[n]);
                Assert.True(high.X - low.X < 0.1f || high.Y - low.Y < 0.1f, "a relation leans");
                for (int b = 0; b < boxes.Length; b++)
                    if (parts[b] != scene.Parts[area.Part].From && parts[b] != scene.Parts[area.Part].To)
                        Assert.False(high.X > boxes[b].Min.X + 1 && low.X < boxes[b].Max.X - 1 && high.Y > boxes[b].Min.Y + 1 && low.Y < boxes[b].Max.Y - 1, $"a relation runs through frame {b + 1}");
            }
        }
        Assert.Equal(11, lines);

        static float Middle((Vector2 Min, Vector2 Max) box) => (box.Min.X + box.Max.X) / 2;
    }

    // The lanes take the palette's slots, as a flowchart's; a colour the author gives them wins, which Mermaid's slot hides.
    [Theory]
    [InlineData("", "#fdf4ff")]
    [InlineData(", \"themeVariables\": {\"emSwimlaneBackgroundOdd\": \"#123456\"}", "#123456")]
    public void Lanes_HaveTheirTitlesTurnedAndTheirOwnColours(string more, string fill) {
        using var context = new MermaidParserContext();
        PixelScene scene = MermaidDiagram.Arrange(context.Parse("%%{init: {\"layout\": \"swimlane\"" + more + "}}%%\n" + Translation), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = new ImageRenderer().RenderSvg(scene);
        Assert.Contains(fill, svg, StringComparison.OrdinalIgnoreCase);
        XElement title = XDocument.Parse(svg).Descendants().Single(static element => element.Name.LocalName == "text" && element.Value == "Command/Read Model");
        Assert.Contains("rotate(-90", title.ToString(), StringComparison.Ordinal);
    }

    private static (Vector2 Min, Vector2 Max)[] Boxes(PixelScene scene) =>
        [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node).Select(i => scene.PartBounds(i))];
}
