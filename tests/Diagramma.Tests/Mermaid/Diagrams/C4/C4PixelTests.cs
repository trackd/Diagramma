using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4PixelTests {
    /// <summary>13.0.0 routes c4-beta <c>stepped</c> (diagram-c4/src/beta/prepare.ts).</summary>
    [Fact]
    public void C4BetaRelations_RunAtRightAngles() {
        using MermaidDocument document = SceneParser.Parse("c4-beta\nperson u \"User\"\nsoftwareSystem s \"Shop\"\nsoftwareSystem q \"Mail\"\nsoftwareSystem r \"Rates\"\nu --> s : \"Buys\"\nu --> q : \"Reads\"\nu --> r : \"Looks\"\ns --> q : \"Queues\"");
        string? caption = null;
        LayeredGraph graph = C4BetaLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!.Graph;
        int turns = 0;
        for (int e = 0; e < graph.Edges.Length; e++) {
            ReadOnlySpan<Vector2> route = graph.Route(e);
            turns += route.Length - 2;
            for (int i = 1; i < route.Length; i++)
                Assert.True(MathF.Abs(route[i].X - route[i - 1].X) < 0.01f || MathF.Abs(route[i].Y - route[i - 1].Y) < 0.01f);
        }
        Assert.True(turns >= 4);
    }

    /// <summary>A queue's near end is drawn whole (shared/src/shapes/kit.ts <c>queueRim</c>), as a database's top is.</summary>
    [Theory]
    [InlineData("SystemQueue(q, \"Bus\")", 1)]
    [InlineData("System(q, \"Bus\")", 0)]
    public void Queue_ShowsItsOpenEnd(string element, int rims) {
        using MermaidDocument document = SceneParser.Parse("C4Context\n" + element);
        PixelScene scene = SceneParser.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })!;
        string svg = new ImageRenderer().RenderSvg(scene, new ImageOptions());
        // An arc that is not closed: only the rim is.
        Assert.Equal(rims, svg.Split("<path ").Skip(1).Select(path => path[..path.IndexOf('>')]).Count(path => path.Contains(" A", StringComparison.Ordinal) && !path.Contains('Z')));
    }

    [Fact]
    public void BoundaryMetadata_ReportsUndrawnFieldsOnceWithoutShiftingVisibleRoles() {
        const string source = "C4Deployment\nDeployment_Node(host, \"Host\", \"Linux\", \"Region EU\", \"sprite\", \"tag\", \"https://example.test\") {\nContainer(app, \"Application\", \"C#\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int repeat = 0; repeat < 2; repeat++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            ScenePart boundary = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
            Assert.Equal("Host\n[Linux]\nRegion EU", boundary.Text);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
            Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
            Assert.Contains("sprite", document.Text(diagnostic.Span).ToString());
            Assert.Equal(source, document.SourceText.ToString());
        }
    }
    [Fact]
    public void Mermaid13_C4LabelsUseReferenceSectionFontsAndKeepMultilineNames() {
        const string source = "C4Container\nSystem_Boundary(bank, \"Bank\") {\nContainer(api, \"API [v1]<br>Service\", \"HTTP\", \"Two<br>lines\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null);
        PixelScene scene = drawing.Build(size.X, size.Y);

        GeometryLabel name = Assert.Single(drawing.Labels, label => label.Value == "API [v1]");
        GeometryLabel second = Assert.Single(drawing.Labels, label => label.Value == "Service");
        GeometryLabel type = Assert.Single(drawing.Labels, label => label.Value == "[Container: HTTP]");
        GeometryLabel description = Assert.Single(drawing.Labels, label => label.Value == "Two");
        GeometryLabel boundary = Assert.Single(drawing.Labels, label => label.Value == "Bank");
        GeometryLabel boundaryType = Assert.Single(drawing.Labels, label => label.Value == "[SYSTEM]");
        Assert.Equal(14, name.FontSize, 3);
        Assert.True((name.Decoration & LabelDecoration.Bold) != 0);
        Assert.True((second.Decoration & LabelDecoration.Bold) != 0);
        Assert.Equal(10.5f, type.FontSize, 3);
        Assert.Equal(11.48f, description.FontSize, 3);
        Assert.Equal(16, boundary.FontSize, 3);
        Assert.True((boundary.Decoration & LabelDecoration.Bold) != 0);
        Assert.Equal(14, boundaryType.FontSize, 3);
        Assert.True(name.Y < second.Y && second.Y < type.Y && type.Y < description.Y);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Text.Contains("API [v1]"));
    }

    [Fact]
    public void Mermaid13_QueueUsesCompactSectionHeight() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Container\nContainerQueue(q, \"Queue\")");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        // Compact: a queue is shorter than the same container drawn as a plain box.
        Assert.True(graph.Graph.Items[0].Height < C4RouterTests.Arrange("C4Container\nContainer(q, \"Queue\")").Graph.Items[0].Height);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(", \"Serves requests\"", true)]
    public void Mermaid13_ContainerHeightIncludesReferenceSectionPadding(string description, bool taller) {
        string source = $"C4Container\nContainer(api, \"API\", \"C#\"{description})";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        // Mermaid's C4 `width` (216).
        Assert.Equal(216, graph.Graph.Items[0].Width, 2);
        // A description adds its own section; without one the box keeps the plain container's height.
        float plain = C4RouterTests.Arrange("C4Container\nContainer(api, \"API\", \"C#\")").Graph.Items[0].Height;
        Assert.Equal(taller, graph.Graph.Items[0].Height > plain + 1);
        // The section padding keeps a container at least as tall as a queue holding the same name and technology.
        Assert.True(plain > C4RouterTests.Arrange("C4Container\nContainerQueue(api, \"API\", \"C#\")").Graph.Items[0].Height, "a container has a taller section than a queue");
    }

    [Fact]
    public void Mermaid13_DatabaseIncludesCylinderCapsInMinimumHeight() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Container\nContainerDb(db, \"Database\", \"SQL\")");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        // The cylinder's caps add to a plain container's minimum height.
        Assert.True(graph.Graph.Items[0].Height > C4RouterTests.Arrange("C4Container\nContainer(db, \"Database\", \"SQL\")").Graph.Items[0].Height);
    }

    [Fact]
    public void Mermaid13_BoundaryHeaderLeavesReferenceRoomForContents() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem_Boundary(g, \"Group\") {\nSystem(a, \"A\")\n}");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        // The contents start below the boundary's title, inside the boundary.
        Assert.True(graph.Graph.Items[1].Top > C4RouterTests.Title(graph, 0).Max.Y);
        Geometry.Inside(C4RouterTests.Bounds(graph.Graph.Items[1]), C4RouterTests.Bounds(graph.Graph.Items[0]));
    }

    [Fact]
    public void Mermaid13_DiagonalRelationshipsAvoidObstacles() {
        string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")\nSystem(d, \"D\")\nSystem(e, \"E\")\nSystem(f, \"F\")\nSystem(g, \"G\")\nSystem(h, \"H\")\nSystem(i, \"I\")\nSystem(j, \"J\")\nSystem(k, \"K\")\nSystem(l, \"L\")\nRel(b, e, \"Clear\")\nRel(a, l, \"Blocked\")\nRel_D(b, e, \"Port\")\nRel(b, e, \"" + string.Concat(Enumerable.Repeat("long relationship label ", 20)) + "\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Assert.Equal(2, graph.Drawn[0].Route.Length);
        Assert.NotEqual(graph.Drawn[0].Route[0].X, graph.Drawn[0].Route[1].X);
        Assert.NotEqual(graph.Drawn[0].Route[0].Y, graph.Drawn[0].Route[1].Y);
        Assert.True(graph.Drawn[1].Route.Length > 2, string.Join("; ", graph.Drawn[1].Route));
        // 13.0.0 draws Rel_D straight beside the first line, as it does Rel.
        Assert.Equal(2, graph.Drawn[2].Route.Length);
        LayeredGraph.Edge longLabel = graph.Graph.Edges[3];
        foreach (LayeredGraph.Item item in graph.Graph.Items) {
            Assert.True(longLabel.Label.X + (longLabel.LabelWidth / 2) <= item.Left || longLabel.Label.X - (longLabel.LabelWidth / 2) >= item.Right
                || longLabel.Label.Y + (longLabel.LabelHeight / 2) <= item.Top || longLabel.Label.Y - (longLabel.LabelHeight / 2) >= item.Bottom);
        }
    }

    [Fact]
    public void Mermaid13_MultilineTechnologyRetainsTypeStyleBesideASelfRelation() {
        const string source = "C4Container\nContainer(api, \"API\", \"HTTP<br>JSON\", \"Description\")\nRel(api, api, \"Calls\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        GeometryLabel firstType = Assert.Single(drawing.Labels, label => label.Value == "[Container: HTTP");
        GeometryLabel secondType = Assert.Single(drawing.Labels, label => label.Value == "JSON]");
        GeometryLabel description = Assert.Single(drawing.Labels, label => label.Value == "Description");
        Assert.Equal(10.5f, firstType.FontSize, 3);
        Assert.Equal(firstType.FontSize, secondType.FontSize, 3);
        Assert.Equal(11.48f, description.FontSize, 3);
    }

    [Theory]
    [InlineData("", 0x1f2240, 0x1f2240)]
    [InlineData("\nUpdateRelStyle(a, b, $textColor=\"#123456\", $lineColor=\"#abcdef\")", 0x123456, 0xabcdef)]
    public void Mermaid13_RelationshipLabelsUseReferenceFontAndOutlinedPatch(string style, int textColor, int strokeColor) {
        string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Uses\")" + style;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        GeometryLabel label = Assert.Single(drawing.Labels, item => item.Value == "Uses");
        Assert.Equal(12, label.FontSize, 3);
        Assert.Equal(textColor, label.Color);
        PixelCommand patch = Assert.Single(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Radius == 6);
        Assert.Equal(strokeColor, patch.Ink.Rgb);
        // The patch frames the label's line.
        Assert.True(patch.B.Y - patch.A.Y > label.FontSize, "the patch is taller than the label's text");
        Assert.InRange(label.Y, patch.A.Y, patch.B.Y);
        Assert.Equal(0.8f, patch.Width, 3);
        PixelCommand[] boxes = drawing.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Radius == 12).ToArray();
        Assert.Equal(2, boxes.Length);
        Assert.All(boxes,
            command => Assert.Equal(1.6f, command.Width, 3));
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeBezier && MathF.Abs(command.Width - 0.8f) < 0.001f);
    }

    [Theory]
    [InlineData("Person", 0x08427b)]
    [InlineData("Person_Ext", 0x686868)]
    public void Person_DrawsHeadAndLabeledBody_WithSilhouetteHitTesting(string macro, int fill) {
        string source = $"C4Context\n{macro}(user, \"Customer\", \"Account holder\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, caption);
        PixelScene scene = drawing.Build(size.X, size.Y);

        PixelCommand head = Assert.Single(drawing.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
        PixelCommand body = Assert.Single(drawing.Commands, command => command.Kind == PixelCommandKind.FillRectangle);
        Assert.Equal(fill, head.Ink.Rgb);
        Assert.Equal(fill, body.Ink.Rgb);
        Assert.True(body.Radius > 0);
        Assert.True(head.A.Y < body.A.Y);
        Assert.Contains(drawing.Labels, label => label.Value == "Customer" && label.Y > body.A.Y);
        Assert.Contains(drawing.Labels, label => label.Value == "Account holder" && label.Y < body.B.Y);
        Assert.Equal(0, scene.HitTest(head.A, 0));
        Assert.Equal(0, scene.HitTest((body.A + body.B) / 2, 0));
        Assert.Equal(-1, scene.HitTest(new Vector2(body.A.X + 1, head.A.Y), 0));
        Assert.Equal("Customer\n[Person]\nAccount holder", scene.Parts[0].Text);
    }

    [Fact]
    public void DefaultRelationship_UsesHorizontalSizedRoundedElements() {
        const string source = "C4Context\nPerson(user, \"User\")\nSystem(api, \"API\")\nRel(user, api, \"Uses\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        Assert.True(graph.Graph.Items[0].X < graph.Graph.Items[1].X);
        Assert.True(graph.Graph.Items[0].Height >= 215);
        Assert.Equal(216, graph.Graph.Items[1].Width);
        Assert.True(graph.Graph.Items[1].Height >= 71);
        Assert.Equal(PixelShapes.C4Box, graph.Boxes[1].Shape);
        Assert.Equal("API\n[Software System]", graph.Boxes[1].Label);
        Assert.False(graph.Lines[0].Dotted);
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Assert.NotEmpty(graph.Drawn[0].Route);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.FillRectangle && command.Radius == 12);
    }

    [Fact]
    public void Mermaid13_FlatDeclarationsUseFourColumnGridRegardlessOfRelationships() {
        const string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")\nSystem(d, \"D\")\nSystem(e, \"E\")\nRel(a, c, \"Reads\")\nRel(e, b, \"Uses\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        Assert.Equal(50, items[0].Left, 3);
        Assert.True(items[0].Top >= 10);
        for (int i = 1; i < 4; i++) {
            Assert.Equal(100, items[i].Left - items[i - 1].Right, 3);
            Assert.Equal(items[0].Top, items[i].Top, 3);
        }
        Assert.Equal(items[0].Left, items[4].Left, 3);
        Assert.Equal(items[0].Bottom + 100, items[4].Top, 3);
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null, keep: true);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal(2, graph.Drawn.Count);
        Assert.All(graph.Drawn, edge => Assert.True(edge.Route.Length >= 2));
        PixelCommand[] arrowheads = drawing.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon).ToArray();
        Assert.Equal(2, arrowheads.Length);
        Assert.All(arrowheads,
            command => Assert.True(command.Count >= 3 && Vector2.Distance(drawing.Points[command.First], drawing.Points[command.First + 1]) > 1));
        Vector2[] around = graph.Drawn[0].Route;
        LayeredGraph.Item obstacle = items[1];
        for (int i = 1; i < around.Length; i++) {
            Vector2 a = around[i - 1], b = around[i];
            bool crosses = MathF.Min(a.X, b.X) < obstacle.Right && MathF.Max(a.X, b.X) > obstacle.Left
                && MathF.Min(a.Y, b.Y) < obstacle.Bottom && MathF.Max(a.Y, b.Y) > obstacle.Top;
            Assert.False(crosses, "Relationship crosses the unrelated middle element.");
        }
        Vector2[] curve = graph.Drawn[0].Curve;
        for (int i = 1; i < curve.Length; i++) {
            Vector2 a = curve[i - 1], b = curve[i];
            bool crosses = MathF.Min(a.X, b.X) < obstacle.Right && MathF.Max(a.X, b.X) > obstacle.Left
                && MathF.Min(a.Y, b.Y) < obstacle.Bottom && MathF.Max(a.Y, b.Y) > obstacle.Top;
            Assert.False(crosses, "Drawn relationship crosses the unrelated middle element.");
        }
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "Reads" && part.From == 0 && part.To == 2);
        Assert.Contains(drawing.Labels, label => label.Value == "Uses");
    }

    [Fact]
    public void Mermaid13_FlatGridHonorsVertexLimitWithNoRelationships() {
        const string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")";
        Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxVertices = 1 }));
        Assert.False(MermaidDiagram.TryArrange(source + "\nRel(a, b, \"Uses\")", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxVertices = 3 }));
    }

    [Theory]
    [InlineData("Rel(a, b, \"Uses\")", 1)]
    [InlineData("Rel(b, a, \"Uses\")", 1)]
    [InlineData("BiRel(a, b, \"Uses\")", 2)]
    public void Mermaid13_DirectRelationshipDrawsVisibleArrowheads(string relationship, int expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\n{relationship}");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        PixelCommand[] arrowheads = drawing.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon).ToArray();
        Assert.Equal(expected, arrowheads.Length);
        Assert.All(arrowheads, command => Assert.True(Vector2.Distance(drawing.Points[command.First], drawing.Points[command.First + 1]) > 1));
    }

    [Fact]
    public void Mermaid13_NestedAndSelfRelationshipsRetainSupportedLayout() {
        foreach (string source in new[] {
            "C4Context\nSystem_Boundary(g, \"Group\") {\nSystem(a, \"A\")\nSystem(b, \"B\")\n}\nRel(a, b, \"Uses\")",
            "C4Context\nSystem(a, \"A\")\nRel(a, a, \"Self\")",
        }) {
            PixelScene? scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            Assert.NotNull(scene);
            Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        }
    }

    [Fact]
    public void Mermaid13_CompoundGridPlacesNodesBeforeChildBoundaries() {
        const string source = "C4Container\nSystem(outside, \"Outside\")\nSystem_Boundary(bank, \"Bank\") {\nContainer(api, \"API\")\nContainer_Boundary(data, \"Data\") {\nContainer(db, \"DB\")\n}\n}\nSystem_Boundary(other, \"Other\") {\nContainer(service, \"Service\")\n}\nRel(outside, api, \"Uses\")\nRel(api, db, \"Reads\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        LayeredGraph.Item outside = items[0], bank = items[1], api = items[2], data = items[3], db = items[4], other = items[5], service = items[6];
        Assert.Equal("Bank\n[SYSTEM]", graph.Boxes[1].Label);
        Assert.Equal("Data\n[CONTAINER]", graph.Boxes[3].Label);
        Assert.True(bank.Top > outside.Bottom);
        Assert.Equal(50, other.Left - bank.Right, 3);
        Assert.Equal(bank.Left + 50, api.Left, 3);
        Assert.Equal(bank.Left + 50, data.Left, 3);
        Assert.Equal(60, data.Top - api.Bottom, 3);
        Assert.Equal(data.Left + 50, db.Left, 3);
        Assert.True(db.Bottom < data.Bottom && data.Bottom < bank.Bottom);
        Assert.True(service.Bottom < other.Bottom);
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Assert.Equal(2, graph.Drawn.Count);
        Assert.All(graph.Drawn, edge => Assert.True(edge.Route.Length >= 2));
        PixelCommand[] boundaries = drawing.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle && command.Pattern == (7f, 7f)).ToArray();
        Assert.Equal(3, boundaries.Length);
        Assert.All(boundaries, boundary => {
            Assert.Equal(0x5b5e78, boundary.Ink.Rgb);
            Assert.Equal(2.5f, boundary.Radius);
        });
        Assert.DoesNotContain(drawing.Commands, command => command.Kind == PixelCommandKind.FillRectangle && command.A == new Vector2(bank.Left, bank.Top) && command.B == new Vector2(bank.Right, bank.Bottom));
    }

    [Fact]
    public void Mermaid13_NestedBoundaryHeaderDoesNotObscureRelationship() {
        const string source = "C4Container\nSystem_Boundary(bank, \"Bank\") {\nContainer(api, \"API\", \".NET\")\nContainer_Boundary(data, \"Data\") {\nContainerDb(db, \"Database\", \"SQL\")\nContainerQueue(queue, \"Queue\", \"AMQP\")\n}\n}\nRel(api, db, \"Reads\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        LayeredGraph.Item boundary = graph.Graph.Items[2];
        Vector2 headerSize = graph.Boxes[2].LabelSize;
        Vector2 min = new(boundary.Center.X - (headerSize.X / 2), boundary.Top + 8), max = min + headerSize;
        LayeredGraph.Edge edge = graph.Graph.Edges[0];
        Vector2 half = new(edge.LabelWidth / 2, edge.LabelHeight / 2);
        Assert.True(edge.Label.X + half.X <= min.X || edge.Label.X - half.X >= max.X
            || edge.Label.Y + half.Y <= min.Y || edge.Label.Y - half.Y >= max.Y);
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        for (int i = 1; i < route.Length; i++) {
            Vector2 a = route[i - 1], b = route[i];
            Assert.True(MathF.Max(a.X, b.X) <= min.X || MathF.Min(a.X, b.X) >= max.X
                || MathF.Max(a.Y, b.Y) <= min.Y || MathF.Min(a.Y, b.Y) >= max.Y,
                "The route crosses the boundary header.");
        }
    }

    [Fact]
    public void Mermaid13_RelationshipLabelAvoidsUnrelatedRoute() {
        const string source = "C4Container\nPerson(user, \"Customer\")\nContainer(api, \"API\", \"C#\", \"Serves requests\")\nContainerDb(db, \"Database\", \"SQL\", \"Stores orders\")\nContainerQueue(queue, \"Queue\", \"AMQP\", \"Buffers work\")\nRel(user, api, \"Uses\")\nRel(api, db, \"Reads\")\nRel(api, queue, \"Publishes\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        LayeredGraph.Edge reads = graph.Graph.Edges[1];
        LayeredGraph.Edge publishes = graph.Graph.Edges[2];
        LayeredGraph.Item database = graph.Graph.Items[2];
        Assert.True(database.Top - (publishes.Label.Y + (publishes.LabelHeight / 2)) >= 8.5f,
            "The Publishes bubble needs visible clearance above the database.");
        Vector2 half = new(reads.LabelWidth / 2, reads.LabelHeight / 2);
        Vector2 min = reads.Label - half, max = reads.Label + half;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null, keep: true);
        Vector2[] route = graph.Drawn[2].Route;
        for (int i = 1; i < route.Length; i++) {
            Vector2 a = route[i - 1], b = route[i];
            Assert.True(MathF.Max(a.X, b.X) <= min.X || MathF.Min(a.X, b.X) >= max.X
                || MathF.Max(a.Y, b.Y) <= min.Y || MathF.Min(a.Y, b.Y) >= max.Y,
                "The Publishes route crosses the Reads label.");
        }
        for (int edgeIndex = 0; edgeIndex < 3; edgeIndex++) {
            Vector2 label = graph.Graph.Edges[edgeIndex].Label;
            Vector2[] points = graph.Drawn[edgeIndex].Route;
            Assert.Contains(Enumerable.Range(1, points.Length - 1), i => {
                Vector2 a = points[i - 1], delta = points[i] - a;
                float t = delta.LengthSquared() == 0 ? 0 : Math.Clamp(Vector2.Dot(label - a, delta) / delta.LengthSquared(), 0, 1);
                return Vector2.Distance(label, a + (delta * t)) < 0.1f;
            });
        }
    }

    [Fact]
    public void Mermaid13_NestedRelationshipLabelAvoidsBoundaryStroke() {
        const string source = "C4Container\nPerson(customer, \"Customer\")\nSystem_Ext(email, \"Email\")\nSystem_Boundary(bank, \"Bank\") {\nContainer(web, \"Web\", \"Browser\")\nContainer(api, \"API\", \".NET\")\nContainer_Boundary(data, \"Data\") {\nContainerDb(db, \"Database\", \"SQL\")\nContainerQueue(queue, \"Queue\", \"AMQP\")\n}\n}\nSystem_Boundary(other, \"Partner\") {\nContainer(service, \"Service\", \"HTTP\")\n}\nRel(customer, web, \"Uses\")\nRel(web, api, \"Calls\")\nRel(api, db, \"Reads\")\nRel(api, service, \"Requests\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        LayeredGraph.Item boundary = graph.Graph.Items[5];
        LayeredGraph.Edge reads = graph.Graph.Edges[2];
        Vector2 half = new((reads.LabelWidth / 2) + 2, (reads.LabelHeight / 2) + 2);
        Assert.True(reads.Label.Y + half.Y < boundary.Top || reads.Label.Y - half.Y > boundary.Top,
            "The Reads bubble overlaps the Data boundary's top stroke.");
    }

    [Theory]
    [InlineData("TB", false, false)]
    [InlineData("BT", false, true)]
    [InlineData("LR", true, false)]
    [InlineData("RL", true, true)]
    public void Mermaid13_GridDirectionControlsColumnsAndLineOrder(string direction, bool columns, bool reversed) {
        string source = $"C4Context\ndirection {direction}\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")\nSystem(d, \"D\")\nSystem(e, \"E\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        if (columns) {
            Assert.True(items[1].Y > items[0].Y);
            Assert.Equal(items[0].X, items[1].X, 3);
            Assert.Equal(reversed, items[4].X < items[0].X);
        }
        else {
            Assert.True(items[1].X > items[0].X);
            Assert.Equal(items[0].Y, items[1].Y, 3);
            Assert.Equal(reversed, items[4].Y < items[0].Y);
        }
    }

    [Fact]
    public void Mermaid13_BoundaryDirectionOverridesInheritedDirection() {
        const string source = "C4Context\ndirection TB\nSystem_Boundary(g, \"Group\") {\ndirection LR\nSystem(a, \"A\")\nSystem(b, \"B\")\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        Assert.Equal(graph.Graph.Items[1].X, graph.Graph.Items[2].X, 3);
        Assert.True(graph.Graph.Items[2].Y > graph.Graph.Items[1].Y);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Mermaid13_LayoutConfigControlsShapeAndBoundaryPacking() {
        const string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nSystem(c, \"C\")\nSystem_Boundary(x, \"X\") {\nSystem(one, \"One\")\n}\nSystem_Boundary(y, \"Y\") {\nSystem(two, \"Two\")\n}\nUpdateLayoutConfig($c4ShapeInRow=\"2\", $c4BoundaryInRow=\"1\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        Assert.Equal(items[0].Y, items[1].Y, 3);
        Assert.Equal(items[0].X, items[2].X, 3);
        Assert.True(items[2].Top > items[0].Bottom);
        Assert.Equal(items[3].Left, items[5].Left, 3);
        Assert.Equal(60, items[5].Top - items[3].Bottom, 3);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("UpdateLayoutConfig($c4ShapeInRow=\"0\")")]
    public void Mermaid13_UnsupportedGridConfigurationIsReported(string directive) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"C4Context\nSystem(a, \"A\")\n{directive}");
        string? caption = null;
        Assert.NotNull(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    // Mermaid 13.0.0 draws every macro on the line Rel takes, whichever side it names: Rel_Back has its arrowhead at the
    // first box, BiRel one at each. Probed side by side and one above the other.
    [Theory]
    [InlineData("Rel", false, true)]
    [InlineData("Rel_U", false, true)]
    [InlineData("Rel_Up", false, true)]
    [InlineData("Rel_D", false, true)]
    [InlineData("Rel_Down", false, true)]
    [InlineData("Rel_L", false, true)]
    [InlineData("Rel_Left", false, true)]
    [InlineData("Rel_R", false, true)]
    [InlineData("Rel_Right", false, true)]
    [InlineData("Rel_Back", true, false)]
    [InlineData("BiRel", true, true)]
    public void Mermaid13_NamedSidesDoNotMoveARelation(string macro, bool headAtFirst, bool headAtSecond) {
        foreach (bool stacked in new[] { false, true }) {
            string source = "C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\n" + (stacked ? "UpdateLayoutConfig($c4ShapeInRow=\"1\")\n" : "") + macro + "(a, b, \"Uses\")";
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            string? caption = null;
            PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
            var drawing = new PixelSceneBuilder();
            graph.Draw(drawing, null, keep: true);
            Vector2[] route = Assert.Single(graph.Drawn).Route;
            LayeredGraph.Item first = graph.Graph.Items[0], second = graph.Graph.Items[1];
            Vector2 from = stacked ? new(first.X, first.Bottom) : new(first.Right, first.Y), to = stacked ? new(second.X, second.Top) : new(second.Left, second.Y);
            Assert.Equal(2, route.Length);
            // Rel_Back runs from the second box; the line is the same.
            if (Vector2.Distance(route[0], from) > Vector2.Distance(route[1], from))
                Array.Reverse(route);
            Assert.True(Vector2.Distance(route[0], from) < 0.1f && Vector2.Distance(route[1], to) < 0.1f, $"{route[0]} {route[1]}, not {from} {to}");
            Vector2[][] heads = [.. drawing.Commands.ToArray().Where(command => command.Kind == PixelCommandKind.FillPolygon).Select(command => drawing.Points.ToArray()[command.First..(command.First + command.Count)])];
            Assert.Equal(headAtFirst, heads.Any(head => head.Any(point => Vector2.Distance(point, from) < 1)));
            Assert.Equal(headAtSecond, heads.Any(head => head.Any(point => Vector2.Distance(point, to) < 1)));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("Container_Ext", "[Container: SQL]", 0xb3b3b3)]
    [InlineData("Component_Ext", "[Component: SQL]", 0xcccccc)]
    [InlineData("System_Ext", "[Software System]", 0x999999)]
    public void ExternalElements_UseMermaidStereotypeAndPalette(string macro, string stereotype, int fill) {
        string args = macro == "System_Ext" ? "\"DB\"" : "\"DB\", \"SQL\", \"Keeps\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"C4Context\n{macro}(d, {args})");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        Assert.Contains(stereotype, graph.Boxes[0].Label);
        Assert.Equal(fill, graph.Boxes[0].Fill);
    }

    [Fact]
    public void Queue_UsesHorizontalCylinderInsteadOfDatabaseShape() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystemQueue(q, \"Queue\")\nSystemDb(d, \"Database\")");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        Assert.Equal(PixelShapes.C4Queue, graph.Boxes[0].Shape);
        Assert.Equal(PixelShapes.Mermaid13Cylinder, graph.Boxes[1].Shape);
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        Assert.True(graph.Boxes[0].Outline.Length > 4);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.FillPolygon);
    }

    /// <summary>A queue's words are centred on the part left of the near half of its open end, whose cap is a quarter of the height, at most 12 px.</summary>
    [Theory]
    [InlineData("ComponentQueue(q, \"Queue\")")]
    [InlineData("ComponentQueue(q, \"Queue\", \"T\", \"A description long enough to wrap onto more than one line of the queue, and one more\")")]
    public void Queue_PutsItsWordsBesideTheOpenEnd(string declaration) {
        using var context = new MermaidParserContext();
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(context.ParseReused("C4Component\n" + declaration), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        graph.Draw(new PixelSceneBuilder(), null);
        ref readonly LayeredGraph.Item item = ref graph.Graph.Items[0];
        float cap = MathF.Min(12, (item.Bottom - item.Top) / 4);
        Assert.Equal((item.Left + item.Right - cap) / 2, graph.Boxes[0].LabelCenter.X, 1);
    }

    [Fact]
    public void DescriptionWithoutTechnology_RemainsADescription() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Container\nContainer(c, \"API\", $descr=\"Serves users\")");
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        Assert.Equal("API\n[Container]\nServes users", graph.Boxes[0].Label);
    }

    [Fact]
    public void Person_StyledAndNested_RoutesRelationshipToSilhouette() {
        const string source = "C4Context\nSystem_Boundary(group, \"Group\") {\nPerson(user, \"A long person name\", \"A description that wraps to several lines\")\nSystem(api, \"API\")\n}\nRel(user, api, \"Uses\")\nUpdateElementStyle(user, $bgColor=\"#123456\", $fontColor=\"white\", $borderColor=\"red\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, WrapWidth = 80 }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, caption, keep: true);

        PixelGraph.Box person = Assert.Single(graph.Boxes, box => box.Id == "user");
        Assert.Equal(PixelShapes.C4Person, person.Shape);
        Assert.Equal(0x123456, person.Fill);
        Assert.Equal(0xff0000, person.Stroke);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.FillEllipse && command.Ink.Rgb == 0x123456);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeEllipse && command.Ink.Rgb == 0xff0000);
        Assert.NotEmpty(Assert.Single(graph.Drawn).Route);
        Vector2 start = graph.Drawn[0].Route[0];
        Assert.True(person.Outline.Select((point, index) => {
            Vector2 previous = person.Outline[(index + person.Outline.Length - 1) % person.Outline.Length];
            Vector2 side = point - previous;
            float t = side.LengthSquared() == 0 ? 0 : Math.Clamp(Vector2.Dot(start - previous, side) / side.LengthSquared(), 0, 1);
            return Vector2.Distance(start, previous + (side * t));
        }).Min() < 0.1f);
        Assert.All(drawing.Labels.Where(label => person.Text.Lines.ToArray().Any(line => line.Text == label.Value)),
            label => Assert.True(label.Y >= person.Outline.Min(point => point.Y) && label.Y <= person.Outline.Max(point => point.Y)));
    }

    /// <summary>
    /// A relation between boxes in two boundaries leaves the boundaries the gap they have, however long its label is
    /// (diagram-c4 layout/gaps.ts); between two boxes of one boundary the gap grows for it.
    /// </summary>
    [Fact]
    public void LongRelationLabel_WidensOnlyTheGapWithinABoundary() {
        const string label = "Averyveryverylongwordwithoutanyplacetobreakitanywhere";
        const string apart = "C4Context\nBoundary(g, \"One\") {\nSystem(a, \"A\")\n}\nBoundary(h, \"Two\") {\nSystem(b, \"B\")\n}\nRel(a, b, \"@\")";
        const string together = "C4Context\nBoundary(g, \"One\") {\nSystem(a, \"A\")\nSystem(b, \"B\")\n}\nRel(a, b, \"@\")";
        Assert.Equal(Width(apart, "x"), Width(apart, label));
        Assert.True(Width(together, label) > Width(together, "x") + 200);

        static int Width(string source, string label) {
            return Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            source.Replace("@", label, StringComparison.Ordinal), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).GetSize().Width;
        }
    }
}
