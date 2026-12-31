using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlGroupLayoutTests {
    [Theory]
    [InlineData(false, 300)]
    [InlineData(true, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 600)]
    public void DisjointGroupCaptions_KeepTheirSharedHeadingRow(bool modern, int width) {
        const string source = "zenuml\ngroup First {A}\ngroup Second {B}\nA->B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
        }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel first = Assert.Single(drawing.Labels, label => label.Value == "First");
        GeometryLabel second = Assert.Single(drawing.Labels, label => label.Value == "Second");
        Assert.Equal(first.Y, second.Y);
        Assert.True(first.Left + first.Width + 8 <= second.Left);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 16)]
    [InlineData(false, 32)]
    [InlineData(true, 32)]
    public void MultilineGroupCaptions_ReserveTheirEntireMeasuredHeightAndKeepEachLineSelectable(bool modern, float fontSize) {
        const string source = "zenuml\ngroup \"First\\nlayer\" {A\nB}\ngroup \"Second\\nlayer\" {A\nB}\nA->B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Font = new LabelFont { Size = fontSize },
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] captions = drawing.Labels.Where(label => label.Value is "First" or "Second" or "layer").ToArray();
        Assert.Equal(4, captions.Length);
        Assert.True(captions[2].Y - captions[1].Y >= fontSize + 4);
        PixelScene scene = drawing.Build(size.X, size.Y);
        for (int i = 0; i < captions.Length; i++) {
            GeometryLabel label = captions[i];
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.True(hit >= 0);
            Assert.Equal(i < 2 ? "First\nlayer" : "Second\nlayer", scene.Parts[hit].Text);
            Assert.Equal(ScenePartKind.Group, scene.Parts[hit].Kind);
        }
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 16)]
    [InlineData(false, 32)]
    [InlineData(true, 32)]
    public void CoincidentGroupCaptions_UseMeasuredSeparateRowsAndSelectTheirOwnSource(bool modern, float fontSize) {
        const string source = "zenuml\ngroup First {A\nB}\ngroup Second {A\nB}\ngroup Third {A\nB}\nA->B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Font = new LabelFont { Size = fontSize },
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel[] labels = drawing.Labels.Where(label => label.Value is "First" or "Second" or "Third").ToArray();
        Assert.Equal(3, labels.Length);
        for (int i = 1; i < labels.Length; i++) {
            Assert.True(labels[i].Y - labels[i - 1].Y >= fontSize + 4,
                "Overlapping group captions need separate measured heading rows.");
        }

        PixelScene scene = drawing.Build(size.X, size.Y);
        foreach (GeometryLabel label in labels) {
            int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
            Assert.True(hit >= 0);
            Assert.Equal(ScenePartKind.Group, scene.Parts[hit].Kind);
            Assert.Equal(label.Value, scene.Parts[hit].Text);
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
            Assert.StartsWith("group " + label.Value + " {", document.Text(span).ToString(), StringComparison.Ordinal);
        }
        float bottom = labels.Max(label => label.Y + (label.FontSize / 2));
        (ScenePart part, int index) participant = Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Id == "A");
        Assert.True(scene.PartBounds(participant.index).Min.Y > bottom);
    }

    [Fact]
    public void EarlierGroupCaption_SelectsItsOwnSourceOverLaterBackground() {
        const string source = "zenuml\ngroup First {A}\nB\ngroup Second {A\nC}\nA->C: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Width = 600 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "First");
        PixelScene scene = drawing.Build(size.X, size.Y);
        int hit = scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0);
        Assert.True(hit >= 0);
        Assert.Equal("First", scene.Parts[hit].Text);
        Assert.Equal(ScenePartKind.Group, scene.Parts[hit].Kind);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void RepeatedParticipant_RemainsInsideEachDeclaredGroupWithoutChangingColumnOrder(bool modern, bool retainedMember) {
        string source = retainedMember
            ? "zenuml\ngroup First {A\nB}\nC\ngroup Second {C\nA}\nB->C: Move"
            : "zenuml\ngroup First {A}\nB\ngroup Second {A\nC}\nA->B: Read\nB->C: Load";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }));
        (ScenePart part, int index)[] groups = scene.Parts.Select((part, index) => (part, index))
            .Where(item => item.part.Kind == ScenePartKind.Group && item.part.Text is "First" or "Second").ToArray();
        Assert.Equal(2, groups.Length);
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index))
            .Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(["A", "B", "C"], nodes.Select(item => item.part.Id));
        (Vector2 aMin, Vector2 aMax) = scene.PartBounds(nodes[0].index);
        (Vector2 _, Vector2 bMax) = scene.PartBounds(nodes[1].index);
        (Vector2 _, Vector2 cMax) = scene.PartBounds(nodes[2].index);
        (Vector2 firstMin, Vector2 firstMax) = scene.PartBounds(groups[0].index);
        (Vector2 secondMin, Vector2 secondMax) = scene.PartBounds(groups[1].index);
        Assert.Equal(aMin.X - 2.5f, firstMin.X, precision: 2);
        Assert.Equal((retainedMember ? bMax.X : aMax.X) + 2.5f, firstMax.X, precision: 2);
        Assert.Equal(aMin.X - 2.5f, secondMin.X, precision: 2);
        Assert.Equal(cMax.X + 2.5f, secondMax.X, precision: 2);
        Assert.All(groups, item => {
            SourceSpan span = Assert.IsType<SourceSpan>(item.part.SourceSpan);
            Assert.StartsWith("group " + item.part.Text + " {", document.Text(span).ToString(), StringComparison.Ordinal);
        });
        Assert.True(aMax.X < scene.PartBounds(nodes[1].index).Min.X);
        Assert.True(bMax.X < scene.PartBounds(nodes[2].index).Min.X);
    }
}
