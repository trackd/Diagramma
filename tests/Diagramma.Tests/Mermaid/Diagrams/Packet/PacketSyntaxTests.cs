using Diagramma.Layout;
using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

public sealed class PacketSyntaxTests {
    /// <summary>
    /// The canvas ends one row gap under the last row, with or without a title, as Mermaid 13's packet layout has it
    /// (layout/invariants.ts: paddingY, then each row and paddingY, then the title's row height).
    /// </summary>
    [Theory]
    [InlineData("packet\n  0-7: \"a\"\n  +8: \"b\"", 1026, 62)]
    [InlineData("packet\n0: \"a\nb\"\n1: 'c\n\nd'\n2: \"e\\rf\"", 1026, 62)]
    [InlineData("---\nconfig:\n  packet:\n    bitsPerRow: 16\n    showBits: false\n---\npacket\n  0-7: \"a\"\n  8-23: \"b\"", 514, 79)]
    [InlineData("packet\n  title TCP\n  0-15: \"Source Port\"\n  16-31: \"Destination Port\"\n  32-63: \"Sequence Number\"\n  64-67: \"Off\"\n  68: \"x\"", 1026, 188)]
    public void Canvas_IsMermaid13s(string source, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((width, height), scene.GetSize());
    }

    /// <summary>A field too narrow for its label has its own reference, in one character for the first 64 fields and more past them.</summary>
    [Theory]
    [InlineData(0, "A")]
    [InlineData(63, "/")]
    [InlineData(64, "AA")]
    [InlineData(65, "AB")]
    [InlineData(4_159, "//")]
    [InlineData(4_160, "AAA")]
    [InlineData(9_999, "BbP")]
    public void Reference_IsUniquePastSixtyFourFields(int index, string expected) =>
        Assert.Equal(expected, Diagramma.Mermaid.Diagrams.Packet.PacketLowering.Reference(index));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NarrowFields_PastSixtyFour_AreReferencedInTwoCharacters(bool pixels) {
        string source = "packet\n" + string.Join('\n', Enumerable.Range(0, 100).Select(i => "+1: \"a label too long for one bit\""));
        string drawn = pixels
            ? FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)), new RasterOptions())
            : Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(new MermaidParserContext().Parse(source), new TextLayoutOptions { Width = 120 })).ToText(Diagramma.Rendering.CellCharset.Unicode);
        Assert.Contains("AA: 64-64 a label too long for one bit", drawn, StringComparison.Ordinal);
        Assert.Contains("Aj: 99-99 a label too long for one bit", drawn, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every field counts against the node limit, Mermaid 13's 10,000 by default and the host's in pixels (limits.spec.ts): more
    /// than 64 fields draw in text and in pixels, and the error is at the first field over the limit.
    /// </summary>
    [Theory]
    [InlineData(true, 100, 0, -1)]
    [InlineData(false, 100, 0, -1)]
    [InlineData(false, 1_000, 0, -1)]
    [InlineData(true, 100, 99, 99)]
    public void Fields_CountAgainstTheNodeLimit(bool pixels, int count, int maxNodes, int offending) {
        string[] lines = [.. Enumerable.Range(0, count).Select(i => "+1: \"f" + i.ToString(CultureInfo.InvariantCulture) + "\"")];
        string source = "packet\n" + string.Join('\n', lines);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        object? drawn = pixels
            ? MermaidDiagram.Arrange(document, maxNodes > 0 ? new PixelLayoutOptions { MaxNodes = maxNodes } : new PixelLayoutOptions())
            : MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 120 });
        Diagnostic[] errors = [.. document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Error)];
        if (offending < 0) {
            Assert.Empty(errors);
            Assert.NotNull(drawn);
            return;
        }
        Assert.Null(drawn);
        Diagnostic error = Assert.Single(errors);
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Equal("packet\n".Length + lines.Take(offending).Sum(line => line.Length + 1), error.Span.Start);
    }

    [Fact]
    public void Mermaid13_PaintsPastelSeparatedFieldsAndClassicThemesTheirOneFill() {
        const string source = "packet\n0-7: \"First\"\n8-15: \"Second\"";
        string Render(DiagramTheme theme) => FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement[] fields = XDocument.Parse(Render(DiagramTheme.Default)).Descendants(svg + "rect")
            .Where(rect => (string?)rect.Attribute("fill") is "#fdf4ff" or "#f0fdfa").ToArray();
        Assert.Equal(2, fields.Length);
        float right = float.Parse(fields[0].Attribute("x")!.Value, CultureInfo.InvariantCulture) + float.Parse(fields[0].Attribute("width")!.Value, CultureInfo.InvariantCulture);
        float next = float.Parse(fields[1].Attribute("x")!.Value, CultureInfo.InvariantCulture);
        Assert.Equal(5, next - right, 2);
        Assert.All(fields, rect => Assert.Null(rect.Attribute("fill-opacity")));
        // The classic themes draw every field in Mermaid's one #efefef fill (diagram-packet theme/table.ts LIGHT).
        Assert.Contains("fill=\"#efefef\"", Render(DiagramTheme.Classic));
    }

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static PacketDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<PacketDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_ResolvesAbsoluteAndRelativeRanges() {
        const string source = "packet-beta\ntitle TCP\n0-15: \"Source Port\"\n16-31: \"Destination Port\" %% c\n+32: \"Sequence: number\"\n64: \"Flag\"";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PacketDiagram diagram = Diagram(document);
        Assert.True(diagram.IsBeta);
        Assert.Contains(PacketParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.PacketField, SyntaxKind.PacketField, SyntaxKind.PacketField, SyntaxKind.PacketField], Kinds(diagram.Node));
        Assert.Equal("TCP", All<Title>(document).Single().Text.ToString());
        List<PacketField> fields = All<PacketField>(document);
        Assert.Equal([(0, 15), (16, 31), (32, 63), (64, 64)], fields.Select(field => (field.Start, field.End)));
        Assert.Equal([false, false, true, false], fields.Select(field => field.IsRelative));
        Assert.Equal(32, fields[2].Bits);
        Assert.Equal("+32", Text(document, fields[2].BoundsSpan));
        Assert.Equal("Sequence: number", fields[2].Label.ToString());
        Assert.Equal("16-31: \"Destination Port\"", fields[1].Node.Text.ToString());
    }

    [Theory]
    [InlineData("packet 0: \"a\"", "a")]
    [InlineData("packet-beta0: \"a\"", "a")]
    [InlineData("packet%%c\n0: \"a\"", "a")]
    [InlineData("packet title x\n0: \"a\"", "a")]
    [InlineData("packet\n0\t-\t10\t:\t\"a\"", "a")]
    [InlineData("packet\n+ 8 : \"a\"", "a")]
    [InlineData("packet\n0: \"a\nb\"", "a\nb")]
    [InlineData("packet\n0: \"a\"\n---\nx: 1\n---\n1: \"b\"", "a|b")]
    [InlineData("packet accDescr{x}\n0: \"a\"", "a")]
    [InlineData("packet\ntitle\n0: \"a\"", "a")]
    public void FieldsFollowMermaidsTokens_NotLines(string source, string labels) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Codes(document));
        Assert.Equal(labels.Split('|'), All<PacketField>(document).Select(field => field.Label.ToString()));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Theory]
    [InlineData("packet\n10.5: \"a\"")]
    [InlineData("packet\n0: \"a\"\n2: \"b\"")]
    public void OutsideMermaidsGrammar_IsAnError(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity is DiagnosticSeverity.Error);
    }

    [Theory]
    // Mermaid counts a field's bits before reading the rest of it, so the next field starts after them.
    [InlineData("packet\n0 \"a\"", DiagnosticCode.InvalidField, 1)]
    [InlineData("packet\n0: a", DiagnosticCode.InvalidField, 1)]
    [InlineData("packet\n: \"a\"", DiagnosticCode.InvalidField, 0)]
    [InlineData("packet\nx: \"a\"", DiagnosticCode.InvalidField, 0)]
    [InlineData("packet\n8.5: \"a\"", DiagnosticCode.InvalidValue, 0)]
    [InlineData("packet\n+0: \"a\"", DiagnosticCode.InvalidValue, 0)]
    [InlineData("packet\n3-1: \"a\"", DiagnosticCode.InvalidRange, 4)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code, int next) {
        using MermaidDocument document = new MermaidParserContext().Parse(source + $"\n{next}: \"later\"", PacketParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("later", All<PacketField>(document).Single().Label.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Overlap_IsReportedOnTheLaterField() {
        using MermaidDocument document = new MermaidParserContext().Parse("packet\n0-7: \"a\"\n7: \"b\"\n+8: \"c\"", PacketParser.Instance);
        Assert.Equal(DiagnosticCode.InvalidRange, Assert.Single(Codes(document)));
        Assert.Equal([(0, 7), (8, 15)], All<PacketField>(document).Select(field => (field.Start, field.End)));
    }

    [Theory]
    [InlineData("packet\ntitle T", 80, DiagnosticCode.EmptyDiagram)]
    [InlineData("packet\n0: \"a\"", 10, DiagnosticCode.LayoutFailed)]
    public void Lowering_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source, PacketParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(PacketLowering.Lower(document, width, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("packet\ntitle Big\n");
        for (int i = 0; i < 100; i++)
            if (i % 2 == 0)
                builder.Append(CultureInfo.InvariantCulture, $"{i * 8}-{i * 8 + 7}: \"Field {i}\"\n");
            else
                builder.Append(CultureInfo.InvariantCulture, $"+8: \"Field {i}\"\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.Parse(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
        MermaidDocument document = context.Parse(source);
        Assert.Equal(799, All<PacketField>(document)[^1].End);
    }

    [Fact]
    public void LabelOfSeveralLines_GrowsItsRowAndMovesTheRowsBelow() {
        // Mermaid 13 (diagram-packet layout/layout.ts, D740): a row is as tall as its tallest label, and the rows below
        // move down by what it grew.
        static Dictionary<string, float> Ys(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(XName.Get("text", "http://www.w3.org/2000/svg"))
                .GroupBy(text => text.Value).ToDictionary(group => group.Key, group => float.Parse(group.First().Attribute("y")!.Value, CultureInfo.InvariantCulture));
        }
        Dictionary<string, float> one = Ys("packet\n0-31: \"One\"\n32-63: \"Next\"");
        Dictionary<string, float> three = Ys("packet\n0-31: \"One<br>Two<br>Three\"\n32-63: \"Next\"");
        Assert.True(three["Two"] > three["One"] && three["Three"] > three["Two"]);
        // Three 12 px lines of 1.15 em (41.4) in a 32 px row: the rows below move down 9.4.
        Assert.True(three["Next"] - one["Next"] > 9);
    }
}
