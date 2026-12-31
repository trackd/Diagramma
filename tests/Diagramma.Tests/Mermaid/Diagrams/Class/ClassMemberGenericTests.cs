using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassMemberGenericTests {
    [Theory]
    [InlineData("List~List~int~~ values", "List<List<int>> values")]
    [InlineData("+matrix() List~List~int~~", "+matrix() : List<List<int>>")]
    [InlineData("+send(List~List~int~~ values) List~List~T~~", "+send(List<List<int>> values) : List<List<T>>")]
    [InlineData("+find~T~(List~U~ first) List~V~", "+find<T>(List<U> first) : List<V>")]
    [InlineData("+send(List~T~ first, List~U~ second) Map~K,V~", "+send(List<T> first, List<U> second) : Map<K,V>")]
    [InlineData("Map~K, V~ values", "Map<K, V> values")]
    [InlineData("List~T field", "List~T field")]
    [InlineData("List~T~U~ value", "List<T~U> value")]
    [InlineData("~List~List~T~~ values", "~List<List<T>> values")]
    [InlineData("List&#126;T&#126; field", "List~T~ field")]
    [InlineData("List~T&#126;U~ field", "List<T~U> field")]
    [InlineData("List~br~ values", "List<br> values")]
    [InlineData("List~b~ values", "List<b> values")]
    [InlineData("<b>List~T~</b> values", "List<T> values")]
    [InlineData("+get(List~T~ x)$ : List~U~", "+get(List<T> x) : List<U>")]
    [InlineData("+get(List~T~ x) List~U~*", "+get(List<T> x) : List<U>")]
    [InlineData("+get() List~T", "+get() : List~T")]
    [InlineData("Map~A,B,C~ value", "Map~A,B,C~ value")]
    [InlineData("List~~ value", "List<> value")]
    [InlineData("&amp;~T~ field", "&<T> field")]
    [InlineData("Unknown~&#128512;~ value", "Unknown<\U0001F600> value")]
    public void MemberGenerics_StayScopedNestedAndLiteralWhereUnmatched(string authored, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(authored));
        Assert.False(document.HasErrors);
        foreach (bool modern in new[] { false, true }) {
            // Keep this formatting check independent of the narrow-width wrapping policy.
            Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, WrapWidth = 1024 }, null, out PixelSceneBuilder? builder, out Vector2 size));
            Assert.Equal("A\n" + expected, Assert.Single(builder.Build(size.X, size.Y).Parts).Text);
            Assert.Contains(builder.Labels, label => label.Value == expected);
        }
        int members = 0;
        foreach (ClassMember member in document.Descendants<ClassMember>()) {
            members++;
            Assert.Equal(authored, member.Text.ToString());
        }
        Assert.Equal(1, members);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("List~List~T~~ values", "List<List<T>> values")]
    [InlineData("+get(List~T~ x)$ List~U~", "+get(List<T> x) : List<U>")]
    public void NestedGenericBudgets_CountDisplayTextAndPreserveRetriableSpans(string authored, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(authored));
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length - 1 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(authored, document.Text(error.Span).ToString());
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = expected.Length }));
        Assert.Equal("A\n" + expected, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OverlappingMalformedCommaGroups_DoNotDiscardEarlierText() {
        const string authored = "A~B,C~D,E~";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(authored));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        string text = Assert.Single(scene.Parts).Text[2..];
        Assert.Equal("A<B,C>D,E~", text);
        Assert.Equal(authored, text.Replace('<', '~').Replace('>', '~'));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PooledFormatting_PreservesLongNestedSignaturesAndClassifierFlags() {
        string parameters = string.Join(',', Enumerable.Repeat("List~List~T~~ value", 120));
        string expectedParameters = string.Join(',', Enumerable.Repeat("List<List<T>> value", 120));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("+get(" + parameters + ")$ List~T~"));
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Equal("A\n+get(" + expectedParameters + ") : List<T>", Assert.Single(builder.Build(size.X, size.Y).Parts).Text);
        Assert.All(builder.Labels.Where(label => label.Value != "A"), label => Assert.True((label.Decoration & LabelDecoration.Underline) != 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void CellGenericFormatting_IsThatOfPixels() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Source("List~List~int~~ values"), new TextLayoutOptions { Width = 100 }));
        Assert.Contains("List<List<int>> values", scene.ToText());
        // Mermaid 13 draws a type that is not closed as it is written.
        Assert.Contains("List~unbalanced", Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Source("List~unbalanced"), new TextLayoutOptions { Width = 100 })).ToText());
    }

    internal static string Source(string member) => "classDiagram\nclass A {\n" + member + "\n}";
}
