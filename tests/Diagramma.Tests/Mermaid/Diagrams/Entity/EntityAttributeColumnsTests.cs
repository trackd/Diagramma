using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Parsing;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

/// <summary>Mermaid 13's er table: a column each for the type (generics as brackets), the name, the keys and the comment.</summary>
public sealed class EntityAttributeColumnsTests {
    // The type cells Mermaid 13.0.0 draws for these sources (v12's parseGenericTypes).
    [Theory]
    [InlineData("List~T~ a", "List<T>")]
    [InlineData("Map~K, V~ a", "Map<K, V>")]
    [InlineData("List~List~int~~ a", "List<List<int>>")]
    [InlineData("~a~b~ a", "~a<b>")]
    [InlineData("a~b,c~d a", "a<b,c>d")]
    [InlineData("a~b~c~ a", "a<b~c>")]
    public void GenericTypes_AreDrawnWithBrackets(string attribute, string type) {
        string source = "erDiagram\nCAR {\n  " + attribute + "\n}";
        Assert.Equal(type, Assert.Single(Rows(source, DiagramTheme.Default))[0]);
        Assert.Equal(type, Rows(source, DiagramTheme.Classic)[0][0]);
        Assert.Contains(MermaidDiagram.Arrange(source).Parts, part => part.Text == "CAR\n" + type + " a");
        // The terminal draws the type in its own column, as Mermaid 13's text output does.
        Assert.Contains("│ " + type + " │ a │", MermaidDiagram.ArrangeText(source)!.ToText(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("List~List~int~~", "List<List<int>>")]
    [InlineData("Map~K, V~", "Map<K, V>")]
    [InlineData("~a~b~", "~a<b>")]
    [InlineData("a~b,c~d", "a<b,c>d")]
    [InlineData("a~b,c~d,e~f~", "a<b,c>d,e<f>")]
    [InlineData("~", "~")]
    [InlineData("plain", "plain")]
    public void GenericTypes_FollowParseGenericTypes(string text, string expected) => Assert.Equal(expected, GenericTypes.Format(text));

    [Fact]
    public void KeysAndComment_TakeColumnsOfTheirOwn() {
        var rows = Rows("erDiagram\nCAR {\n  string name PK, FK \"the comment\"\n  int x\n}", DiagramTheme.Default);
        Assert.Equal([["string", "name", "PK,FK", "the comment"], ["int", "x", "", ""]], rows);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyColumns_TakeNoRoom(bool modern) {
        // No row has keys: the comment column follows the name, as in Mermaid 13.
        var (labels, width) = Draw("erDiagram\nC {\n  int a\n  string b \"c\"\n}", modern ? DiagramTheme.Default : DiagramTheme.Classic);
        float name = labels.Single(label => label.Value == "b").Left, comment = labels.Single(label => label.Value == "c").Left;
        Assert.True(comment > name);
        Assert.True(comment - name < 60, $"{name} {comment} {width}");
    }

    [Fact]
    public void Cells_StartAPaddingIntoTheirColumn() {
        // Mermaid 13.0.0 draws this entity 139.01 px wide with its cells at 15.0 (type), 79.23 (name) and 117.02 (comment).
        var (labels, width) = Draw("erDiagram\nC {\n  int a\n  string b \"c\"\n}", DiagramTheme.Default);
        float left = labels.Single(label => label.Value == "int").Left - 15;
        Assert.Equal(139.01, width, 0.05);
        Assert.Equal(15, labels.Single(label => label.Value == "string").Left - left, 0.05);
        Assert.Equal(79.23, labels.Single(label => label.Value == "a").Left - left, 0.05);
        Assert.Equal(79.23, labels.Single(label => label.Value == "b").Left - left, 0.05);
        Assert.Equal(117.02, labels.Single(label => label.Value == "c").Left - left, 0.05);
    }

    [Theory]
    [InlineData("first<br/>second line")]
    [InlineData("<br/>first <br><br/> second line<br/>")]
    [InlineData("first\nsecond line")]
    public void ACommentOnTwoLines_MakesItsRowAsHighAsBoth(string comment) {
        // Mermaid 13.0.0 draws this entity 200.5 px high: rows of 62.2 and twice 46.1 px. The comment's lines are centred on each
        // other, 16.1 px apart, and the other cells of the row stand between them.
        string source = $"erDiagram\nA {{\n string name PK \"{comment}\"\n int age\n string x \"one\"\n}}";
        var (labels, width) = Draw(source, DiagramTheme.Default);
        GeometryLabel first = labels.Single(label => label.Value == "first"), second = labels.Single(label => label.Value == "second line");
        GeometryLabel name = labels.Single(label => label.Value == "name"), age = labels.Single(label => label.Value == "age");
        Assert.Equal(278.73, width, 0.05);
        Assert.Equal(200.5, Height(source), 0.05);
        Assert.Equal(first.Left + (first.Width / 2), second.Left + (second.Width / 2), 0.05);
        Assert.Equal(16.1, second.Y - first.Y, 0.05);
        Assert.Equal((first.Y + second.Y) / 2, name.Y, 0.05);
        Assert.Equal((62.2 + 46.1) / 2, age.Y - name.Y, 0.05);
    }

    [Fact]
    public void AStyledCommentOnTwoLines_KeepsItsStyle() {
        var (labels, _) = Draw("---\nconfig:\n  markdownAlwaysOn: true\n---\nerDiagram\nA {\n string name \"plain<br/>and **bold**\"\n}", DiagramTheme.Default);
        Assert.NotEqual(0, (int)(labels.Single(label => label.Value == "bold").Decoration & LabelDecoration.Bold));
        Assert.True(labels.Single(label => label.Value == "plain").Y < labels.Single(label => label.Value == "bold").Y);
    }

    private static float Height(string source) {
        using var context = new MermaidParserContext();
        return EntityLowering.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })!.Boxes[0].Size.Y;
    }

    private static List<string[]> Rows(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var graph = EntityLowering.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme });
        Assert.False(document.HasErrors);
        return Assert.Single(graph!.Boxes[0].Sections);
    }

    private static (GeometryLabel[] Labels, float Width) Draw(string source, DiagramTheme theme) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.True(EntityLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out var drawing, out _));
        var graph = EntityLowering.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme })!;
        return ([.. drawing.Labels], graph.Boxes[0].Size.X);
    }
}
