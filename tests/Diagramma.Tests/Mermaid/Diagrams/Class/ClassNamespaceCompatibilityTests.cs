using System.Numerics;
using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassNamespaceCompatibilityTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Class", "namespace-compatibility.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray().Select(row => row.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void NamespaceAcceptanceAndContainment_MatchBothNativeModels(string id) {
        JsonElement row = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(row => row.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(row.GetProperty("source").GetString()!);
        Assert.Equal(!row.GetProperty("valid").GetBoolean(), document.HasErrors);
        if (document.HasErrors) {
            Assert.Null(OrNull.Arrange(document));
            return;
        }
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme })!;
            (PixelGraph.Box box, int index)[] groups = graph.Boxes.Select((box, index) => (box, index)).Where(item => item.box.IsCluster).ToArray();
            JsonElement expected = row.GetProperty("expected");
            JsonElement[] namespaces = expected.GetProperty("groups").EnumerateArray().ToArray();
            Assert.Equal(namespaces.Length, groups.Length);
            for (int index = 0; index < groups.Length; index++) {
                Assert.Equal(namespaces[index].GetProperty("label").GetString(), groups[index].box.Label);
                Assert.Equal(namespaces[index].GetProperty("parent").GetInt32(), Array.FindIndex(groups, item => item.index == groups[index].box.Parent));
            }
            foreach (JsonElement item in expected.GetProperty("classes").EnumerateArray()) {
                PixelGraph.Box box = Assert.Single(graph.Boxes, box => box.Id == item.GetProperty("id").GetString());
                Assert.Equal(item.GetProperty("parent").GetInt32(), Array.FindIndex(groups, group => group.index == box.Parent));
            }
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    // classDiagram.md's `hierarchicalNamespaces: false` example: Mermaid 13's namespaceGroups keeps the written namespaces
    // flat, each titled with its qualified name.
    [Fact]
    public void FlatNamespaces_KeepWholeNamesWithoutNesting() {
        const string source = "---\nconfig:\n  class:\n    hierarchicalNamespaces: false\n---\nclassDiagram\n"
            + "namespace Company.Engineering.Backend {\n  class Developer\n}\nnamespace Company {\n  namespace Inner {\n    class CEO\n  }\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions())!;
        PixelGraph.Box[] groups = graph.Boxes.Where(box => box.IsCluster).ToArray();
        Assert.Equal(["Company.Engineering.Backend", "Company", "Company.Inner"], groups.Select(box => box.Label));
        Assert.All(groups, box => Assert.Equal(-1, box.Parent));
        Assert.Equal("Company.Engineering.Backend", graph.Boxes[Assert.Single(graph.Boxes, box => box.Id == "Developer").Parent].Label);
        Assert.Equal("Company.Inner", graph.Boxes[Assert.Single(graph.Boxes, box => box.Id == "CEO").Parent].Label);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    // Mermaid 13 lays a namespace title out unwrapped (layout/prepare.ts groupViews, max Infinity) and the layered layout
    // widens the group to it (minW = title + padding), also when relations cross into the group under its title.
    [Fact]
    public void NamespaceTitles_AreNotBrokenAndTheGroupFitsThem() {
        const string source = "---\nconfig:\n  class:\n    hierarchicalNamespaces: false\n---\nclassDiagram\n"
            + "namespace Company.Engineering.Backend {\n  class Developer {\n    +writeCode()\n  }\n}\n"
            + "namespace Company.Engineering.Frontend {\n  class Designer\n}\n"
            + "namespace Company {\n  class CEO\n}\nCEO --> Developer : oversees\nCEO --> Designer : oversees";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme, Width = 800 })!;
            for (int index = 0; index < graph.Boxes.Count; index++) {
                PixelGraph.Box box = graph.Boxes[index];
                if (!box.IsCluster)
                    continue;
                Assert.Equal(box.Label, Assert.Single(box.Text.Lines.ToArray()).Text);
                Assert.True(graph.Graph.Items[index].Width >= box.Text.Size.X, box.Label);
            }
        }
    }

    [Theory]
    [InlineData("namespace A {}")]
    [InlineData("namespace A {\n}")]
    [InlineData("namespace A {\n%% comment\n}")]
    [InlineData("namespace A.B {}")]
    [InlineData("namespace A { namespace B {} }")]
    [InlineData("namespace A { class X }\nnamespace A[\"Last\"] {}")]
    public void EmptyDeclarations_RejectAtTheAuthoredClosingBraceAndRecover(string body) {
        string source = "classDiagram\n" + body + "\nclass Recovered";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal("}", document.Text(error.Span).ToString());
        int compact = source.IndexOf("{}", StringComparison.Ordinal);
        Assert.Equal(compact >= 0 ? compact + 1 : source.LastIndexOf('}'), error.Span.Start);
        Assert.Null(OrNull.Arrange(document));
        bool recovered = false;
        foreach (ClassNode node in document.Descendants<ClassNode>())
            recovered |= node.Id.SequenceEqual("Recovered");
        Assert.True(recovered);
    }

    [Theory]
    [InlineData("X --> Y")]
    [InlineData("X : +field")]
    [InlineData("direction LR")]
    [InlineData("style X fill:red")]
    [InlineData("classDef red fill:red")]
    [InlineData("click X href \"/x\"")]
    [InlineData("<<service>> X")]
    [InlineData("X")]
    [InlineData("accTitle: Title")]
    [InlineData("accDescr: Description")]
    [InlineData("accDescr {\nDescription\n}")]
    public void NamespaceBodies_RejectRootStatementsWithoutChangingScopeOrCreatingPhantomNodes(string statement) {
        string source = "classDiagram\nnamespace N {\nclass Valid\n" + statement + "\nclass Recovered\n}\nclass Outside";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnexpectedToken, error.Code);
        Assert.Equal(statement, document.Text(error.Span).ToString());
        ClassNamespace group = default;
        foreach (ClassNamespace value in document.Descendants<ClassNamespace>())
            group = value;
        foreach (ClassDeclaration declaration in document.Descendants<ClassDeclaration>())
            Assert.Equal(declaration.Id.SequenceEqual("Outside") ? SyntaxKind.ClassDiagram : SyntaxKind.ClassNamespace, declaration.Node.Parent.Kind);
        foreach (ClassNode node in document.Descendants<ClassNode>())
            Assert.DoesNotContain(node.Id.ToString(), new[] { "X", "Y" });
        int groupEnd = source.IndexOf("\n}\nclass Outside", StringComparison.Ordinal) + 2;
        Assert.Equal(source[source.IndexOf("namespace", StringComparison.Ordinal)..groupEnd], group.Node.Text.ToString());
    }

    [Fact]
    public void Reparenting_LeavesAValidEmptyContainerVisibleAndPreservesBothDeclarationSpans() {
        const string first = "namespace A { class X }";
        const string second = "namespace B { class X }";
        const string source = "classDiagram\n" + first + "\n" + second;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, part => part.Id == "X");
        foreach (ScenePart? part in scene.Parts.Where(part => part.Kind == ScenePartKind.Group))
            Assert.Equal(part.Text == "A" ? first : second, document.Text(part.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryLongNamespaceNames_WrapAtHostWidthWithoutChangingTextOrSource(bool modern) {
        string name = new('N', 100);
        string source = "classDiagram\nnamespace " + name + " { class X }";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // Only the host's width breaks a title: Mermaid 13 lays it out on one line, whatever the wrapping width.
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 160, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? whole, out _));
        Assert.Equal(name, Assert.Single(whole.Labels, label => label.Value != "X").Value);
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { Width = 200, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value != "X").ToArray();
        Assert.True(labels.Length > 1);
        Assert.All(labels, label => Assert.InRange(label.Width, 0, 160.1f));
        Assert.Equal(name, string.Concat(labels.Select(label => label.Value)));
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal(name, group.Text);
        Assert.Equal(source[13..], document.Text(group.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RejectedMultilineMetadata_KeepsTheUnclosedNamespaceRangeAndAllowsParserReuse() {
        const string statement = "accDescr {\nDescription\n}";
        const string body = "namespace N {\n" + statement;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.Equal(2, document.Diagnostics.Length);
        Diagnostic scope = Assert.Single(document.Diagnostics.ToArray(), error => error.Code == DiagnosticCode.UnclosedBlock);
        Assert.Equal(body, document.Text(scope.Span).ToString());
        Diagnostic metadata = Assert.Single(document.Diagnostics.ToArray(), error => error.Code == DiagnosticCode.UnexpectedToken);
        Assert.Equal(statement, document.Text(metadata.Span).ToString());
        document = context.ParseReused("classDiagram\nnamespace N { class X }");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedNamespaceGrammarValidation_DoesNotAllocate() {
        const string source = "classDiagram\nnamespace A { namespace B { class X { +field } } }\nnamespace A { class Y }";
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }
}
