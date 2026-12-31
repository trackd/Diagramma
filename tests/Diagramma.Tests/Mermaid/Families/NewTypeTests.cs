using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Diagrams.Railroad;
using System.Numerics;
using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Families;

/// <summary>Tree views, fishbone, Venn and Cynefin diagrams: their trees, and what pixel layout makes of them.</summary>
[Collection(SerialImaging.Name)]
public sealed class NewTypeTests {
    private const string Tree = "treeView-beta\n    title Project\n    app\n        src\n            index.js ## entry point\n            \"my file.ts\" :::highlight\n        package.json icon(mdi:npm) ## pack\n    docs";
    private const string Fish = "ishikawa-beta\n    Blurry Photo\n    Process\n        Out of focus\n        Shutter too slow\n            Low light\n    User\n        Shaky hands\n    Equipment";
    private const string Sets = "venn-beta\n  title Three\n  set A[\"Fast\"]\n    text a1[\"Rushed\"]\n  set B : 20\n  set \"C c\"[Cheap]: 12.5\n  union A,B[\"Dear\"] : 3\ntext A,B x2[\"both\"]\n  union A, B, \"C c\"\n  style A,B fill:#ff5555, color:rgb(1,2,3)\n  style B fill-opacity:0.2, stroke-width:2px";
    private const string Domains = "cynefin-beta\n title Work\n complex\n  \"Discovery\" 'Culture'\n complicated\n  \"Tuning\"\n clear\n chaotic\n  \"Out\\\"age\"\n confusion\n  \"New\"\n chaotic --> complex : \"stabilize\"\n complex --> clear\n confusion --> clear";

    private const string Boxes = "treeView-beta\ntitle Files\napp/\n├── src/\n│   ├── index.js ## entry point\n│   ├── \"my file.ts\" :::highlight\n│   │\n│   └── lib/ icon(folder)\n│       └── util.ts icon(file)\n└── package.json icon(none)\nREADME";
    private const string Deep = "ishikawa\nLate\n Process\n  Planning\n   Estimates\n    No data\n     Nobody measured it before\n    Optimism\n   Scope\n  Reviews\n People\n  Training\n   Onboarding\n  Turnover\n Tools\n Suppliers with a rather long name\n  Delays\n  Quality\n   Audits\n   Contracts\n A cause with a much longer name than its bone\n  Noise\n Last";

    public static TheoryData<string> Sources => [
        Boxes, Deep,
        Tree, Fish, Sets, Domains, RailroadWardleyTests.Ebnf, RailroadWardleyTests.Abnf, RailroadWardleyTests.Peg, RailroadWardleyTests.Functions, RailroadWardleyTests.Map, "wardley-beta", "treeView-beta\na", "ishikawa\nEffect", "ishikawa\nEffect\n One", "venn-beta\nset A", "venn-beta\nset A\nset B", "cynefin-beta\nclear",
        "cynefin-beta\ncomplex --> complicated : \"a\"\ncomplicated --> complex\ncomplicated --> clear : \"a longer label\"\nclear --> complicated\nclear --> chaotic\nchaotic --> complex\ncomplex --> clear\nclear --> complex\nchaotic --> complicated\nclear --> confusion\nconfusion --> chaotic",
        "venn-beta\nset A\nset B\nset C\nset D\nset E\nunion A,B\nunion B,C\nunion C,D,E",
        "venn-beta\nset Big : 100\nset Small : 1\nunion Big,Small : 1",
    ];

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)];

    private static PixelScene Arrange(string source) {
        PixelScene? scene = MermaidDiagram.Arrange(source);
        Assert.NotNull(scene);
        return scene;
    }

    private static string[] Told(PixelScene scene) => [.. Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe)];

    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string told) => scene.PartBounds(Array.IndexOf(Told(scene), told));

    // ----- trees

    [Fact]
    public void TreeViews_Nest() {
        using MermaidDocument document = Parse(Tree);
        Assert.Empty(document.Diagnostics.ToArray());
        List<TreeViewNode> nodes = All<TreeViewNode>(document);
        Assert.Equal(["app", "src", "index.js", "my file.ts", "package.json", "docs"], nodes.Select(static node => node.Name.ToString()));
        Assert.Equal(["src", "package.json"], Names(nodes[0]));
        Assert.Equal(["index.js", "my file.ts"], Names(nodes[1]));
        Assert.Equal("entry point", nodes[2].Description.ToString());
        Assert.Equal((TextForm.Quoted, false), (nodes[3].NameForm, nodes[3].HasDescription));
        Assert.Equal(("mdi:npm", "pack"), (nodes[4].Icon.ToString(), nodes[4].Description.ToString()));
        Assert.Equal("highlight", All<StyleClassReference>(document).Single().Name.ToString());
        Assert.Equal("Project", All<Title>(document).Single().Text.ToString());

        static List<string> Names(TreeViewNode node) {
            var names = new List<string>();
            foreach (TreeViewNode child in node.Nodes)
                names.Add(child.Name.ToString());
            return names;
        }
    }

    [Theory]
    [InlineData("treeView-beta\na:::b c", "a:::b c")]
    [InlineData("treeView-beta\na #b", "a #b")]
    [InlineData("treeView-beta\nmy folder/", "my folder")]
    [InlineData("treeView-beta\na ::: ", "a :::")]
    [InlineData("treeView-beta\na :::b", "a")]
    [InlineData("treeView-beta\na\t## b", "a")]
    [InlineData("treeView-beta\n'a b'", "a b")]
    public void TreeViewNames_EndWhereAnnotationsStart(string source, string names) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(names, string.Join('|', All<TreeViewNode>(document).Select(static node => node.Name.ToString())));
    }

    private static string Nested(MermaidDocument document) => string.Join(' ', All<TreeViewNode>(document).Select(static node => {
        int depth = 0;
        for (SyntaxNode up = node.Node.Parent; up.Kind == SyntaxKind.TreeViewNode; up = up.Parent)
            depth++;
        return depth.ToString(System.Globalization.CultureInfo.InvariantCulture) + node.Name.ToString() + (node.IsFolder ? "/" : string.Empty);
    }));

    [Theory]
    [InlineData(Boxes, "0app/ 1src/ 2index.js 2my file.ts 2lib/ 3util.ts 1package.json 0README")]
    [InlineData("treeView-beta\na/\n├── b\n└── c", "0a/ 1b 1c")]
    [InlineData("treeView-beta\n├── a/\n│   └── b\n└── c", "0a/ 1b 0c")]
    [InlineData("treeView-beta\na\n┣━━ b\n┃   ┗━━ c\n┗━━ d", "0a 1b 2c 1d")]
    [InlineData("treeView-beta\na\n├─ b\n│  ├─ c\n│  │  └─ d\n└─ e", "0a 1b 2c 3d 1e")]
    [InlineData("treeView-beta\na\n├── b\n│\t└── c", "0a 1b 2c")]
    [InlineData("treeView-beta\na\n│\n├── b\n│   \n└── c", "0a 1b 1c")]
    [InlineData("treeView-beta\na\n├── b\n│\u00a0\u00a0 └── c", "0a 1b 2c")]
    [InlineData("treeView-beta\n├── a\n%% why\n└── b ## Section ─ 2", "0a 0b")]
    [InlineData("treeView-beta\n/", "0/")]
    public void TreeViews_MayBeDrawnWithBoxes(string source, string nested) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(nested, Nested(document));
    }

    [Theory]
    [InlineData("treeView-beta\na\n├──\n└── b", DiagnosticCode.InvalidIdentifier)]
    [InlineData("treeView-beta\na\n├── b\n    c", DiagnosticCode.UnexpectedToken)]
    public void BrokenBoxes_AreReported(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void TreeViews_AreTheSame_HoweverTheyAreWritten() {
        const string indented = "treeView-beta\ntitle Files\napp/\n  src/\n    index.js ## entry point\n    \"my file.ts\" :::highlight\n    lib/ icon(folder)\n      util.ts icon(file)\n  package.json icon(none)\nREADME";
        Assert.Equal(FlatSvg.EncodeToString(Arrange(indented), new RasterOptions()), FlatSvg.EncodeToString(Arrange(Boxes), new RasterOptions()));
    }

    [Fact]
    public void Fishbones_Nest() {
        using MermaidDocument document = Parse(Fish);
        Assert.Empty(document.Diagnostics.ToArray());
        List<IshikawaNode> nodes = All<IshikawaNode>(document);
        Assert.Equal("Blurry Photo", nodes[0].Text.ToString());
        // A cause may be as little indented as the effect, or less.
        Assert.Equal(["Process", "User", "Equipment"], Causes(nodes[0]));
        Assert.Equal(["Out of focus", "Shutter too slow"], Causes(nodes[1]));
        Assert.Equal(["Low light"], Causes(nodes[3]));

        static List<string> Causes(IshikawaNode node) {
            var causes = new List<string>();
            foreach (IshikawaNode cause in node.Causes)
                causes.Add(cause.Text.ToString());
            return causes;
        }
    }

    [Fact]
    public void Fishbones_TakeAnyCase_AndCommentsOnLinesOfTheirOwn() {
        using MermaidDocument document = Parse("ISHIKAWA\n%% not this\nWhy 5 %% of it\n Cause");
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["Why 5 %% of it", "Cause"], All<IshikawaNode>(document).Select(static node => node.Text.ToString()));
    }

    [Fact]
    public void Mermaid13_FishboneUsesReferenceSpacingAndOutlinedCauseBoxes() {
        const string source = "ishikawa-beta\nSlow build\n Process\n  Reviews\n  Dependencies\n Tools\n  Hardware";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal("289", root.Attribute("width")!.Value);
        Assert.Equal("580", root.Attribute("height")!.Value);
        Assert.Equal(2, root.Descendants(ns + "rect").Count(rect => (string?)rect.Attribute("stroke") == "#1f2240"));
        Assert.All(root.Descendants(ns + "text"), text => Assert.Equal("14", text.Attribute("font-size")!.Value));
        Assert.Equal(3, root.Descendants(ns + "line").Count(line => (string?)line.Attribute("stroke-width") == "1"));
    }

    [Fact]
    public void Mermaid13_FishboneLeafBoxDoesNotOverlapHead() {
        const string source = "ishikawa\nEffect\n First\n  One\n  Two\n  Three\n A cause with a very long label that reaches the head";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        XElement box = root.Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("stroke") == "#1f2240")
            .MaxBy(rect => float.Parse(rect.Attribute("width")!.Value, CultureInfo.InvariantCulture))!;
        XElement spine = root.Descendants(ns + "line").First();
        float right = float.Parse(box.Attribute("x")!.Value, CultureInfo.InvariantCulture) + float.Parse(box.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        float head = float.Parse(spine.Attribute("x2")!.Value, CultureInfo.InvariantCulture);
        Assert.True(right <= head + 0.01f);
    }

    [Fact]
    public void Mermaid13_FishboneNamedThemeKeepsThemeFontForCauses() {
        const string source = "%%{init: {'theme': 'forest'}}%%\nishikawa\nEffect\n Cause";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] labels = XDocument.Parse(svg).Descendants(ns + "text").ToArray();
        Assert.Equal("14", Assert.Single(labels, label => label.Value == "Effect").Attribute("font-size")!.Value);
        Assert.Equal("16", Assert.Single(labels, label => label.Value == "Cause").Attribute("font-size")!.Value);
    }

    [Fact]
    public void Venns_HaveAreasTextsAndStyles() {
        using MermaidDocument document = Parse(Sets);
        Assert.Empty(document.Diagnostics.ToArray());
        List<VennArea> areas = All<VennArea>(document);
        Assert.Equal([false, false, false, true, true], areas.Select(static area => area.IsUnion));
        Assert.Equal([null, 20, 12.5, 3, null], areas.Select(static area => area.Size));
        Assert.Equal(["A", "B", "C c", "A,B", "A,B,C c"], areas.Select(static area => Names(area.Members)));
        Assert.Equal(["Fast", "", "Cheap", "Dear", ""], areas.Select(static area => area.Label.ToString()));
        List<VennText> texts = All<VennText>(document);
        Assert.True(texts[0].TryGetArea(out VennArea owner));
        Assert.Equal("A", Names(owner.Members));
        Assert.Equal(("a1", "Rushed"), (texts[0].Id.ToString(), texts[0].Label.ToString()));
        Assert.False(texts[1].TryGetArea(out _));
        Assert.Equal(("A,B", "x2"), (Names(texts[1].Members), texts[1].Id.ToString()));
        Assert.Equal(["A,B", "B"], All<VennStyle>(document).Select(static style => Names(style.Members)));
        Assert.Equal(["fill", "color", "fill-opacity", "stroke-width"], All<StyleDeclaration>(document).Select(static declaration => declaration.Property.ToString()));

        static string Names(SyntaxChildren<VennMember> members) {
            var names = new List<string>();
            foreach (VennMember member in members)
                names.Add(member.Name.ToString());
            return string.Join(',', names);
        }
    }

    [Fact]
    public void Cynefins_HaveDomainsItemsAndTransitions() {
        using MermaidDocument document = Parse(Domains);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal([CynefinDomainKind.Complex, CynefinDomainKind.Complicated, CynefinDomainKind.Clear, CynefinDomainKind.Chaotic, CynefinDomainKind.Confusion], All<CynefinDomain>(document).Select(static domain => domain.Kind));
        Assert.Equal(["Discovery", "Culture", "Tuning", "Out\\\"age", "New"], All<CynefinItem>(document).Select(static item => item.Label.ToString()));
        Assert.Equal(TextForm.SingleQuoted, All<CynefinItem>(document)[1].LabelForm);
        Assert.Equal(CynefinDomainKind.Complex, All<CynefinItem>(document)[1].Owner.Kind);
        List<CynefinTransition> moves = All<CynefinTransition>(document);
        Assert.Equal((CynefinDomainKind.Chaotic, CynefinDomainKind.Complex, "stabilize"), (moves[0].From, moves[0].To, moves[0].Label.ToString()));
        Assert.False(moves[1].HasLabel);
    }

    [Theory]
    [InlineData("treeView-beta\n\"a", DiagnosticCode.UnterminatedString)]
    [InlineData("treeView-beta\na icon(b", DiagnosticCode.UnbalancedBracket)]
    [InlineData("venn-beta\nset", DiagnosticCode.InvalidIdentifier)]
    [InlineData("venn-beta\nset A,B", DiagnosticCode.InvalidIdentifier)]
    [InlineData("venn-beta\nset A\nunion A", DiagnosticCode.InvalidIdentifier)]
    [InlineData("venn-beta\nset A\nunion A,B", DiagnosticCode.InvalidIdentifier)]
    [InlineData("venn-beta\nset A[b", DiagnosticCode.UnbalancedBracket)]
    [InlineData("venn-beta\nset A : x", DiagnosticCode.InvalidValue)]
    [InlineData("venn-beta\nset A :", DiagnosticCode.InvalidValue)]
    [InlineData("venn-beta\nset A x", DiagnosticCode.InvalidIdentifier)]
    [InlineData("venn-beta\nset A\ntext A", DiagnosticCode.InvalidItem)]
    [InlineData("venn-beta\nset A\nstyle A", DiagnosticCode.InvalidStyle)]
    [InlineData("venn-beta\nwhat", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\nwhat", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\n\"a\"", DiagnosticCode.InvalidItem)]
    [InlineData("cynefin-beta\nclear\n\"a", DiagnosticCode.UnterminatedString)]
    [InlineData("cynefin-beta\nclear -->", DiagnosticCode.InvalidIdentifier)]
    [InlineData("cynefin-beta\nclear --> what", DiagnosticCode.InvalidIdentifier)]
    [InlineData("cynefin-beta\nclear --> complex :", DiagnosticCode.InvalidEdgeLabel)]
    [InlineData("cynefin-beta\nclear --> complex x", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnce_AndAreNotDrawn(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    [Theory]
    [InlineData("treeView-beta")]
    [InlineData("ishikawa\n")]
    [InlineData("venn-beta")]
    [InlineData("venn-beta\ntitle only")]
    public void EmptyInput_UsesEachFormatsOwnResult(string source) {
        using MermaidDocument document = Parse(source);
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        string[] expected = source == "treeView-beta" ? ["/"] : source.EndsWith("title only", StringComparison.Ordinal) ? ["only"] : [];
        Assert.Equal(expected, XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        Assert.Empty(Codes(document));
    }

    [Fact]
    public void WhatIsNotDrawn_IsSaid() {
        using MermaidDocument document = Parse("treeView-beta\na icon(x) :::other");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Equal([DiagnosticCode.NotRendered, DiagnosticCode.NotRendered], Codes(document));
        using MermaidDocument venn = new MermaidParserContext().ParseReused("venn-beta\nset A\nset B\nstyle A font-size:3\nstyle A,B fill:red\ntext A,B x");
        Assert.NotNull(MermaidDiagram.Arrange(venn));
        Assert.Equal([DiagnosticCode.NotRendered, DiagnosticCode.NotRendered, DiagnosticCode.NotRendered], Codes(venn));
        using MermaidDocument loop = new MermaidParserContext().ParseReused("cynefin-beta\nclear --> clear");
        Assert.NotNull(MermaidDiagram.Arrange(loop));
        Assert.Equal([DiagnosticCode.NotRendered], Codes(loop));
        using MermaidDocument size = new MermaidParserContext().ParseReused("venn-beta\nset A : 0");
        Assert.NotNull(MermaidDiagram.Arrange(size));
        Assert.Empty(Codes(size));
    }

    // ----- drawing

    [Theory]
    [MemberData(nameof(Sources))]
    public void EveryPart_IsInThePicture_AndFound(string source) {
        foreach (DiagramTheme? theme in new[] { null, DiagramTheme.ClassicDark }) {
            PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme });
            Assert.NotNull(scene);
            string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
            Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
            (int width, int height) = scene.GetSize();
            var found = new HashSet<int>();
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++)
                    found.Add(scene.HitTest(new Vector2(x, y)));
            }
            for (int i = 0; i < scene.Parts.Count; i++) {
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                // A union of sets that do not overlap is nowhere.
                if (min == max)
                    continue;
                Assert.True(min.X >= -1 && min.Y >= -1 && max.X <= width + 1 && max.Y <= height + 1, $"{scene.Parts[i]} at {min} to {max} is outside of {width} x {height}");
                // One set can be wholly where others are.
                if (!source.StartsWith("venn", StringComparison.Ordinal))
                    Assert.True(found.Contains(i), $"{scene.Parts[i]} is nowhere to be found");
            }
        }
    }

    /// <summary>
    /// Texts Mermaid 13 itself writes over each other: the fish's sub-cause "Shutter too slow" runs into the next cause up,
    /// "Equipment", by about 28 × 9 px in Mermaid's own drawing.
    /// </summary>
    private static readonly HashSet<(string, string)> s_mermaidOverlaps = [("Shutter too slow", "Equipment")];

    /// <summary>No two texts are written over each other, except where Mermaid 13 writes them so.</summary>
    [Theory]
    [MemberData(nameof(Sources))]
    public void Texts_DoNotOverlap(string source) {
        var labels = new Labels();
        Arrange(source).Draw(new RasterOptions(), ref labels);
        List<(Vector2 Min, Vector2 Max, string Text)> boxes = labels.Boxes!;
        for (int a = 0; a < boxes.Count; a++) {
            for (int b = a + 1; b < boxes.Count; b++) {
                if (s_mermaidOverlaps.Contains((boxes[a].Text, boxes[b].Text)) || s_mermaidOverlaps.Contains((boxes[b].Text, boxes[a].Text)))
                    continue;
                Vector2 over = Vector2.Min(boxes[a].Max, boxes[b].Max) - Vector2.Max(boxes[a].Min, boxes[b].Min);
                Assert.False(over.X > 1 && over.Y > 1, $"'{boxes[a].Text}' and '{boxes[b].Text}' overlap");
            }
        }
    }

    private struct Labels : IGeometrySink {
        public List<(Vector2 Min, Vector2 Max, string Text)>? Boxes;

        public void BeginFrame(in GeometryFrame frame) => Boxes = [];
        public readonly void EndFrame() { }
        public readonly void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) { }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) { }
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public readonly void DrawLabel(in GeometryLabel label) => Boxes!.Add((new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)), label.Value));
    }

    [Fact]
    public void TreeViews_ShowFoldersIconsAndHighlights() {
        string svg = FlatSvg.EncodeToString(Arrange(Boxes), new RasterOptions());
        Assert.Contains("#546e7a", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#ffc107", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#6a9955", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#546e7a", FlatSvg.EncodeToString(Arrange("treeView-beta\na\nb icon(none)\nc icon()"), new RasterOptions()), StringComparison.OrdinalIgnoreCase);
        // A folder that is empty is still one.
        PixelScene scene = Arrange("treeView-beta\na/\nb");
        Assert.Equal([ScenePartKind.Group, ScenePartKind.Group, ScenePartKind.Node], scene.Parts.Select(static part => part.Kind));
    }

    [Fact]
    public void TreeViews_IndentWhatIsInSomething() {
        PixelScene scene = Arrange(Tree);
        Assert.Equal(["/", "app", "src", "index.js\nentry point", "my file.ts", "package.json\npack", "docs"], Told(scene));
        Assert.Equal([ScenePartKind.Group, ScenePartKind.Group, ScenePartKind.Group, ScenePartKind.Node, ScenePartKind.Node, ScenePartKind.Node, ScenePartKind.Node], scene.Parts.Select(static part => part.Kind));
        Assert.Equal([-1, 0, 1, 2, 2, 1, 0], scene.Parts.Select(static part => part.From));
        for (int i = 1; i < scene.Parts.Count; i++)
            Assert.True(scene.PartBounds(i).Min.Y > scene.PartBounds(i - 1).Min.Y);
        Assert.True(Bounds(scene, "src").Min.X > Bounds(scene, "app").Min.X);
        // Descriptions start in one column.
        Assert.True(Bounds(scene, "index.js\nentry point").Max.X > Bounds(scene, "my file.ts").Max.X + 10);
    }

    [Fact]
    public void Mermaid13_TreeViewUsesReferenceIndentAndConnectors() {
        using MermaidDocument document = Parse("treeView-beta\nsrc\n  index.js\ndocs");
        Assert.True(TreeViewLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        GeometryLabel root = Assert.Single(scene.Labels, label => label.Value == "/");
        GeometryLabel source = Assert.Single(scene.Labels, label => label.Value == "src");
        GeometryLabel file = Assert.Single(scene.Labels, label => label.Value == "index.js");
        // Mermaid's treeView `paddingX` (5) plus half the `lineThickness` (1), then `rowIndent` (10) plus `paddingX` per level.
        Assert.Equal(5 + 0.5f, root.X, 1);
        Assert.Equal(10 + 5, source.X - root.X, 1);
        Assert.Equal(10 + 5, file.X - source.X, 1);
        // Equal rows, each taller than its text, and four of them make the height.
        float row = source.Y - root.Y;
        Assert.True(row > source.FontSize + (2 * 5), $"row {row}");
        Geometry.EquallySpaced([root.Y, source.Y, file.Y, Assert.Single(scene.Labels, label => label.Value == "docs").Y], 0.1f);
        Assert.Equal(4 * row, size.Y, 1);
        // Mermaid 13's indigo family: directory names in their own indigo, guide lines in the node border colour.
        Assert.Equal(0x2f3391, root.Color);
        Assert.Contains(scene.Commands, line => line.Kind == PixelCommandKind.StrokeLine
            && line.A == new Vector2(root.X, source.Y) && line.B == new Vector2(source.X - 5, source.Y)
            && line.Ink.Rgb == DiagramTheme.Default.NodeStroke && line.Ink.Alpha == 255);
    }

    [Fact]
    public void Mermaid13_TreeViewDrawsNoTitleAndUsesDarkThemeInk() {
        var theme = DiagramTheme.Default with { Background = 0x111111, Text = 0xeeeeee, Line = 0xaaaaaa };
        using MermaidDocument titled = Parse("treeView-beta\ntitle Project\nsrc");
        using MermaidDocument untitled = Parse("treeView-beta\nsrc");
        Assert.True(TreeViewLayout.Arrange(titled, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out Vector2 size));
        Assert.True(TreeViewLayout.Arrange(untitled, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder withoutTitle, out Vector2 untitledSize));
        // Mermaid 13 draws no tree view title (D484): the written one changes nothing drawn and stays the heading.
        Assert.DoesNotContain(scene.Labels, label => label.Value == "Project");
        Assert.Equal("Project", scene.Heading);
        Assert.Equal(untitledSize, size);
        Assert.Equal(withoutTitle.Labels.Select(label => label.Value), scene.Labels.Select(label => label.Value));
        Assert.Contains(scene.Labels, label => label.Value == "src" && label.Color == 0xeeeeee);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeLine && command.Ink.Rgb == theme.NodeStroke);
    }

    [Fact]
    public void Fishbones_LeadToTheEffect() {
        PixelScene scene = Arrange(Fish);
        (Vector2 min, Vector2 max) = Bounds(scene, "Blurry Photo");
        float spine = (min.Y + max.Y) / 2;
        // Causes alternate above and below, and everything is left of the effect.
        Assert.True(Bounds(scene, "Process").Min.Y < spine - 40);
        Assert.True(Bounds(scene, "User").Max.Y > spine + 40);
        Assert.True(Bounds(scene, "Equipment").Min.Y < spine - 40);
        Assert.True(Bounds(scene, "Out of focus").Max.Y < spine && Bounds(scene, "Shaky hands").Min.Y > spine);
        // The first two are nearest to it, and what is listed first is higher up.
        Assert.True(Bounds(scene, "Process").Min.X > Bounds(scene, "Equipment").Max.X);
        Assert.True(Bounds(scene, "Out of focus").Max.Y < Bounds(scene, "Shutter too slow").Min.Y + 30);
        for (int i = 1; i < scene.Parts.Count; i++)
            Assert.True(scene.PartBounds(i).Max.X <= min.X + 1);
        Assert.Equal(0, scene.Parts[Array.IndexOf(Told(scene), "Process")].From);
    }

    /// <summary>Each level turns: a level bone on a slanted one, and a slanted one on that.</summary>
    [Fact]
    public void Fishbones_HaveBonesOnBones() {
        PixelScene scene = Arrange(Deep);
        // Found along their bones, not only at their texts.
        foreach (string told in new[] { "Planning", "Estimates", "No data", "Onboarding" }) {
            int part = Array.IndexOf(Told(scene), told);
            Assert.True(scene.PartBounds(part).Max.X - scene.PartBounds(part).Min.X > 20);
            Assert.Contains(told, Enumerable.Range(0, 400).Select(i => scene.DescribeAt(Vector2.Lerp(scene.PartBounds(part).Min, scene.PartBounds(part).Max, i / 400f))));
        }
        Assert.Equal(Array.IndexOf(Told(scene), "Estimates"), scene.Parts[Array.IndexOf(Told(scene), "No data")].From);
    }

    private static (Vector2 Center, float Radius) Circle(PixelScene scene, int part) {
        (Vector2 min, Vector2 max) = scene.PartBounds(part);
        return ((min + max) / 2, (max.X - min.X) / 2);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.2", 51)]
    [InlineData("1", 255)]
    public void Venns_DefaultSetOpacityAndExplicitOverrides(string opacity, byte expected) {
        string source = $"venn-beta\nset A\nset B\nunion A,B\nstyle A fill-opacity:{opacity}";
        using MermaidDocument document = Parse(source);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon)];
        Assert.Equal(2, fills.Length);
        Assert.Equal(expected, fills[0].Ink.Alpha);
        Assert.Equal(26, fills[1].Ink.Alpha);
    }

    [Theory]
    [InlineData(false, 450)]
    [InlineData(true, 452.4f)]
    public void Mermaid13_VennFitsCirclesAndUsesReferenceTypography(bool titled, float expectedHeight) {
        string source = $"venn-beta\n{(titled ? "title Example\n" : "")}set A[\"First\"]\nset B[\"Second\"]\nunion A,B[\"Shared\"]\ntext A node[\"Detail\"]";
        using MermaidDocument document = Parse(source);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));

        Assert.Equal(800, size.X);
        Assert.Equal(expectedHeight, size.Y, 1);
        GeometryLabel first = Assert.Single(scene.Labels, label => label.Value == "First");
        GeometryLabel detail = Assert.Single(scene.Labels, label => label.Value == "Detail");
        Assert.Equal(24, first.FontSize);
        Assert.Equal(20, detail.FontSize);
        Assert.Equal(LabelDecoration.None, first.Decoration);
        Assert.Equal(ThemeVariables.Adjust(DiagramTheme.Default.Venn![0].Rgb, 0, lightness: -30), first.Color);
        PixelCommand[] outlines = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeEllipse)];
        Assert.Equal(2, outlines.Length);
        Assert.All(outlines, command => {
            Assert.Equal(242, command.Ink.Alpha);
            Assert.Equal(2.5f * PixelScene.LinePixel, command.Width);
            Assert.Equal(titled ? 198 : 210, command.B.X, 1);
        });
        if (titled) {
            GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Example");
            Assert.Equal(32, title.FontSize);
            Assert.Equal(LabelDecoration.None, title.Decoration);
        }
    }

    [Fact]
    public void Mermaid13_VennSetStyleColorDoesNotColorTextNodes() {
        using MermaidDocument document = Parse("venn-beta\nset A[\"Label\"]\ntext A item[\"Detail\"]\nstyle A fill:#123456,color:#abcdef");
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(0xabcdef, Assert.Single(scene.Labels, label => label.Value == "Label").Color);
        Assert.Equal(PixelScene.Foreground, Assert.Single(scene.Labels, label => label.Value == "Detail").Color);
    }

    [Fact]
    public void Venns_CycleTheVennPaletteAndFallBackToScale() {
        string source = "venn-beta\n" + string.Join('\n', Enumerable.Range(0, 9).Select(i => $"set S{i}"));
        using MermaidDocument document = Parse(source);
        var theme = DiagramTheme.Classic with { Venn = [0x123456, 0xabcdef], Scale = [0x556677] };
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon)];
        Assert.Equal(9, fills.Length);
        Assert.Equal(0x123456, fills[0].Ink.Rgb);
        Assert.Equal(0xabcdef, fills[1].Ink.Rgb);
        Assert.Equal(0x123456, fills[8].Ink.Rgb);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out scene, out _));
        fills = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon)];
        Assert.Equal(DiagramTheme.Classic.Venn![0], fills[8].Ink.Rgb);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme with { Venn = null } }, null, out scene, out _));
        Assert.All(scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon), command => Assert.Equal(0x556677, command.Ink.Rgb));
    }

    [Fact]
    public void Venns_StyledIntersectionIsOpaqueAndAboveSetStrokes() {
        const string source = "venn-beta\nset A\nset B\nunion A,B[\"Shared\"]\ntext A,B node[\"Detail\"]\nstyle A fill:#123456,stroke:#abcdef,fill-opacity:0.2\nstyle B,A fill:#ff0000,color:#00aa00";
        using MermaidDocument document = Parse(source);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] commands = [.. scene.Commands];
        PixelCommand[] fills = [.. commands.Where(command => command.Kind == PixelCommandKind.FillPolygon)];
        Assert.Equal(3, fills.Length);
        Assert.Equal(new RgbaColor(0x123456, 51), fills[0].Ink);
        Assert.Equal(new RgbaColor(0xff0000), fills[2].Ink);
        Assert.True(Array.FindLastIndex(commands, command => command.Kind == PixelCommandKind.StrokeEllipse)
            < Array.FindLastIndex(commands, command => command.Kind == PixelCommandKind.FillPolygon));
        Assert.Contains(commands, command => command.Kind == PixelCommandKind.StrokeEllipse && command.Ink.Rgb == 0xabcdef);
        Assert.Contains(scene.Labels, label => label.Value == "Shared" && label.Color == 0x00aa00);
        Assert.Contains(scene.Labels, label => label.Value == "Detail" && label.Color == PixelScene.Foreground);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("stroke:#0000ff,stroke-width:7px", 2)]
    [InlineData("fill-opacity:0.2,opacity:0", 2)]
    public void Venns_IntersectionIgnoresUnsupportedOutlineAndOpacity(string style, int diagnostics) {
        string source = $"venn-beta\nset A\nset B\nunion A,B\nstyle A,B {style}";
        using MermaidDocument document = Parse(source);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out _));
        Assert.Equal(2, scene.Commands.Count(command => command.Kind == PixelCommandKind.FillPolygon));
        Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolygon);
        Assert.Equal(Enumerable.Repeat(DiagnosticCode.NotRendered, diagnostics), Codes(document));
    }

    [Fact]
    public void Venns_IntersectionFillIsOpaqueDespiteUnsupportedOpacity() {
        const string source = "venn-beta\nset A\nset B\nunion A,B\nstyle A,B fill:#ff0000,fill-opacity:0.2";
        using MermaidDocument document = Parse(source);
        Assert.True(VennLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out _));
        PixelCommand fill = scene.Commands.Last(command => command.Kind == PixelCommandKind.FillPolygon);
        Assert.Equal(new RgbaColor(0xff0000), fill.Ink);
        Assert.Equal([DiagnosticCode.NotRendered], Codes(document));
    }

    [Fact]
    public void Venns_AreToScale() {
        PixelScene scene = Arrange("venn-beta\nset A : 40\nset B : 10\nset C : 10\nunion A,B : 4");
        (Vector2 a, float ra) = Circle(scene, 0);
        (Vector2 b, float rb) = Circle(scene, 1);
        (Vector2 c, float rc) = Circle(scene, 2);
        Assert.Equal(2, ra / rb, 1);
        Assert.Equal(rb, rc, 0);
        Assert.True(Vector2.Distance(a, c) > ra + rc && Vector2.Distance(b, c) > rb + rc);
        // The overlap, counted.
        int shared = 0, whole = 0;
        (int width, int height) = scene.GetSize();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                bool inA = Vector2.Distance(new(x, y), a) <= ra, inB = Vector2.Distance(new(x, y), b) <= rb;
                shared += inA && inB ? 1 : 0;
                whole += inB ? 1 : 0;
            }
        }
        Assert.Equal(0.4, shared / (double)whole, 1);
    }

    [Fact]
    public void Venns_FindTheInnermostOverlap() {
        PixelScene scene = Arrange("venn-beta\nset A\nset B\nset C\nunion A,B[\"ab\"]\nunion B,C\nunion A,C\nunion A,B,C[\"all\"]");
        Vector2 middle = (Circle(scene, 0).Center + Circle(scene, 1).Center + Circle(scene, 2).Center) / 3;
        Assert.Equal("all", scene.DescribeAt(middle));
        Assert.Contains("B ∩ C", Told(scene));
        Assert.Contains("ab", Told(scene));
    }

    [Fact]
    public void Cynefins_PutDomainsInTheirPlaces() {
        PixelScene scene = Arrange(Domains);
        Vector2 confusion = Circle(scene, 4).Center;
        Assert.Equal(["complex", "complicated", "clear", "chaotic", "confusion"], scene.Parts.Take(5).Select(static part => part.Id));
        Vector2[] ways = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];
        for (int i = 0; i < 4; i++) {
            Vector2 way = Circle(scene, i).Center - confusion;
            Assert.Equal(ways[i], new Vector2(MathF.Sign(way.X), MathF.Sign(way.Y)));
        }
        Assert.Contains("Out\"age", Told(scene));
        int arrow = Array.IndexOf(Told(scene), "chaotic → complex: stabilize");
        Assert.True(arrow > 0);
        Assert.Equal((3, 0), (scene.Parts[arrow].From, scene.Parts[arrow].To));
        Assert.Equal(4, scene.HitTest(confusion - new Vector2(0, Circle(scene, 4).Radius * 0.3f)));
    }

    [Fact]
    public void Mermaid13_CynefinUsesReferenceCanvasAndInteractiveParts() {
        PixelScene scene = MermaidDiagram.Arrange(Domains, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(["complex", "complicated", "clear", "chaotic", "confusion"], scene.Parts.Take(5).Select(part => part.Id));
        Assert.Equal((new Vector2(40, 40), new Vector2(440, 340)), scene.PartBounds(0));
        int node = Array.IndexOf(Told(scene), "Discovery");
        (Vector2 min, Vector2 max) = scene.PartBounds(node);
        Assert.Equal(node, scene.HitTest((min + max) / 2, 0));
        int edge = Array.IndexOf(Told(scene), "chaotic → complex: stabilize");
        Assert.Equal((3, 0), (scene.Parts[edge].From, scene.Parts[edge].To));
        Assert.Equal(4, scene.HitTest(new Vector2(390, 295), 0));
        Assert.NotEqual(4, scene.HitTest(new Vector2(555, 425), 0));
    }

    [Fact]
    public void Mermaid13_CynefinExpandsRowsForLongItemLists() {
        string source = "cynefin-beta\ncomplex\n" + string.Concat(Enumerable.Range(0, 12).Select(i => $" \"item{i}\"\n")) + "clear\n \"bottom\"";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        (Vector2 min, Vector2 max) = Bounds(scene, "item11");
        Assert.True(max.Y <= scene.PartBounds(0).Max.Y);
        Assert.Equal(Array.IndexOf(Told(scene), "item11"), scene.HitTest((min + max) / 2, 0));
        Assert.True(scene.PartBounds(2).Min.Y > 340);
    }

    [Fact]
    public void Mermaid13_CynefinPreservesAllConfusionItems() {
        const string source = "cynefin-beta\nconfusion\n \"one\" \"two\" \"three\" \"four\"";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        const string summary = "+1 more\nfour";
        Assert.Contains(summary, Told(scene));
        (Vector2 min, Vector2 max) = Bounds(scene, summary);
        Assert.Equal(Array.IndexOf(Told(scene), summary), scene.HitTest((min + max) / 2, 0));
    }

    [Fact]
    public void Mermaid13_CynefinWrappedBadgeHasFullHitArea() {
        const string label = "A deliberately long label with many words that wraps across multiple lines in the badge";
        PixelScene scene = MermaidDiagram.Arrange($"cynefin-beta\ncomplex\n \"{label}\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        int node = Array.IndexOf(Told(scene), label);
        (Vector2 min, Vector2 max) = scene.PartBounds(node);
        Assert.True(max.Y - min.Y > 26);
        Assert.Equal(node, scene.HitTest(new Vector2((min.X + max.X) / 2, min.Y + 1), 0));
        Assert.Equal(node, scene.HitTest(new Vector2((min.X + max.X) / 2, max.Y - 1), 0));
    }

    [Fact]
    public void Mermaid13_CynefinDarkThemeUsesDarkDomainPalette() {
        var theme = DiagramTheme.Default with { Background = 0x111111, Text = 0xeeeeee, Line = 0xaaaaaa };
        PixelScene scene = MermaidDiagram.Arrange("cynefin-beta\ncomplex\n \"one\"", new PixelLayoutOptions { DefaultTheme = theme });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#1b5e20", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#aaaaaa", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("#eeeeee", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Mermaid13_CynefinUsesDeterministicDashedWavyBoundaries() {
        using MermaidDocument document = Parse("cynefin-beta\ncomplex");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder first, out _));
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder second, out _));
        PixelCommand[] boundaries = [.. first.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier && command.Pattern is not null)];
        Assert.True(boundaries.Length >= 2);
        Assert.All(boundaries, boundary => {
            Assert.True(boundary.Count >= 4);
            Assert.True(boundary.Dotted);
            Assert.Equal((6f, 3f), boundary.Pattern);
            Assert.Equal(first.Points.Skip(boundary.First).Take(boundary.Count), second.Points.Skip(boundary.First).Take(boundary.Count));
        });
        Assert.Contains(boundaries, boundary => first.Points.Skip(boundary.First).Take(boundary.Count).Select(point => point.X).Distinct().Count() > 2);
        Assert.Contains(boundaries, boundary => first.Points.Skip(boundary.First).Take(boundary.Count).Select(point => point.Y).Distinct().Count() > 2);
    }

    [Fact]
    public void LabelObstacles_InterruptCurvesWithoutPaintingOverTheirBackground() {
        var scene = new PixelSceneBuilder();
        int part = scene.Part(ScenePartKind.Edge, "", "");
        GeometryLabel[] labels = [new() { Color = 0, X = 50, Y = 0, Anchor = GeometryAnchor.Middle, Width = 20, FontSize = 10, LineHeight = 10, Value = "label" }];
        Vector2[] curve = [new(0, 0), new(30, 0), new(70, 0), new(100, 0)];
        Assert.True(PixelLabelObstacles.StrokeBezier(scene, curve, labels, 2, 0, 1, part, out Vector2 tip, out Vector2 back));
        Assert.Equal(new Vector2(100, 0), tip);
        Assert.Equal(new Vector2(-1, 0), back);
        Assert.Equal(2, scene.Commands.Count);
        Assert.All(scene.Commands, command => {
            Assert.Equal(PixelCommandKind.StrokeBezier, command.Kind);
            Vector2[] points = [.. scene.Points.Skip(command.First).Take(command.Count)];
            Assert.True(points.All(point => point.X < 38) || points.All(point => point.X > 62));
        });
        PixelScene result = scene.Build(100, 20);
        Assert.Equal(part, result.HitTest(new Vector2(20, 0), 0));
        Assert.Equal(-1, result.HitTest(new Vector2(50, 0), 0));
    }

    [Fact]
    public void LabelObstacles_OmitsFullyCoveredCurves() {
        var scene = new PixelSceneBuilder();
        GeometryLabel[] labels = [new() { Color = 0, X = 5, Y = 0, Anchor = GeometryAnchor.Middle, Width = 100, FontSize = 20, LineHeight = 20, Value = "label" }];
        Vector2[] curve = [new(0, 0), new(3, 0), new(7, 0), new(10, 0)];
        Assert.False(PixelLabelObstacles.StrokeBezier(scene, curve, labels, 2, 0, 1, -1, out _, out _));
        Assert.Empty(scene.Commands);
    }

    [Fact]
    public void Mermaid13_CynefinCurvesAvoidDomainAndTransitionText() {
        using MermaidDocument document = Parse("cynefin-beta\ncomplex --> complicated : \"learn\"");
        Assert.True(CynefinLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        string[] names = ["Emergent Practices", "Good Practices", "Confusion", "Disorder", "learn"];
        GeometryLabel[] labels = [.. scene.Labels.Where(label => names.Contains(label.Value))];
        Assert.Equal(names.Length, labels.Length);
        foreach (PixelCommand command in scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier)) {
            Vector2[] points = [.. scene.Points.Skip(command.First).Take(command.Count)];
            for (int i = 0; i + 3 < points.Length; i += 3) {
                for (int sample = 0; sample <= 32; sample++) {
                    float t = sample / 32f, u = 1 - t;
                    Vector2 point = (u * u * u * points[i]) + (3 * u * u * t * points[i + 1])
                        + (3 * u * t * t * points[i + 2]) + (t * t * t * points[i + 3]);
                    Assert.All(labels, label => Assert.True(point.X < label.Left || point.X > label.Left + label.Width
                        || point.Y < label.Y - label.LineHeight / 2 || point.Y > label.Y + label.LineHeight / 2,
                        $"A curve intersects {label.Value}."));
                }
            }
        }
    }

    [Fact]
    public void TheseTypes_HaveACellLayout() {
        // Each is drawn as text as Mermaid 13 draws it (TreeViewTextOutputTests, IshikawaOutlineTests, VennTableTests, CynefinBoxesTests).
        foreach (string source in new[] { Tree, Fish, Sets, Domains }) {
            Assert.True(MermaidDiagram.TryArrangeText(source, out _));
            Assert.NotNull(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Mode = LayoutMode.Cells }));
        }
    }

    /// <summary>Whatever is left out of or doubled in a source, it is drawn or refused in words.</summary>
    [Fact]
    public void BrokenSources_DoNotThrow() {
        var random = new Random(12);
        using var context = new MermaidParserContext();
        foreach (string source in new[] { Tree, Boxes, Fish, Deep, Sets, Domains, RailroadWardleyTests.Ebnf, RailroadWardleyTests.Abnf, RailroadWardleyTests.Peg, RailroadWardleyTests.Functions, RailroadWardleyTests.Map }) {
            for (int round = 0; round < 300; round++) {
                int at = random.Next(source.Length), length = random.Next(1, 12);
                string broken = round % 2 == 0 ? source.Remove(at, Math.Min(length, source.Length - at)) : source.Insert(at, "\"[]:,#- \n├│/"[random.Next(12)].ToString());
                MermaidDocument document = context.ParseReused(broken);
                if (OrNull.Arrange(document) is null && !document.Diagnostics.IsEmpty)
                    Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            }
        }
    }

    [Fact]
    public void Parsing_AllocatesNothing() {
        using var context = new MermaidParserContext();
        Assert.Equal(0, Allocations.Measure(() => {
            context.ParseReused(Tree);
            context.ParseReused(Boxes);
            context.ParseReused(Fish);
            context.ParseReused(Sets);
            context.ParseReused(Domains);
            context.ParseReused(RailroadWardleyTests.Ebnf);
            context.ParseReused(RailroadWardleyTests.Abnf);
            context.ParseReused(RailroadWardleyTests.Peg);
            context.ParseReused(RailroadWardleyTests.Functions);
            context.ParseReused(RailroadWardleyTests.Map);
        }));
    }
}
