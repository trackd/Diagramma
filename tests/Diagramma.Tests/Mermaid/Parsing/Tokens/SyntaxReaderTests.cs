using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

public sealed class SyntaxReaderTests {
    [Theory]
    [InlineData("#quot;Hello#quot;", "\"Hello\"")]
    [InlineData("#9829; #128512;", "♥ 😀")]
    [InlineData("A #amp; B", "A & B")]
    [InlineData("&#9829; &quot;X&quot;", "♥ \"X\"")]
    [InlineData("C# and #unrecognised;", "C# and #unrecognised;")]
    public void Labels_DecodeMermaidAndHtmlEntities(string encoded, string expected) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA[\"" + encoded + "\"] --> B", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        // A label wraps between words at 15 columns; its lines, joined, are the decoded text.
        Assert.Contains(expected, string.Join(' ', scene.Labels.ToArray().Select(label => label.Text)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A -->|#27;[2J| B")]
    public void DecodedControlCharacters_CannotEnterNativeDiagramLabels(string body) => Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + body, out _, new TextLayoutOptions { Width = 100 }));

    /// <summary>Mermaid 13 reads a bracket in a link's text as text; the control character before it still must not reach a label.</summary>
    [Theory]
    [InlineData("A -- #27;[2J --> B")]
    [InlineData("A[\"#27;[2J\"]")]
    [InlineData("A -- &#27;[2J --> B")]
    public void ControlCharactersInLinkText_NeverReachALabel(string body) {
        if (!MermaidDiagram.TryArrangeText("flowchart TD\n" + body, out TextScene? scene, new TextLayoutOptions { Width = 100 }))
            return;
        Assert.DoesNotContain(scene.Labels.ToArray(), static label => label.Text.Any(char.IsControl));
        Assert.DoesNotContain('\u001b', scene.ToText());
    }

    [Theory]
    [InlineData("choice")]
    [InlineData("fork")]
    [InlineData("join")]
    public void StateStereotypes_DrawLabelledBoxesAndBothBranchEndpoints(string kind) {
        TextScene scene = MermaidDiagram.ArrangeText("stateDiagram-v2\nstate Junction <<" + kind + ">>\nA --> Junction\nJunction --> B\nJunction --> C", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        // In cells Mermaid 13 draws a choice, fork or join as a box saying which it is (diagram-state prepare.ts).
        Assert.Contains(shapes, shape => shape.Id == "Junction" && shape.Kind == ShapeKind.RoundedRectangle);
        Assert.Contains(scene.Labels.ToArray(), label => label.Text == kind + " Junction");
        Assert.Equal(3, scene.Links.Length);
        Assert.Equal(2, scene.Links.ToArray().Count(link => shapes[link.From].Id == "Junction"));
        Assert.NotEmpty(scene.Rasterize(4, 8).ToSixel());
    }
}
