using Diagramma.Layout;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using System.Security.Cryptography;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialImaging.Name)]
public sealed class ClassMemberClassifierTests {
    [Theory]
    [InlineData("count$", "count", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("field*", "field", ClassMemberClassifier.Abstract, LabelDecoration.Italic)]
    [InlineData("+run()$", "+run()", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("+run()*", "+run()", ClassMemberClassifier.Abstract, LabelDecoration.Italic)]
    [InlineData("+run()$ Result", "+run() : Result", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("+run()* Result", "+run() : Result", ClassMemberClassifier.Abstract, LabelDecoration.Italic)]
    [InlineData("+run() Result$", "+run() : Result", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("+run() Result*", "+run() : Result", ClassMemberClassifier.Abstract, LabelDecoration.Italic)]
    [InlineData("+run()$ : Result", "+run() : Result", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("+run()* : Result", "+run() : Result", ClassMemberClassifier.Abstract, LabelDecoration.Italic)]
    [InlineData("+items()$ List~T~", "+items() : List<T>", ClassMemberClassifier.Static, LabelDecoration.Underline)]
    [InlineData("count&#36;", "count$", ClassMemberClassifier.None, LabelDecoration.None)]
    [InlineData("count&#42;", "count*", ClassMemberClassifier.None, LabelDecoration.None)]
    public void ClassifiedMembers_UseTypedDecorationsWithoutPrintingSyntaxMarkers(string authored, string expected, ClassMemberClassifier classifier, LabelDecoration decoration) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(authored));
        int members = 0;
        foreach (var member in document.Descendants<ClassMember>()) {
            members++;
            Assert.Equal(classifier, member.Classifier);
            Assert.Equal(authored, member.Text.ToString());
        }
        Assert.Equal(1, members);
        foreach (bool modern in new[] { false, true }) {
            Assert.True(ClassLowering.Lower(document, Options(modern), null, out var builder, out var size));
            var label = Assert.Single(builder.Labels, label => label.Value == expected);
            Assert.Equal(decoration, label.Decoration & (LabelDecoration.Underline | LabelDecoration.Italic));
            var scene = builder.Build(size.X, size.Y);
            Assert.Equal("A\n" + expected, Assert.Single(scene.Parts).Text);
            var svg = System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            var text = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == expected);
            Assert.Equal((decoration & LabelDecoration.Italic) != 0 ? "italic" : null, (string?)text.Attribute("font-style"));
            Assert.Equal((decoration & LabelDecoration.Underline) != 0 ? "underline" : null, (string?)text.Attribute("text-decoration"));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateVisibleRows_RetainIndependentStylesAndSourceOrder(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source("count\ncount$\ncount*\ncount"));
        Assert.True(ClassLowering.Lower(document, Options(modern), null, out var builder, out _));
        var labels = builder.Labels.Where(label => label.Value == "count").ToArray();
        Assert.Equal(new[] { LabelDecoration.None, LabelDecoration.Underline, LabelDecoration.Italic, LabelDecoration.None }, labels.Select(label => label.Decoration & (LabelDecoration.Underline | LabelDecoration.Italic)));
        Assert.True(labels.Zip(labels.Skip(1), (first, second) => first.Y < second.Y).All(value => value));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OperationSorting_KeepsStylesOnTheirOriginalRows(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source("+run()$\nfield\n+abstract()*\nlast$"));
        Assert.True(ClassLowering.Lower(document, Options(modern), null, out var builder, out _));
        var rows = builder.Labels.Where(label => label.Value != "A").ToArray();
        Assert.Equal(new[] { "field", "last", "+run()", "+abstract()" }, rows.Select(label => label.Value));
        Assert.Equal(new[] { LabelDecoration.None, LabelDecoration.Underline, LabelDecoration.Underline, LabelDecoration.Italic }, rows.Select(label => label.Decoration & (LabelDecoration.Underline | LabelDecoration.Italic)));
    }

    [Theory]
    [InlineData("+run()$ Result", "+run() : Result")]
    [InlineData("+run()* Result", "+run() : Result")]
    public void HostBudget_CountsDisplayedTextAfterRemovingTheClassifier(string authored, string expected) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source(authored));
        Assert.Null(MermaidDiagram.Arrange(document, Options(false) with { MaxLabelLength = expected.Length - 1 }));
        var error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
        Assert.Equal(authored, document.Text(error.Span).ToString());
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(false) with { MaxLabelLength = expected.Length }));
        Assert.Equal("A\n" + expected, Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedClassifiedMethods_KeepDecorationOnEveryContinuation(bool modern) {
        string parameters = string.Join(',', Enumerable.Repeat("parameter", 65));
        using var context = new MermaidParserContext();
        var document = context.Parse(Source("+run(" + parameters + ")$ Result"));
        var options = Options(modern) with { AvailableWidth = 160 };
        Assert.True(ClassLowering.Lower(document, options, null, out var builder, out var size));
        var rows = builder.Labels.Where(label => label.Value != "A").ToArray();
        Assert.True(rows.Length > 2);
        Assert.All(rows, label => {
            Assert.True((label.Decoration & LabelDecoration.Underline) != 0);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
        });
        Assert.Equal(("+run(" + parameters + ") : Result").Replace(" ", "", StringComparison.Ordinal), string.Concat(rows.Select(label => label.Value)).Replace(" ", "", StringComparison.Ordinal));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ClassifierDecorations_MergeWithTheClassStyle() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Source("count$\nplain") + "\nstyle A font-weight:bold,font-style:italic");
        Assert.True(ClassLowering.Lower(document, Options(false), null, out var builder, out _));
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline, Assert.Single(builder.Labels, label => label.Value == "count").Decoration);
        Assert.Equal(LabelDecoration.Bold | LabelDecoration.Italic, Assert.Single(builder.Labels, label => label.Value == "plain").Decoration);
    }

    [Fact]
    public void CellClassifierText_RemainsUnchanged() {
        var scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Source("count$\n+run()$ Result"), new TextLayoutOptions { Width = 100 }));
        Assert.Contains("count$", scene.ToText());
        Assert.Contains("+run()$ : Result", scene.ToText());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ClassifierDecorations_ReachCpuPaintingWithoutChangingTheText(bool modern, bool abstractMember) {
        string marker = abstractMember ? "*" : "$";
        var classified = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source("count" + marker), Options(modern)));
        var plain = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source("count"), Options(modern)));
        Assert.Equal(Assert.Single(plain.Parts).Text, Assert.Single(classified.Parts).Text);
        var actualRaster = new RgbaRaster();
        var plainRaster = new RgbaRaster();
        var options = new RasterOptions { Labels = RasterLabels.Bake };
        classified.Rasterize(actualRaster, options);
        plain.Rasterize(plainRaster, options);
        Assert.Equal((plainRaster.Width, plainRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.False(SHA256.HashData(plainRaster.Pixels.Span).AsSpan().SequenceEqual(SHA256.HashData(actualRaster.Pixels.Span)));
    }

    private static string Source(string members) => "classDiagram\nclass A {\n" + members + "\n}";
    private static PixelLayoutOptions Options(bool modern) => new() { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
}
