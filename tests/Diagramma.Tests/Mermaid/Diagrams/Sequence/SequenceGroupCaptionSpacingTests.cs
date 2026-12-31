using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceGroupCaptionSpacingTests {
    [Theory]
    [InlineData(false, false, 300)]
    [InlineData(false, false, 600)]
    [InlineData(false, true, 300)]
    [InlineData(false, true, 600)]
    [InlineData(true, false, 300)]
    [InlineData(true, false, 600)]
    [InlineData(true, true, 300)]
    [InlineData(true, true, 600)]
    public void AdjacentGroupCaptions_ReserveMeasuredRoomBeforeColumnPlacement(bool modern, bool multiple, int width) {
        const string firstTitle = "Backend request processing and validation";
        const string secondTitle = "Persistent storage services and reporting";
        string source = "sequenceDiagram\nbox " + firstTitle + "\nparticipant A\n"
            + (multiple ? "participant B\n" : "")
            + "end\nbox " + secondTitle + "\nparticipant C\n"
            + (multiple ? "participant D\n" : "")
            + "end\nA->>C: Read\nC-->>A: Result";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        int[] groups = Enumerable.Range(0, scene.Parts.Count)
            .Where(index => scene.Parts[index].Kind == ScenePartKind.Group).ToArray();
        Assert.Equal(2, groups.Length);
        (Vector2 Min, Vector2 Max) first = scene.PartBounds(groups[0]);
        (Vector2 Min, Vector2 Max) second = scene.PartBounds(groups[1]);
        Assert.True(first.Max.X + 1 <= second.Min.X, $"Groups overlap: {first.Max.X} / {second.Min.X}");
        foreach (int index in groups) {
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
            GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == scene.Parts[index].Text);
            Assert.True(label.Left >= bounds.Min.X);
            Assert.True(label.Left + label.Width <= bounds.Max.X);
            Assert.InRange(bounds.Min.X, 0, size.X);
            Assert.InRange(bounds.Max.X, bounds.Min.X, size.X);
            Assert.True(scene.Parts[index].SourceSpan.HasValue);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
