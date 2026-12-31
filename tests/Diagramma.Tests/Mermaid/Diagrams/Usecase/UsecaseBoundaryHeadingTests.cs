using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Usecase;

[Collection(SerialImaging.Name)]
public sealed class UsecaseBoundaryHeadingTests {
    [Fact]
    public void MovedHeading_ReachesSvgCpuAndGroupHitRegion() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection TB\nactor Customer\nsystemBoundary Shop\nBrowse\nend\nCustomer --> Browse\nstyle Shop color:#ff0000");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel header = Assert.Single(builder.Labels, label => label.Value == "Shop");
        ClearOfCurves(builder, header);
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        XElement text = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Shop");
        Assert.Equal("#ff0000", (string?)text.Attribute("fill"));
        Assert.InRange(MathF.Abs(float.Parse((string)text.Attribute("x")!, CultureInfo.InvariantCulture) - header.X), 0, 0.01f);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int red = 0;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) {
            if (pixels[i] != 255 || pixels[i + 1] != 0 || pixels[i + 2] != 0 || pixels[i + 3] != 255)
                continue;
            int x = i / 4 % raster.Width, y = i / 4 / raster.Width;
            Assert.InRange(x, header.Left - 2, header.Left + header.Width + 2);
            Assert.InRange(y, header.Y - (header.LineHeight / 2) - 2, header.Y + (header.LineHeight / 2) + 2);
            red++;
        }
        Assert.True(red > 0);
        int group = scene.HitTest(new Vector2(header.X, header.Y), 0);
        Assert.Equal("Shop", scene.Parts[group].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultipleIncomingRelationships_PreserveContentAndCaptionClearance(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection TB\nactor Customer\nactor Staff\nsystemBoundary Shop\nBrowse\nCheckout\nend\nCustomer --> Browse\nStaff --> Checkout\nBrowse --> Checkout");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        ClearOfCurves(builder, Assert.Single(builder.Labels, label => label.Value == "Shop"));
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        Assert.Equal(3, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Equal(new[] { "Customer", "Staff", "Browse", "Checkout", "Shop" }, scene.Parts.Where(part => part.Kind != ScenePartKind.Edge).Select(part => part.Id));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThickRelationships_KeepClearanceAfterNarrowLayout(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection LR\nactor Customer\nsystemBoundary Shop[Shopping and checkout]\nBrowse\nend\nCustomer route@--> Browse\nstyle route stroke-width:8px");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 200 };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeBezier && command.Width == 8 * PixelScene.LinePixel);
        ClearOfCurves(builder, Assert.Single(builder.Labels, label => label.Value == "Shopping and checkout"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HorizontalRelationships_LeaveUnobstructedHeadersCentered(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection LR\nactor Customer\nsystemBoundary Shop\nBrowse\nend\nCustomer --> Browse");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel header = Assert.Single(builder.Labels, label => label.Value == "Shop");
        ClearOfCurves(builder, header);
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "Shop"));
        Assert.InRange(MathF.Abs(header.X - ((bounds.Min.X + bounds.Max.X) / 2)), 0, 0.01f);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongHeadings_HaveMeasuredRoomBesideVerticalRelationships(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection TB\nactor Customer\nsystemBoundary Shop[Shopping and checkout]\nBrowse\nend\nCustomer --> Browse");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel header = Assert.Single(builder.Labels, label => label.Value == "Shopping and checkout");
        ClearOfCurves(builder, header);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static void ClearOfCurves(PixelSceneBuilder builder, GeometryLabel label) {
        int samples = 0;
        foreach (PixelCommand command in builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier)) {
            for (int first = command.First; first + 3 < command.First + command.Count; first += 3) {
                Vector2 a = builder.Points[first], b = builder.Points[first + 1], c = builder.Points[first + 2], d = builder.Points[first + 3];
                for (int step = 0; step <= 200; step++) {
                    float t = step / 200f, u = 1 - t;
                    Vector2 point = (u * u * u * a) + (3 * u * u * t * b) + (3 * u * t * t * c) + (t * t * t * d);
                    float padding = 1 + (command.Width / 2);
                    bool hits = point.X > label.Left - padding && point.X < label.Left + label.Width + padding
                        && point.Y > label.Y - (label.LineHeight / 2) - padding && point.Y < label.Y + (label.LineHeight / 2) + padding;
                    Assert.False(hits, $"A relationship crosses heading {label.Value} at {point}.");
                    samples++;
                }
            }
        }
        Assert.True(samples > 0);
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    public void CrossingRelationships_LeaveBoundaryHeadingsReadable(bool modern, string direction) {
        using var context = new MermaidParserContext();
        bool reverse = direction == "BT";
        string source = "usecase-beta\ndirection " + direction + "\nactor Customer\nsystemBoundary Shop\nBrowse\nend\n" + (reverse ? "Browse --> Customer" : "Customer --> Browse");
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = direction == "LR" ? 200 : null };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel header = Assert.Single(builder.Labels, label => label.Value == "Shop");
        ClearOfCurves(builder, header);
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        int group = scene.Parts.ToList().FindIndex(part => part.Id == "Shop");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(group);
        Assert.InRange(header.Left, bounds.Min.X, bounds.Max.X - header.Width);
        Assert.InRange(header.Y, bounds.Min.Y, bounds.Max.Y);
        Assert.Equal(group, scene.HitTest(new Vector2(header.X, header.Y), 0));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(reverse ? "Browse" : "Customer", scene.Parts[edge.From].Id);
        Assert.Equal(reverse ? "Customer" : "Browse", scene.Parts[edge.To].Id);
        Assert.True(edge.Directed);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// A package's title is in a tab on top of its frame, in every engine: the title and 20 px, at least 80, by the title and 10
    /// (diagram-usecase render/boundaries.ts). 13.0.0 draws the first on a page of 240 by 160.
    /// </summary>
    [Theory]
    [InlineData("layered")]
    [InlineData("grid")]
    [InlineData("compass")]
    [InlineData("tidy-tree")]
    [InlineData("swimlane")]
    public void Package_HasItsTitleInATabOnTopOfItsFrame(string engine) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  layout: " + engine + "\n---\nusecase-beta\nsystemBoundary Auth\nLogin\nend\nAuth@{ type: package }");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Assert.True(UsecaseLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        if (engine == "layered")
            Assert.Equal(new Vector2(240, 160), new Vector2(MathF.Round(size.X), MathF.Round(size.Y)));
        PixelScene scene = builder.Build(size.X, size.Y, null, null, options.DefaultTheme);
        (Vector2 min, Vector2 max) = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "Auth"));
        GeometryLabel title = Assert.Single(builder.Labels, label => label.Value == "Auth");
        Vector2 tab = new(80, title.LineHeight + 10);
        Assert.Equal(min.X + (tab.X / 2), title.X, 0.1f);
        Assert.Equal(min.Y + (tab.Y / 2), title.Y, 0.1f);
        // The frame starts under the tab.
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && Near(command.A, new(min.X, min.Y + tab.Y)) && Near(command.B, max));
        Assert.Contains(builder.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && Near(command.A, min) && Near(command.B, min + tab));

        static bool Near(Vector2 a, Vector2 b) {
            return (a - b).Length() < 0.6f;
        }
    }

    /// <summary>A JSON table is an entity box, but its drawing has no shadows for that: 13.0.0's boundaries cast none.</summary>
    [Fact]
    public void ABoundaryBesideAJsonTable_CastsNoShadow() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\nsystemBoundary Auth\nLogin\nend\njson Data@{\"a\": 1}\nLogin --> Data\n");
        Assert.True(UsecaseLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        Assert.DoesNotContain(builder.Commands, static command => command.Shadow);
    }

    /// <summary>
    /// 13.0.0 lays out notes before JSON tables, whichever is written first (diagram-usecase layout/prepare.ts), and outlines
    /// a table 1 px (render/metrics.ts jsonStroke).
    /// </summary>
    [Fact]
    public void ANote_StandsBeforeAJsonTable() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("usecase-beta\ndirection LR\njson Order@{ \"total\": 10 }\nsystemBoundary Shop\nLogin\nend\nnote for Login \"Remember\"\n");
        Assert.True(UsecaseLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? builder, out _));
        float note = Assert.Single(builder.Labels, static label => label.Value == "Remember").Y;
        Assert.True(note < Assert.Single(builder.Labels, static label => label.Value == "Order").Y);
    }
}
