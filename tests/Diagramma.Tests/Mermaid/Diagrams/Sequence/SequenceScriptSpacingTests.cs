using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialAllocations.Name)]
public sealed class SequenceScriptSpacingTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImplicitSpacing_AccountsForScriptFontsAtNarrowHosts(bool superscript) {
        string tag = superscript ? "sup" : "sub";
        string statement = $"Note over A,B: X<{tag}>2</{tag}>Y";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"sequence\":{\"wrap\":true}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\n" + statement + "\nA->>B: Read");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? natural, out Vector2 naturalSize));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = 300 }, null, out PixelSceneBuilder? bounded, out Vector2 boundedSize));
        Assert.True(boundedSize.X < naturalSize.X);
        float fitted = MathF.Min(1, 300 / boundedSize.X);
        Assert.All(bounded.Labels, label => Assert.True(label.FontSize * fitted >= 8));
        GeometryLabel before = Assert.Single(natural.Labels, label => label.Value == "2");
        GeometryLabel after = Assert.Single(bounded.Labels, label => label.Value == "2");
        Assert.Equal(before.FontSize, after.FontSize);
        Assert.Equal(before.Decoration, after.Decoration);
        PixelScene scene = bounded.Build(boundedSize.X, boundedSize.Y);
        ScenePart note = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal("X2Y", note.Text);
        Assert.Equal(statement, document.Text(note.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ExplicitSpacingAndWidths_RemainAuthoritativeWithScriptNotes() {
        const string source = "%%{init:{\"sequence\":{\"wrap\":true,\"width\":180,\"actorMargin\":100,\"diagramMarginX\":50}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\nNote over A,B: X<sup>2</sup>Y\nA->>B: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? natural, out Vector2 naturalSize));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = 300 }, null, out PixelSceneBuilder? bounded, out Vector2 boundedSize));
        Assert.Equal(naturalSize, boundedSize);
        Assert.Equal(560, boundedSize.X, 3);
        Assert.Equal(Assert.Single(natural.Labels, label => label.Value == "2").FontSize,
            Assert.Single(bounded.Labels, label => label.Value == "2").FontSize);
        PixelScene scene = bounded.Build(boundedSize.X, boundedSize.Y);
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index)).Where(value => value.part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(2, nodes.Length);
        foreach ((ScenePart part, int index) node in nodes) {
            (Vector2 min, Vector2 max) = scene.PartBounds(node.index);
            Assert.Equal(180, max.X - min.X, 3);
        }
    }

    [Fact]
    public void OrdinaryStyledNotes_KeepTheirExistingImplicitSpacing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\nNote over A,B: <ins>Under</ins>\nA->>B: Read");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out Vector2 naturalSize));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = 300 }, null, out PixelSceneBuilder? bounded, out Vector2 boundedSize));
        Assert.Equal(naturalSize, boundedSize);
        Assert.Equal(450, boundedSize.X, 3);
        Assert.Contains(bounded.Labels, label => label.Value == "Under" && label.Decoration.HasFlag(LabelDecoration.Underline));
    }

    [Theory]
    [InlineData(PixelTextScript.None)]
    [InlineData(PixelTextScript.Subscript)]
    [InlineData(PixelTextScript.Superscript)]
    internal void MinimumFontSize_DoesNotAllocateOrChangeTheBaseFont(PixelTextScript script) {
        List<PixelTextLine> lines = [new([new("Base"), new("2", Script: script)])];
        var text = new PixelText(lines, new LabelFont { Size = 24 }, float.PositiveInfinity, false);
        float minimum = 0;
        Assert.Equal(0, Allocations.Measure(() => minimum = text.MinimumFontSize, warmup: 256));
        Assert.Equal(script == PixelTextScript.None ? 24 : 20, minimum);
        Assert.Equal(24, text.Font.Size);
    }
}
