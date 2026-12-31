using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4Tests {
    [Theory]
    [InlineData("C4Context")]
    [InlineData("C4Container")]
    [InlineData("C4Component")]
    [InlineData("C4Dynamic")]
    [InlineData("C4Deployment")]
    public void C4Families_PreserveAliasesDescriptionsTechnologyRelationshipsAndPresetStyles(string header) {
        TextScene scene = MermaidDiagram.ArrangeText(header + "\ntitle Banking\nPerson(user, \"Customer\", \"An account holder, with access\")\nContainer(api, \"API\", \"C#, .NET\", \"Handles requests\")\nRel(user, api, \"Uses\", \"HTTPS\")", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Contains("Banking", scene.ToText());
        Assert.Contains("C#, .NET", scene.ToText());
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Equal(2, shapes.Length);
        Assert.Equal(0x08427b, shapes[0].Style.Fill.Rgb);
        Assert.Equal(0x438dd5, shapes[1].Style.Fill.Rgb);
        Link link = Assert.Single(scene.Links.ToArray());
        Assert.Equal("user", shapes[link.From].Id);
        Assert.Equal("api", shapes[link.To].Id);
        // Mermaid numbers the relations of a C4Dynamic diagram by their order.
        Assert.Equal(header == "C4Dynamic" ? "1: Uses [HTTPS]" : "Uses [HTTPS]", link.Label);
        Assert.True(link.Directed);
        Assert.False(link.Dotted);
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void C4Boundaries_RetainMembersBidirectionalityAndDirectStyleOverrides() {
        const string source = "C4Container\nPerson(user, \"User\")\nContainer_Boundary(group, \"Service\") {\nContainer(api, \"API\", \"C#\")\nContainerDb(db, \"Data\", \"SQL\")\n}\nBiRel(user, api, \"Uses\")\nRel_R(api, db, \"Reads\")\nUpdateElementStyle(api, $bgColor=\"#123456\", $fontColor=\"white\", $borderColor=\"red\")";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 })!;
        Assert.NotNull(scene);
        SceneShape[] shapes = scene.Shapes.ToArray();
        Assert.Equal(4, shapes.Length);
        SceneShape api = Assert.Single(shapes, shape => shape.Id == "api");
        Assert.Equal(0x123456, api.Style.Fill.Rgb);
        Assert.Equal(0xffffff, api.Style.Color.Rgb);
        Assert.Equal(0xff0000, api.Style.Stroke.Rgb);
        Assert.Contains(shapes, shape => shape.Id == "db" && shape.Kind == ShapeKind.Cylinder);
        Assert.Contains(scene.Links.ToArray(), link => link.FromArrow && link.Label == "Uses");
        Assert.Contains(scene.Links.ToArray(), link => link.FromPort == 'R' && link.ToPort == 'L');
        Assert.Equal(3, scene.Arrows.Length);
    }

    [Fact]
    public void C4DeploymentAndIndexedRelations_RetainTechnologyAndDrawNoIndexOutsideDynamicDiagrams() {
        const string source = "C4Deployment\nDeployment_Node(host, \"Server\", \"Linux\") {\nContainer(api, \"API\", \".NET\")\n}\nSystem_Ext(external, \"External\")\nRelIndex(2, external, api, \"Calls\")";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 120 })!;
        Assert.NotNull(scene);
        Assert.Contains("Linux", scene.ToText());
        Assert.Equal("Calls", Assert.Single(scene.Links.ToArray()).Label);
        Assert.Equal(0x6b6b6b, Assert.Single(scene.Shapes.ToArray(), shape => shape.Id == "external").Style.Fill.Rgb);
    }

    [Theory]
    [InlineData("Person(a, \"Unclosed)")]
    [InlineData("Unknown(a, \"One\")")]
    [InlineData("System_Boundary(g, \"Group\") {\nSystem(a, \"One\")")]
    [InlineData("Person(a, \"One\")\nRel(a, missing, \"Uses\")")]
    public void InvalidOrUnsupportedC4Constructs_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("C4Context\n" + body, out _, new TextLayoutOptions { Width = 120 }));

    [Theory]
    // Mermaid 13's text reads the arguments by role, as its SVG does: a named one fills its slot, and a sprite, tags or a link
    // have no place in the drawing.
    [InlineData("Container(c, $sprite=\"users\")", "[Container]", "sprite")]
    [InlineData("Container(c, \"Api\", $tags=\"tag1,tag2\")", "Api|[Container]", "tag1")]
    [InlineData("Container(c, \"Api\", $link=\"https://example.com\")", "Api|[Container]", "example")]
    [InlineData("Person(u, \"U\", \"D\", \"sprite\")", "👤 U|[Person]|D", "sprite")]
    [InlineData("Person(u, $descr=\"D\")", "👤|[Person]|D", "descr")]
    [InlineData("Container(c, \"Api\", $descr=\"Serves\", $techn=\"C#\")", "Api|[Container: C#]|Serves", "$")]
    public void Text_ReadsNamedArgumentsByRole(string element, string expected, string absent) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\n" + element);
        string text = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode);
        Assert.Equal(expected.Split('|'), Inside(text));
        Assert.DoesNotContain(absent, text, StringComparison.Ordinal);
        // What is left out is said, and nothing fails.
        Assert.All(document.Diagnostics.ToArray(), static diagnostic => Assert.True(diagnostic is { Code: DiagnosticCode.NotRendered, Severity: DiagnosticSeverity.Info }));
        Assert.Equal(absent is not "$" and not "descr", document.Diagnostics.Length > 0);

        // The lines inside the one box, trimmed.
        static string[] Inside(string drawing) {
            return [.. drawing.Split('\n').Where(static row => row.Length > 2 && row[0] is '│' or '|').Select(static row => row[1..^1].Trim())];
        }
    }

    [Fact]
    public void Text_NamedRelationArgumentsFillTheirSlots() {
        TextScene scene = MermaidDiagram.ArrangeText("C4Context\nPerson(u, U)\nSystem(s, S)\nRel(u, s, \"Uses\", $tags=\"v1\", $techn=\"HTTPS\")")!;
        Assert.Equal("Uses [HTTPS]", Assert.Single(scene.Links.ToArray()).Label);
        Assert.DoesNotContain("v1", scene.ToText(), StringComparison.Ordinal);
    }

    [Theory]
    // A boundary's type as Mermaid 13 writes it: the written one, or its macro's.
    [InlineData("C4Context", "Boundary(b, \"B\")", "[system]")]
    [InlineData("C4Context", "Enterprise_Boundary(b, \"B\")", "[ENTERPRISE]")]
    [InlineData("C4Context", "System_Boundary(b, \"B\")", "[SYSTEM]")]
    [InlineData("C4Context", "Container_Boundary(b, \"B\")", "[CONTAINER]")]
    [InlineData("C4Context", "Boundary(b, \"B\", \"Zone\")", "[Zone]")]
    [InlineData("C4Deployment", "Deployment_Node(b, \"B\")", "[node]")]
    [InlineData("C4Deployment", "Node_L(b, \"B\")", "[node]")]
    [InlineData("C4Deployment", "Deployment_Node(b, \"B\", \"Linux\", \"Region EU\")", "[Linux]|Region EU")]
    public void Text_WritesABoundarysType(string header, string boundary, string expected) {
        foreach (CellCharset charset in (ReadOnlySpan<CellCharset>)[CellCharset.Unicode, CellCharset.Ascii]) {
            string[] rows = MermaidDiagram.ArrangeText(header + "\n" + boundary + " {\nPerson(a, \"A\")\n}")!.ToText(charset).Split('\n');
            int name = Array.FindIndex(rows, static row => row.Trim(' ', '│', '|', '┆', ':').Trim() == "B");
            Assert.True(name >= 0, string.Join('\n', rows));
            string[] lines = expected.Split('|');
            for (int i = 0; i < lines.Length; i++)
                Assert.Equal(lines[i], rows[name + 1 + i].Trim(' ', '│', '|', '┆', ':').Trim());
            Assert.DoesNotContain(rows, static row => row.Contains("Boundary]", StringComparison.Ordinal) || row.Contains("Node]", StringComparison.Ordinal));
        }
    }
}
