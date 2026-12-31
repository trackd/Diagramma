namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

public sealed class EventModelingRoutingTests {
    [Theory]
    [InlineData("adjacent", "1", "2", false)]
    [InlineData("interleaved", "2", "4", false)]
    [InlineData("skip", "1", "3", true)]
    [InlineData("self", "1", "1", true)]
    public void SameLaneLinks_RetainRequiredUnderChannelsAndSourceOwnership(string form, string from, string to, bool under) {
        string source = form switch {
            "adjacent" => "eventmodeling\ntf 1 evt Cart.Start\ntf 2 evt Cart.Next ->> 1\ntf 3 evt Cart.End ->> 2",
            "interleaved" => "eventmodeling\ntf 1 ui Cart.Browse\ntf 2 evt Cart.Start\ntf 3 ui Cart.Choose\ntf 4 evt Cart.End ->> 2",
            "skip" => "eventmodeling\ntf 1 evt Cart.Start\ntf 2 evt Cart.Next ->> 1\ntf 3 evt Cart.End ->> 1",
            _ => "eventmodeling\ntf 1 evt Cart.Start ->> 1",
        };
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        int edge = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index] is { Kind: ScenePartKind.Edge } part
            && scene.Parts[part.From].Id == from && scene.Parts[part.To].Id == to);
        var (min, max) = scene.PartBounds(edge);
        var node = scene.PartBounds(scene.Parts[edge].From);
        if (under)
            Assert.True(max.Y > node.Max.Y + 5);
        else {
            Assert.True(min.Y > node.Min.Y);
            Assert.True(max.Y < node.Max.Y);
        }
        Assert.True(max.Y < scene.GetSize().Height);
        var span = Assert.IsType<SourceSpan>(scene.Parts[edge].SourceSpan);
        Assert.InRange(span.Start, 0, source.Length);
        Assert.InRange(span.End, span.Start, source.Length);
        Assert.Contains(from, document.Text(span).ToString());
        var warnings = document.Diagnostics.ToArray();
        Assert.NotEmpty(warnings);
        Assert.All(warnings, warning => {
            Assert.Equal(DiagnosticCode.EventModelingInvalidSource, warning.Code);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.InRange(warning.Span.Start, 0, source.Length);
            Assert.InRange(warning.Span.End, warning.Span.Start, source.Length);
        });
    }
}
