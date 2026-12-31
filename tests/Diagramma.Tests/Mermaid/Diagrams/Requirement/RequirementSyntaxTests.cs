using Diagramma.Mermaid;
using System.Globalization;
using System.Text;

namespace Diagramma.Tests.Mermaid.Diagrams.Requirement;

public sealed class RequirementSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static RequirementDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<RequirementDiagram>() : default;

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
    public void Tree_HoldsDefinitionsFieldsAndRelationships() {
        const string source = "requirementDiagram\ndirection LR\nrequirement \"test req\":::hot {\n  id: 1\n  text: \"the: text\"\n  Risk: High\n  verifyMethod: test\n}\nelement e {\n  type: simulation\n  docRef: reqs/e\n}\ne - satisfies -> \"test req\"\n\"test req\" <- copies - e\nclassDef hot fill:#f00";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        RequirementDiagram diagram = Diagram(document);
        Assert.Equal("requirementDiagram", Text(document, diagram.KeywordSpan));
        Assert.Contains(RequirementParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.RequirementDirection, SyntaxKind.RequirementDefinition, SyntaxKind.RequirementDefinition, SyntaxKind.RequirementRelationship, SyntaxKind.RequirementRelationship, SyntaxKind.StyleClassDefinition], Kinds(diagram.Node));
        Assert.Equal("LR", All<RequirementDirection>(document).Single().Value.ToString());
        List<RequirementDefinition> definitions = All<RequirementDefinition>(document);
        Assert.Equal([RequirementKind.Requirement, RequirementKind.Element], definitions.Select(definition => definition.Kind));
        Assert.Equal(["test req", "e"], definitions.Select(definition => definition.Name.ToString()));
        Assert.Equal(TextForm.Quoted, definitions[0].NameForm);
        Assert.True(definitions[0].IsClosed);
        Assert.Equal("hot", Text(document, definitions[0].ClassSpan));
        Assert.StartsWith("requirement", definitions[0].Node.Text.ToString(), StringComparison.Ordinal);
        Assert.EndsWith("}", definitions[0].Node.Text.ToString(), StringComparison.Ordinal);
        Assert.True(diagram.TryFindDefinition("e", out RequirementDefinition e));
        Assert.True(e.IsElement);
        List<RequirementField> fields = All<RequirementField>(document);
        Assert.Equal([RequirementFieldKind.Id, RequirementFieldKind.Text, RequirementFieldKind.Risk, RequirementFieldKind.VerifyMethod, RequirementFieldKind.Type, RequirementFieldKind.DocRef], fields.Select(field => field.Kind));
        Assert.Equal(["1", "the: text", "High", "test", "simulation", "reqs/e"], fields.Select(field => field.Value.ToString()));
        Assert.Equal(TextForm.Quoted, fields[1].ValueForm);
        Assert.Equal(definitions[0].Node, fields[0].Node.Parent);
        List<RequirementRelationship> relationships = All<RequirementRelationship>(document);
        Assert.Equal([RequirementRelationKind.Satisfies, RequirementRelationKind.Copies], relationships.Select(relationship => relationship.Kind));
        Assert.All(relationships, relationship => Assert.Equal("e", relationship.From.ToString()));
        Assert.All(relationships, relationship => Assert.Equal("test req", relationship.To.ToString()));
        Assert.Equal([false, true], relationships.Select(relationship => relationship.IsReversed));
        Assert.NotNull(MermaidDiagram.ArrangeText(source));
    }

    [Theory]
    [InlineData("requirementDiagram\nrequirement a {\nnocolon\n}", DiagnosticCode.InvalidAttribute)]
    [InlineData("requirementDiagram\nrequirement a {\ntype: x\n}", DiagnosticCode.InvalidAttribute)]
    [InlineData("requirementDiagram\nrequirement a {\nrisk: extreme\n}", DiagnosticCode.InvalidValue)]
    [InlineData("requirementDiagram\nrequirement a {\nverifymethod: guess\n}", DiagnosticCode.InvalidValue)]
    [InlineData("requirementDiagram\nrequirement \"\" {\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("requirementDiagram\nrequirement a {\ntext: \"\"\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("requirementDiagram\nrequirement a {\ntext: high quality\n}", DiagnosticCode.UnexpectedToken)]
    [InlineData("requirementDiagram\ntitle x", DiagnosticCode.UnexpectedToken)]
    [InlineData("requirementDiagram\nstyle a fill:50%", DiagnosticCode.UnexpectedToken)]
    [InlineData("requirementDiagram\ndirection LR x", DiagnosticCode.InvalidDirection)]
    [InlineData("requirementDiagram\na - likes -> b", DiagnosticCode.InvalidEdge)]
    [InlineData("requirementDiagram\na -> b", DiagnosticCode.InvalidEdge)]
    [InlineData("requirementDiagram\na satisfies b", DiagnosticCode.InvalidEdge)]
    [InlineData("requirementDiagram\na - traces -> element", DiagnosticCode.InvalidEdge)]
    public void MalformedStatements_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nrequirement later {\n}", RequirementParser.Instance);
        Assert.Equal(code, Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Code);
        Assert.Equal("later", All<RequirementDefinition>(document).Last().Name.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("element a {\ndocRef: renderer-help\n}", DiagnosticCode.UnexpectedToken, "-")]
    [InlineData("element a {\ntype: a-b\n}", DiagnosticCode.UnexpectedToken, "-")]
    [InlineData("requirement r {\ntext: one, two\n}", DiagnosticCode.UnexpectedToken, ",")]
    [InlineData("requirement r {\ntext: a=b\n}", DiagnosticCode.UnexpectedToken, "=")]
    [InlineData("requirement r {\nid: R-1\n}", DiagnosticCode.UnexpectedToken, "-")]
    [InlineData("element a {\ndocRef: http://x\n}", DiagnosticCode.UnexpectedToken, ":")]
    [InlineData("element a {\ndocRef: a->b\n}", DiagnosticCode.UnexpectedToken, "->")]
    [InlineData("element a {\ndocRef: /a\n}", DiagnosticCode.UnexpectedToken, "/")]
    [InlineData("element a {\ndocRef: test\n}", DiagnosticCode.UnexpectedToken, "test")]
    [InlineData("requirement a-b {\n}", DiagnosticCode.UnexpectedToken, "-")]
    [InlineData("element a-b {\n}", DiagnosticCode.UnexpectedToken, "-")]
    [InlineData("a-b - traces -> c", DiagnosticCode.InvalidEdge, "b - traces -> c")]
    [InlineData("a - traces -> c-d", DiagnosticCode.UnexpectedToken, "-")]
    public void UnquotedNamesAndValues_EndAsInMermaidAndTheErrorSaysToQuote(string statement, DiagnosticCode code, string at) {
        using MermaidDocument document = new MermaidParserContext().ParseReused("requirementDiagram\n" + statement, RequirementParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(code, diagnostic.Code);
        Assert.StartsWith(Text(document, diagnostic.Span), at, StringComparison.Ordinal);
        Assert.Contains("in quotes", diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("docRef: \"renderer-help\"", "renderer-help")]
    [InlineData("docRef: a#b%c.d/e(f);g", "a#b%c.d/e(f);g")]
    [InlineData("docRef: a}b", "a}b")]
    [InlineData("docRef: reqs/test  ", "reqs/test")]
    public void Values_AreReadAsInMermaid(string field, string value) {
        using MermaidDocument document = Parse("requirementDiagram\nelement a {\n" + field + "\n}");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(value, Assert.Single(All<RequirementField>(document)).Value.ToString());
    }

    [Theory]
    [InlineData("element a {\ndocRef:\n}")]
    [InlineData("element a {\ndocRef: \"a\" b\n}")]
    public void OtherFieldErrors_DoNotAskForQuotes(string statement) {
        using MermaidDocument document = new MermaidParserContext().ParseReused("requirementDiagram\n" + statement, RequirementParser.Instance);
        Assert.DoesNotContain("in quotes", Assert.Single(document.Diagnostics.ToArray()).Message, StringComparison.Ordinal);
    }

    /// <summary>13.0.0 reads only <c>useMaxWidth</c> and <c>curve</c>: v12's box keys change nothing, and a key of another type warns.</summary>
    [Theory]
    [InlineData("rect_fill: '#f00'", null)]
    [InlineData("rect_min_width: 400", null)]
    [InlineData("rect_min_height: 400", null)]
    [InlineData("rect_padding: 40", null)]
    [InlineData("rect_border_size: 5", null)]
    [InlineData("rect_border_color: '#0f0'", null)]
    [InlineData("text_color: '#f00'", null)]
    [InlineData("line_height: 40", null)]
    [InlineData("fontSize: 30", null)]
    [InlineData("useMaxWidth: null", null)]
    [InlineData("nodeSpacing: 100", DiagnosticCode.ConfigUnknownKey)]
    [InlineData("curve: nope", DiagnosticCode.NotRendered)]
    public void Configuration_OnlyWidthAndCurveCount(string setting, DiagnosticCode? code) {
        const string body = "requirementDiagram\nrequirement alpha {\nid: 1\ntext: some text\n}\nelement beta {\ntype: sim\n}\nbeta - satisfies -> alpha\n";
        string plain = Svg(body, out _);
        Assert.Equal(plain, Svg("---\nconfig:\n  requirement:\n    " + setting + "\n---\n" + body, out Diagnostic[] diagnostics));
        Assert.Equal(code is { } expected ? [expected] : [], diagnostics.Select(static diagnostic => diagnostic.Code));

        static string Svg(string source, out Diagnostic[] diagnostics) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            diagnostics = document.Diagnostics.ToArray();
            return FlatSvg.EncodeToString(scene, new RasterOptions());
        }
    }

    [Fact]
    public void UnclosedDefinition_IsReportedAtItsBrace() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("requirementDiagram\nrequirement a {\ntext: x", RequirementParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnclosedBlock, diagnostic.Code);
        Assert.Equal("{", Text(document, diagnostic.Span)); // Mermaid's UNCLOSED_BLOCK
        Assert.False(All<RequirementDefinition>(document).Single().IsClosed);
    }

    [Theory]
    [InlineData("requirementDiagram", 80, DiagnosticCode.EmptyDiagram)]
    [InlineData("requirementDiagram\nrequirement a {\ntext: \"&#7;\"\n}", 80, DiagnosticCode.InvalidLabelText)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, RequirementParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(RequirementLayout.Arrange(document, width, out _));
        Assert.Equal(code, Assert.Single(Codes(document).Where(static found => found is not (DiagnosticCode.StylePropertyDropped or DiagnosticCode.StyleValueDropped))));
    }

    [Fact]
    public void Layout_LimitsDefinitionsToItsOwnCap() {
        string source = "requirementDiagram\n" + string.Concat(Enumerable.Range(0, RequirementLayout.MaxDefinitions + 1).Select(i => $"requirement r{i} {{\n}}\n"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, RequirementParser.Instance);
        Assert.False(RequirementLayout.Arrange(document, 240, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ClassShorthand_AppliesTheClass() {
        TextScene? scene = MermaidDiagram.ArrangeText("requirementDiagram\nrequirement a:::hot {\n}\nclassDef hot fill:#ff0000");
        Assert.NotNull(scene);
        Assert.Equal(TextColor.FromRgb(0xff0000), scene.Shapes.Span[0].Style.Fill);
    }

    /// <summary>
    /// A requirement and an element of one name (13.0.0, diagram-requirement parser/parse.spec.ts "keeps both boxes of a shared name"):
    /// both are drawn; relations, <c>style</c> and <c>class</c> reach the requirement, or the element while no requirement of the
    /// name is defined yet, in pixels under every layout and in text.
    /// </summary>
    [Theory]
    [InlineData("element a {\n}\nrequirement a {\n}\nstyle a fill:red", 0xff0000, null)]
    [InlineData("requirement a {\n}\nelement a {\n}\nclassDef c fill:red\na:::c", 0xff0000, null)]
    [InlineData("element a {\n}\nstyle a fill:red\nrequirement a {\n}\nclassDef c fill:lime\nclass a c", 0x00ff00, 0xff0000)]
    [InlineData("element a:::c {\n}\nrequirement a {\n}\nclassDef c fill:lime", null, 0x00ff00)]
    public void Mermaid13_ASharedName_ReachesTheRequirement(string body, int? requirement, int? element) {
        string source = "requirementDiagram\n" + body + "\nelement b {\n}\nb - traces -> a\n";
        foreach (string layout in (string[])["dagre", "grid", "swimlane", "tidy-tree"]) {
            using MermaidDocument document = Parse($"---\nconfig:\n  layout: {layout}\n---\n" + source);
            string? caption = null;
            var graph = RequirementLayout.Arrange(document, ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), ref caption);
            Assert.NotNull(graph);
            Assert.Equal([requirement, element, null], graph.Boxes.Select(static box => box.Style.Fill.IsDefault ? (int?)null : box.Style.Fill.Rgb));
            ScenePart relation = Assert.Single(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document.SourceText.ToString(), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).Parts.ToArray(), static part => part.Kind == ScenePartKind.Edge);
            Assert.Equal((2, 0), (relation.From, relation.To));
        }
        TextScene? scene = MermaidDiagram.ArrangeText(source);
        Assert.NotNull(scene);
        TextColor Fill(int? color) => color is { } rgb ? TextColor.FromRgb(rgb) : default;
        Assert.Equal(new[] { Fill(requirement).Rgb, Fill(element).Rgb, -1 }.Order(), scene.Shapes.ToArray().Select(static shape => shape.Style.Fill.Rgb).Order());
    }

    /// <summary>13.0.0's one REQUIREMENT_SHARED_NAME warning, over the first later definition, with every pair in its related entries.</summary>
    [Fact]
    public void Mermaid13_SharedNames_AreOneWarning() {
        const string first = "requirement a {\n}", second = "element \"b\":::c {\n}";
        using MermaidDocument one = Parse("requirementDiagram\nelement a {\n}\n" + first + "\n");
        Diagnostic shared = Assert.Single(one.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.DuplicateIdentifier, first), (shared.Severity, shared.Code, Text(one, shared.Span)));
        Assert.Equal("A requirement and an element are both named \"a\": both are drawn, and relations, `style` and `class` naming \"a\" reach the requirement.", shared.Message);

        using MermaidDocument two = Parse("requirementDiagram\nelement a {\n}\n" + first + "\nrequirement b {\n}\n" + second + "\n");
        shared = Assert.Single(two.Diagnostics.ToArray());
        Assert.Equal(first, Text(two, shared.Span));
        Assert.StartsWith("2 names are each used by a requirement and an element (the first: \"a\")", shared.Message, StringComparison.Ordinal);
        Assert.Equal([first, second, "element a {\n}", "requirement b {\n}"], shared.Related.ToArray().Select(item => Text(two, item.Span)));
    }

    /// <summary>
    /// <c>requirementBorderSize</c> (diagram-requirement theme/table.ts): 1.3 in the classic family, the theme's <c>strokeWidth</c>
    /// in the redux, indigo and neo ones (2, or the author's), the author's own value over either, and an authored outline over all.
    /// </summary>
    [Theory]
    [InlineData("", 2f)]
    [InlineData("%%{init: {\"theme\": \"redux\"}}%%\n", 2f)]
    [InlineData("%%{init: {\"theme\": \"neo\", \"themeVariables\": {\"strokeWidth\": 3}}}%%\n", 3f)]
    [InlineData("%%{init: {\"theme\": \"neutral\"}}%%\n", 1.3f)]
    [InlineData("%%{init: {\"theme\": \"neutral\", \"themeVariables\": {\"strokeWidth\": 3}}}%%\n", 1.3f)]
    [InlineData("%%{init: {\"theme\": \"redux\", \"themeVariables\": {\"requirementBorderSize\": \"4px\"}}}%%\n", 4f)]
    public void BorderSize_FollowsTheFamilyAndTheAuthor(string head, float expected) {
        using MermaidDocument document = Parse(head + "requirementDiagram\nrequirement a {\n}\nelement b {\n}\nstyle b stroke-width:5px");
        string? caption = null;
        var graph = RequirementLayout.Arrange(document, ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), ref caption);
        Assert.NotNull(graph);
        Assert.Null(graph.Boxes[0].Style.StrokeWidth);
        Assert.Equal(expected * PixelScene.LinePixel, graph.OutlineWidth(0), 3);
        Assert.Equal(5 * PixelScene.LinePixel, graph.OutlineWidth(1), 3);
    }

    [Fact]
    public void Mermaid13_ReduxColorsFollowDeclarationOrderAndRespectClassStyles() {
        const string source = "requirementDiagram\nrequirement a {\n}\nelement b:::hot {\n}\nclassDef hot fill:#123456";
        using MermaidDocument document = Parse(source);
        string? caption = null;
        var graph = RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption);
        Assert.NotNull(graph);
        Assert.Equal(0xfdf4ff, graph.Boxes[0].Fill);
        Assert.Equal(0xe879f9, graph.Boxes[0].Stroke);
        Assert.Equal(0x123456, graph.Boxes[1].Fill);
        Assert.Equal(0x2dd4bf, graph.Boxes[1].Stroke);

        graph = RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption);
        Assert.NotNull(graph);
        Assert.Null(graph.Boxes[0].Fill);
    }

    [Fact]
    public void Mermaid13_RequirementBoxUsesReferenceTypographyAndCompartments() {
        const string source = "requirementDiagram\nrequirement reliable {\nid: 1\ntext: Preserve source data\nrisk: high\nverifymethod: test\n}";
        using MermaidDocument document = Parse(source);
        Assert.True(RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel kind = Assert.Single(scene.Labels, label => label.Value == "<<Requirement>>");
        GeometryLabel name = Assert.Single(scene.Labels, label => label.Value == "reliable");
        GeometryLabel field = Assert.Single(scene.Labels, label => label.Value == "ID: 1");
        Assert.Equal(14, kind.FontSize);
        Assert.Equal(LabelDecoration.None, kind.Decoration);
        Assert.Equal(LabelDecoration.Bold, name.Decoration);
        Assert.Equal(14, field.FontSize);
        PixelCommand box = Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Ink.Rgb == 0xe879f9);
        // The box holds its kind, name and fields, in that order.
        Assert.All(scene.Labels, label => Assert.InRange(label.Y, box.A.Y, box.B.Y));
        Assert.True(name.Y > kind.Y);
        Assert.True(field.Y > name.Y);
    }

    [Fact]
    public void Mermaid13_DependencyUsesDashedTrackAndOpenArrow() {
        const string source = "requirementDiagram\nrequirement a {\n}\nelement b {\n}\nb - satisfies -> a";
        using MermaidDocument document = Parse(source);
        var theme = DiagramTheme.Default with { Line = 0x123456 };
        Assert.True(RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] tracks = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier)];
        Assert.True(tracks.Length >= 2);
        GeometryLabel label = Assert.Single(scene.Labels, item => item.Value.Contains("satisfies", StringComparison.Ordinal));
        Assert.All(tracks, track => {
            Assert.Equal((10f, 7f), track.Pattern);
            Assert.True(track.Dotted);
            Assert.Equal(theme.Line, track.Ink.Rgb);
            Assert.DoesNotContain(scene.Points.Skip(track.First).Take(track.Count),
                point => point.X >= label.Left && point.X <= label.Left + label.Width
                    && MathF.Abs(point.Y - label.Y) <= label.FontSize / 2);
        });
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolyline && command.Ink.Rgb == theme.Line);
        Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.FillPolygon);

        // Mermaid 13 draws one requirement geometry in every theme, and without one: the same open arrow on a dashed track.
        Assert.True(RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder plain, out _));
        Assert.DoesNotContain(plain.Commands, command => command.Kind == PixelCommandKind.FillPolygon);
        Assert.All(plain.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier), track => Assert.Equal((10f, 7f), track.Pattern));
    }

    [Fact]
    public void Mermaid13_ContainsUsesCircledPlusAtSource() {
        const string source = "requirementDiagram\nrequirement a {\n}\nrequirement b {\n}\na - contains -> b";
        using MermaidDocument document = Parse(source);
        Assert.True(RequirementLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeEllipse);
        Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.FillPolygon);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeBezier && !command.Dotted);
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("requirementDiagram\nclassDef c fill:#123456\n");
        for (int i = 0; i < 20; i++) {
            builder.Append(CultureInfo.InvariantCulture, $"requirement r{i}:::c {{\n  id: {i}\n  text: \"requirement {i}\"\n  risk: high\n  verifymethod: test\n}}\n");
            builder.Append(CultureInfo.InvariantCulture, $"element e{i} {{\n  type: simulation\n}}\ne{i} - satisfies -> r{i}\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(40, All<RequirementDefinition>(document).Count);
        Assert.Equal(20, All<RequirementRelationship>(document).Count);
    }

    // Lists of over eight classes and over 64 styled boxes, as 13.0.0 reads them.
    [Theory]
    [InlineData(101, 1)]
    [InlineData(1000, 1)]
    [InlineData(1, 101)]
    public void Mermaid13_LongClassLists_AreRead(int classes, int elements) {
        string source = "requirementDiagram\n" + string.Concat(Enumerable.Range(0, elements).Select(i => $"element e{i} {{\n}}\n"))
            + $"classDef c{classes - 1} fill:#ff0000\nclass {string.Join(',', Enumerable.Range(0, elements).Select(i => "e" + i))} {string.Join(',', Enumerable.Range(0, classes).Select(i => "c" + i))}\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(elements, FlatSvg.EncodeToString(scene, new RasterOptions()).Split("fill=\"#ff0000\"").Length - 1);
        // A hundred boxes side by side are over the text's 240 columns.
        Assert.Equal(elements == 1, MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 240 }));
    }

    [Fact]
    public void AClassListOverTheStyleBudget_IsTheStyleLimit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("requirementDiagram\nelement a {\n}\nclass a c0,c1,c2,c3\n");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxStyleEntries = 4 }));
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxStyleEntries = 3 }));
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    // 13.0.0 wraps no field (diagram-requirement layout): one line, 7,075 and 21,856 px wide here.
    [Theory]
    [InlineData("x", 1000, "0 0 7075 105")]
    [InlineData("x ", 2000, "0 0 21856 105")]
    public void Mermaid13_ALongField_StaysOnOneLine(string text, int times, string view) {
        string source = "requirementDiagram\nelement a {\ntype: \"" + string.Concat(Enumerable.Repeat(text, times)) + "\"\n}\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains($"viewBox=\"{view}\"", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    // diagram-requirement render/markers.ts: a circle of radius 9 and a cross in it from side to side.
    [Fact]
    public void Contains_EndsInACrossThatReachesItsCircle() {
        using MermaidDocument document = Parse("requirementDiagram\nrequirement a {\nid: 1\n}\nrequirement b {\nid: 2\n}\na - contains -> b");
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out Diagramma.Rendering.PixelSceneBuilder scene, out _));
        var circle = Assert.Single(scene.Commands, command => command.Kind == Diagramma.Rendering.PixelCommandKind.StrokeEllipse);
        Assert.Equal(9, circle.B.X, 0.01f);
        Assert.Equal(2, scene.Commands.Count(command => command.Kind == Diagramma.Rendering.PixelCommandKind.StrokeLine
            && System.Numerics.Vector2.Distance((command.A + command.B) / 2, circle.A) < 0.01f && MathF.Abs(System.Numerics.Vector2.Distance(command.A, command.B) - 18) < 0.01f));
    }

    /// <summary>Ends on one side stand a marker's width and Mermaid's least pitch apart (<c>requirementMetrics</c>); pages of 13.0.0.</summary>
    [Theory]
    [InlineData("requirementDiagram\ndirection LR\nelement a {\n}\nrequirement b {\n}\nelement c {\n}\na - refines -> b\na - contains -> b\nb - traces -> c\na - traces -> c", 668, 130)]
    [InlineData("requirementDiagram\nrequirement n0 {\n  id: 0\n  risk: high\n}\nrequirement n1 {\n  id: 1\n  text: a longer text of the requirement\n}\nelement n2 {\n}\nrequirement n3 {\n  id: 3\n  text: x\n  risk: high\n}\nn1 <- refines - n0\nn2 - refines -> n3\nn2 - verifies -> n3\nn2 - verifies -> n3", 538, 337)]
    public void SeveralRelations_KeepTheirMarkersApart(string source, int width, int height) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string box = (string)System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox")!;
        Assert.Equal($"0 0 {width} {height}", box);
    }
}
