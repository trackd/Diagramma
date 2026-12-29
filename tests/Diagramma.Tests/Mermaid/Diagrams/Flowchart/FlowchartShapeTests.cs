using Diagramma.Layout;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>The shapes of <c>@{ shape: … }</c> that have no public kind of their own.</summary>
public sealed class FlowchartShapeTests {
    private static FlowchartPixelLowering Lower(string source, out PixelScene scene, DiagramTheme? theme = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.True(FlowchartPixelLowering.Lower(document, new PixelLayoutOptions { Theme = theme }, null, true, out var builder, out Vector2 size, out var lowering));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        scene = builder.Build(size.X, size.Y);
        return lowering;
    }

    // Mermaid 13's SHAPE_GROUPS without the names authors cannot write, and the unlisted names it takes.
    [Theory]
    [InlineData(PixelShapes.Hourglass, "hourglass collate")]
    [InlineData(PixelShapes.Bolt, "bolt com-link lightning-bolt")]
    [InlineData(PixelShapes.CrossedCircle, "cross-circ summary crossed-circle")]
    [InlineData(PixelShapes.SmallCircle, "sm-circ start small-circle")]
    [InlineData(ShapeKind.InitialState, "f-circ junction filled-circle")]
    [InlineData(PixelShapes.Choice, "choice")]
    [InlineData(PixelShapes.Anchor, "anchor")]
    [InlineData(PixelShapes.Datastore, "datastore data-store")]
    [InlineData(PixelShapes.NotchedRectangle, "notch-rect card notched-rectangle")]
    [InlineData(PixelShapes.NotchedPentagon, "notch-pent loop-limit notched-pentagon")]
    [InlineData(PixelShapes.LinedRectangle, "lin-rect lined-rectangle lined-process lin-proc shaded-process")]
    [InlineData(PixelShapes.DividedRectangle, "div-rect div-proc divided-rectangle divided-process")]
    [InlineData(PixelShapes.WindowPane, "win-pane internal-storage window-pane")]
    [InlineData(PixelShapes.TaggedRectangle, "tag-rect tagged-rectangle tag-proc tagged-process")]
    [InlineData(PixelShapes.SlopedRectangle, "sl-rect manual-input sloped-rectangle")]
    [InlineData(PixelShapes.Folder, "folder directory")]
    [InlineData(PixelShapes.TaggedDocument, "tag-doc tagged-document")]
    [InlineData(PixelShapes.LinedDocument, "lin-doc lined-document")]
    [InlineData(PixelShapes.HorizontalCylinder, "h-cyl das horizontal-cylinder")]
    [InlineData(PixelShapes.Mermaid13LinedCylinder, "lin-cyl disk lined-cylinder")]
    [InlineData(PixelShapes.Mermaid13Bang, "bang")]
    [InlineData(PixelShapes.Brace, "brace comment brace-l")]
    [InlineData(PixelShapes.BraceRight, "brace-r")]
    [InlineData(PixelShapes.Braces, "braces")]
    [InlineData(PixelShapes.CurvedTrapezoid, "curv-trap curved-trapezoid display")]
    [InlineData(PixelShapes.BowRectangle, "bow-rect stored-data bow-tie-rectangle")]
    [InlineData(PixelShapes.Flag, "flag paper-tape")]
    [InlineData(PixelShapes.Bucket, "bucket")]
    [InlineData(PixelShapes.StackedDocument, "docs documents st-doc stacked-document")]
    [InlineData(PixelShapes.StackedRectangle, "st-rect procs processes stacked-rectangle")]
    [InlineData(PixelShapes.Console, "console")]
    [InlineData(PixelShapes.Browser, "browser")]
    [InlineData(PixelShapes.Person, "person")]
    [InlineData(ShapeKind.Rectangle, "rect proc process rectangle note composite icon bpmn-start bpmn-intermediate bpmn-boundary bpmn-end bpmn-gateway bpmn-activity bpmn-data bpmn-data-store bpmn-annotation")]
    [InlineData(ShapeKind.RoundedRectangle, "rounded event state")]
    public void EveryAlias_DrawsTheRealShape(object kindCase, string names) {
        var kind = (ShapeKind)kindCase;
        foreach (string name in names.Split(' ')) {
            foreach (string header in (string[])["flowchart", "swimlane-beta"]) {
                FlowchartPixelLowering chart = Lower($"{header} TD\nA@{{ shape: {name}, label: \"Text\" }}", out _, DiagramTheme.Mermaid13);
                Assert.Equal(kind, Assert.Single(chart.Boxes).Shape);
            }
        }
    }

    [Theory]
    [InlineData("hourglass", 32, 40, 4)]
    [InlineData("bolt", 36, 56, 6)]
    [InlineData("choice", 28, 28, 4)]
    public void Symbols_KeepTheirSizeAndHideTheirLabel(string shape, float width, float height, int corners) {
        foreach (DiagramTheme theme in (DiagramTheme[])[DiagramTheme.Classic, DiagramTheme.Mermaid13]) {
            FlowchartPixelLowering chart = Lower($"flowchart TD\nA@{{ shape: {shape}, label: \"A label that is never drawn\" }} --> B", out PixelScene scene, theme);
            Assert.Equal((width, height), (chart.Graph.Items[0].Width, chart.Graph.Items[0].Height));
            Assert.Equal(corners, chart.Boxes[0].Outline.Length);
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("never", svg, StringComparison.Ordinal);
            Assert.Equal("A label that is never drawn", scene.Parts[0].Text);
        }
    }

    // Mermaid 13's bar is 70 by 10 px, and a diagram that flows sideways swaps the two (shared shapes/extended.ts).
    [Theory]
    [InlineData("TB", 70, 10)]
    [InlineData("BT", 70, 10)]
    [InlineData("LR", 10, 70)]
    [InlineData("RL", 10, 70)]
    public void ForkBar_HasMermaid13sSizeAcrossTheFlow(string direction, float width, float height) {
        foreach (string shape in (string[])["fork", "join"]) {
            FlowchartPixelLowering chart = Lower($"flowchart {direction}\nA@{{ shape: {shape} }} --> B", out _);
            Assert.Equal((width, height), (chart.Graph.Items[0].Width, chart.Graph.Items[0].Height));
        }
    }

    [Fact]
    public void NarrowLanes_KeepSymbolsWithoutText() {
        FlowchartPixelLowering chart = Lower("swimlane-beta TB\nsubgraph one\nA@{ shape: bolt, label: \"A label that is never drawn\" } --> B\nend\nsubgraph two\nB --> C@{ shape: hourglass, label: \"Another one\" }\nend", out PixelScene scene);
        Assert.All(chart.Boxes.Where(static box => PixelShapes.IsSymbol(box.Shape)), static box => Assert.Equal(0, box.Text.Size.X));
        Assert.DoesNotContain("never", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void HourglassAndBolt_EndEdgesInsideTheirBox() {
        FlowchartPixelLowering chart = Lower("flowchart LR\nA --> H@{ shape: hourglass } --> B@{ shape: bolt } --> C", out _);
        Vector2 waist = chart.Graph.Items[1].Center;
        Assert.True(Vector2.Distance(chart.Drawn[0].Route[^1], waist) < 0.1f);
        Assert.True(Vector2.Distance(chart.Drawn[1].Route[0], waist) < 0.1f);
        Assert.InRange(chart.Drawn[1].Route[^1].X, chart.Graph.Items[2].Left + 1, chart.Graph.Items[2].Center.X);
    }

    [Fact]
    public void Datastore_HasRulesAtItsTopAndBottomOnly() {
        FlowchartPixelLowering chart = Lower("flowchart TD\nA@{ shape: datastore, label: \"Orders\" }\nstyle A fill:#123456,stroke:#abcdef", out PixelScene scene);
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] stroked = [.. root.Descendants().Where(static element => (string?)element.Attribute("stroke") == "#abcdef")];
        Assert.Equal(2, stroked.Length);
        Assert.All(stroked, static line => Assert.Equal((string?)line.Attribute("y1"), (string?)line.Attribute("y2")));
        Assert.Contains("Orders", root.Value, StringComparison.Ordinal);
        Assert.Equal(chart.Graph.Items[0].Width, chart.Boxes[0].Outline[1].X - chart.Boxes[0].Outline[0].X, 1);
    }

    [Theory]
    [InlineData("hourglass", "(hourglass)")]
    [InlineData("bolt", "(lightning bolt)")]
    [InlineData("cross-circ", "(crossed circle)")]
    [InlineData("choice", "(choice)")]
    [InlineData("anchor", "·")]
    public void Cells_ShowTheHiddenLabelOrNameTheSymbol(string shape, string name) {
        foreach (string header in (string[])["flowchart LR", "swimlane-beta LR"]) {
            string labeled = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText($"{header}\nnode1@{{ shape: {shape}, label: \"Sort by date\" }} --> B", new TextLayoutOptions { Width = 100 })).ToText();
            Assert.Contains("Sort by date", labeled, StringComparison.Ordinal);
            foreach (string metadata in (string[])[$"shape: {shape}", $"shape: {shape}, label: \" \""]) {
                TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText($"{header}\nnode1@{{ {metadata} }} --> B", new TextLayoutOptions { Width = 100 }));
                string bare = scene.ToText();
                // The name wraps between its words at Mermaid 13's 15 columns.
                SceneShape node = scene.Shapes.Span[0];
                Assert.Contains(name, string.Join(' ', scene.Labels.ToArray().Where(label => label.X >= node.X && label.X < node.X + node.Width).Select(label => label.Text)), StringComparison.Ordinal);
                Assert.DoesNotContain("node1", bare, StringComparison.Ordinal);
            }
            // Where the name does not fit on a line it wraps; nothing is cut off.
            Assert.NotNull(MermaidDiagram.ArrangeText($"{header}\nnode1@{{ shape: {shape} }} --> B", new TextLayoutOptions { Width = 24 }));
        }
    }

    [Theory]
    [InlineData("brace", "{ Note", ShapeKind.Text)]
    [InlineData("brace-r", "Note }", ShapeKind.Text)]
    [InlineData("braces", "{ Note }", ShapeKind.Text)]
    [InlineData("bucket", "Note", ShapeKind.Cylinder)]
    [InlineData("person", "Note", ShapeKind.RoundedRectangle)]
    [InlineData("curv-trap", "Note", ShapeKind.Hexagon)]
    [InlineData("docs", "Note", ShapeKind.Rectangle)]
    [InlineData("st-rect", "Note", ShapeKind.Rectangle)]
    [InlineData("bow-rect", "Note", ShapeKind.Rectangle)]
    [InlineData("flag", "Note", ShapeKind.Rectangle)]
    [InlineData("console", "Note", ShapeKind.Rectangle)]
    [InlineData("browser", "Note", ShapeKind.Rectangle)]
    public void Cells_DrawTheNearestForm(string shape, string text, object kindCase) {
        var kind = (ShapeKind)kindCase;
        foreach (string header in (string[])["flowchart LR", "swimlane-beta LR"]) {
            TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText($"{header}\nA@{{ shape: {shape}, label: \"Note\" }} --> B", new TextLayoutOptions { Width = 100 }));
            Assert.Equal(kind, scene.Shapes.Span[0].Kind);
            Assert.Contains(text, scene.ToText(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("brace", 1)]
    [InlineData("brace-r", 1)]
    [InlineData("braces", 2)]
    public void Braces_HaveNoBoxAndNoFill(string shape, int braces) {
        foreach (DiagramTheme theme in (DiagramTheme[])[DiagramTheme.Classic, DiagramTheme.Mermaid13]) {
            FlowchartPixelLowering chart = Lower($"flowchart TD\nA@{{ shape: {shape}, label: \"Note\" }}\nstyle A fill:#123456,stroke:#abcdef", out PixelScene scene, theme);
            XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
            Assert.DoesNotContain(root.Descendants(), static element => (string?)element.Attribute("fill") == "#123456");
            Assert.Equal(braces, root.Descendants().Count(static element => (string?)element.Attribute("stroke") == "#abcdef"));
            // The text stands on what is behind the node, not on the fill that is not drawn.
            Assert.Equal(theme.Text, chart.Boxes[0].Color);
        }
    }

    [Theory]
    [InlineData("flowchart TD", "brace", "#111122", "#ffffff")]
    [InlineData("flowchart TD", "braces", "#111122", "#ffffff")]
    [InlineData("flowchart TD", "text", "#111122", "#ffffff")]
    [InlineData("swimlane-beta TD", "brace-r", "#111122", "#ffffff")]
    public void LabelsWithoutABox_StayReadableOnADarkSubgraph(string header, string shape, string fill, string ink) {
        Lower($"{header}\nsubgraph G\nA@{{ shape: {shape}, label: \"Note\" }}\nend\nstyle G fill:{fill}", out PixelScene scene, DiagramTheme.Mermaid13);
        XElement label = Assert.Single(XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Descendants(), static element => element.Name.LocalName == "text" && element.Value == "Note");
        Assert.Equal(ink, (string?)label.Attribute("fill"));
    }

    [Theory]
    [InlineData("docs")]
    [InlineData("st-rect")]
    public void Stacks_DrawThreeLayersAndLabelTheFrontOne(string shape) {
        FlowchartPixelLowering chart = Lower($"flowchart TD\nA@{{ shape: {shape}, label: \"Many\" }}\nstyle A fill:#123456", out PixelScene scene);
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(3, root.Descendants().Count(static element => (string?)element.Attribute("fill") == "#123456"));
        Vector2 center = chart.Graph.Items[0].Center;
        Assert.True(chart.Boxes[0].LabelCenter.X < center.X && chart.Boxes[0].LabelCenter.Y > center.Y);
        // The corners no layer reaches are outside the node.
        Assert.Equal(-1, scene.HitTest(new Vector2(chart.Graph.Items[0].Left + 2, chart.Graph.Items[0].Top + 2), 0));
    }

    // Mermaid 13.0.0's sizes for a label of 120 by its own height: padding 15, or the redux theme's own.
    [Theory]
    [InlineData("cyl", 0)]
    [InlineData("lin-cyl", 1)]
    [InlineData("lean-r", 2)]
    [InlineData("lean-l", 2)]
    [InlineData("trap-b", 2)]
    [InlineData("trap-t", 3)]
    [InlineData("tri", 4)]
    [InlineData("flip-tri", 4)]
    public void Mermaid13_SizesFollowItsFormulas(string shape, int formula) {
        foreach (DiagramTheme theme in (DiagramTheme[])[DiagramTheme.Mermaid13, DiagramTheme.Mermaid13Dark]) {
            FlowchartPixelLowering chart = Lower($"flowchart TD\nA@{{ shape: {shape}, label: \"x\" }}", out _, theme);
            float text = chart.Boxes[0].Text.Size.Y, cap = Math.Clamp(144 / 14f, 6, 12);
            Vector2 expected = formula switch {
                0 => new(144, text + 24 + (3 * cap)),
                1 => new(144, text + 24 + (3 * cap) + 8),
                2 => new(120 + 30 + ((text + 15) / 2), text + 15),
                3 => new(120 + 60 + ((text + 30) / 2), text + 30),
                _ => new(120 + 15 + text),
            };
            var item = chart.Graph.Items[0];
            Assert.Equal(expected.X, item.Width, 0.01f);
            Assert.Equal(expected.Y, item.Height, 0.01f);
        }
    }

    [Theory]
    [InlineData("tri")]
    [InlineData("flip-tri")]
    [InlineData("cloud")]
    [InlineData("cyl")]
    [InlineData("lin-cyl")]
    [InlineData("lean-r")]
    [InlineData("lean-l")]
    [InlineData("trap-b")]
    [InlineData("trap-t")]
    public void Mermaid13_LabelsStayInsideTheOutlineThatFillsTheBox(string shape) {
        foreach (string header in (string[])["flowchart TB", "flowchart BT", "flowchart LR", "flowchart RL", "swimlane-beta TB", "swimlane-beta LR"]) {
            foreach (string label in (string[])["x", "A label that is long enough to wrap over several lines", "one<br/>two<br/>three<br/>four<br/>five<br/>six<br/>seven"]) {
                FlowchartPixelLowering chart = Lower($"{header}\nA[a] --> B@{{ shape: {shape}, label: \"{label}\" }} --> C[c]", out _, DiagramTheme.Mermaid13);
                FlowchartPixelLowering.Box box = chart.Boxes[1];
                Vector2 half = box.Text.Size / 2, min = new(float.MaxValue), max = new(float.MinValue);
                foreach (Vector2 point in box.Outline) {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
                Assert.Equal(chart.Graph.Items[1].Width, max.X - min.X, 0.1f);
                Assert.Equal(chart.Graph.Items[1].Height, max.Y - min.Y, 0.1f);
                foreach (Vector2 corner in (Vector2[])[-half, half, new(half.X, -half.Y), new(-half.X, half.Y)])
                    Assert.True(Inside(box.Outline, box.LabelCenter + corner), $"{header}: the label of {shape} leaves its outline");
            }
        }
    }

    private static bool Inside(ReadOnlySpan<Vector2> outline, Vector2 point) {
        bool inside = false;
        for (int i = 0, last = outline.Length - 1; i < outline.Length; last = i++)
            if (outline[i].Y > point.Y != outline[last].Y > point.Y &&
                point.X < ((outline[last].X - outline[i].X) * (point.Y - outline[i].Y) / (outline[last].Y - outline[i].Y)) + outline[i].X)
                inside = !inside;
        return inside;
    }

    [Fact]
    public void Cells_DrawNoDecisionForAnHourglass() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("flowchart TD\nA@{ shape: hourglass }"));
        Assert.Equal(ShapeKind.Rectangle, Assert.Single(scene.Shapes.ToArray()).Kind);
    }

    [Theory]
    [InlineData("hourglass")]
    [InlineData("bolt")]
    [InlineData("datastore")]
    [InlineData("brace")]
    [InlineData("bucket")]
    [InlineData("person")]
    public void Agentflow_DrawsOtherShapesAsTasksWithTheirLabel(string shape) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"agentflow-beta\nA@{{ shape: {shape}, label: \"Work\" }}");
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.AgentflowShapeUnsupported);
        Assert.Contains("Work", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void IconAndImageNodes_KeepTheLabelOfASymbolShape() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart TD\nA@{ shape: bolt, icon: \"fa:user\", label: \"Kept\" }");
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        Assert.Contains("Kept", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }
}
