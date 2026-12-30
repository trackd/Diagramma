using System.Numerics;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Geometry;

/// <summary>Where the pixel sink and the SVG writer are given the same command, they draw the same thing.</summary>
[Collection(SerialImaging.Name)]
public sealed class SinkAgreementTests {
    private delegate void Command(ref PixelSink sink);

    private static RgbaRaster Pixels(Command draw) {
        var raster = new RgbaRaster();
        Span<Vector2> scratch = stackalloc Vector2[512];
        var sink = new PixelSink(new PixelPainter(raster.Reset(120, 120, -1), 120, 120, raster.Coverage), scratch, true, -1);
        draw(ref sink);
        return raster;
    }

    private static int Ink(RgbaRaster raster) {
        int ink = 0;
        for (int index = 3; index < raster.Pixels.Length; index += 4)
            ink += raster.Pixels.Span[index] > 0 ? 1 : 0;
        return ink;
    }

    private static void AssertSame(RgbaRaster expected, RgbaRaster actual) => Assert.True(expected.Pixels.Span.SequenceEqual(actual.Pixels.Span));

    private static GeometryLabel Label(string value, string family) =>
        new() { X = 10, Y = 50, Width = 60, FontSize = 14, LineHeight = 21, FontFamily = family, Value = value, Color = 0 };

    private static RgbaRaster LabelPixels(string value, string family) => Pixels((ref PixelSink sink) => sink.DrawLabel(Label(value, family)));

    private static RgbaRaster TextPixels(string value) => Pixels((ref PixelSink sink) =>
        sink.DrawText(new GeometryText { Left = 8, Top = 16, CellWidth = 8, CellHeight = 16, Cells = TerminalCells.Measure(value), Value = value, Fill = -1, Color = 0xffffff }));

    private delegate void SvgDraw(ref SvgWriter sink);

    private static string Vector(SvgDraw draw) {
        var buffer = new ByteBuffer();
        var sink = new SvgWriter(buffer, "cells");
        sink.BeginFrame(new GeometryFrame(400, 400, -1, false));
        draw(ref sink);
        sink.EndFrame();
        return Encoding.UTF8.GetString(buffer.Span);
    }

    /// <summary>An SVG rect without a width or a height, and an ellipse without a radius, is not drawn; nor is its outline in pixels.</summary>
    [Fact]
    public void OutlineWithoutASize_DrawsNothing() {
        var stroke = new GeometryStroke(new RgbaColor(0xff0000), 2, false);
        Assert.Equal(0, Ink(Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(50, 50, 50, 50, 0, stroke))));
        Assert.Equal(0, Ink(Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(20, 50, 80, 50, 3, stroke))));
        Assert.Equal(0, Ink(Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(50, 20, 50, 80, 0, stroke with { Dotted = true }))));
        Assert.Equal(0, Ink(Pixels((ref PixelSink sink) => sink.StrokeEllipse(new(50, 50), new(0, 0), stroke))));
        Assert.Equal(0, Ink(Pixels((ref PixelSink sink) => sink.StrokeEllipse(new(50, 50), new(20, 0), stroke))));
        Assert.True(Ink(Pixels((ref PixelSink sink) => sink.StrokeRoundedRectangle(20, 50, 80, 51, 0, stroke))) > 0);
        Assert.True(Ink(Pixels((ref PixelSink sink) => sink.StrokeEllipse(new(50, 50), new(20, 1), stroke))) > 0);
    }

    /// <summary>A tab is white space to an SVG text element: a space, and where white space collapses, part of one.</summary>
    [Theory]
    [InlineData("a\tb", "a b")]
    [InlineData("a\t\tb", "a b")]
    [InlineData("a\t b", "a b")]
    [InlineData("\tab\t", "ab")]
    [InlineData(" a\tb", " a b")]
    [InlineData("a\t\tb ", "a  b ")]
    public void TabInALabel_IsTheSpaceTheSvgShows(string value, string shown) {
        AssertSame(LabelPixels(shown, LabelFont.SansFamily), LabelPixels(value, LabelFont.SansFamily));
        Assert.True(Ink(LabelPixels(value, LabelFont.SansFamily)) > 0);
        // The writer keeps white space exactly where the painter takes it to.
        string svg = Vector((ref SvgWriter sink) => sink.DrawLabel(Label(value, LabelFont.SansFamily)));
        Assert.Equal(shown.Contains("  ", StringComparison.Ordinal) || shown.StartsWith(' ') || shown.EndsWith(' '), svg.Contains("xml:space=\"preserve\"", StringComparison.Ordinal));
    }

    [Fact]
    public void TabInCellText_IsASpaceAsInALabel() {
        AssertSame(TextPixels("a b"), TextPixels("a\tb"));
        AssertSame(LabelPixels("a b", LabelFont.MonospaceFamily), LabelPixels("a\tb", LabelFont.MonospaceFamily));
        Assert.Contains("xml:space=\"preserve\"", Vector((ref SvgWriter sink) => sink.DrawText(new GeometryText { CellWidth = 8, CellHeight = 16, Cells = 3, Value = "a\tb", Fill = -1 })), StringComparison.Ordinal);
    }

    /// <summary>The writer and the painter take the same arcs for a whole turn: an ellipse in both.</summary>
    [Theory]
    [InlineData(50f, 0.0001, true)]
    [InlineData(50f, 0.00039, true)]
    [InlineData(50f, 0.00041, false)]
    [InlineData(5f, 0.0039, true)]
    [InlineData(5f, 0.0041, false)]
    public void NearlyWholeSector_IsTheEllipseInBoth(float radius, double less, bool whole) {
        Vector2 center = new(60, 60), radii = new(radius, radius);
        var ink = new RgbaColor(0xff0000);
        Assert.Equal(whole, ArcSweep.IsWholeTurn(radii, Math.Tau - less));
        Assert.Equal(whole, ArcSweep.IsWholeTurn(radii, less - Math.Tau));
        string svg = Vector((ref SvgWriter sink) => sink.FillSector(center, radii, 0.3, Math.Tau - less, ink));
        Assert.Equal(whole, svg.Contains("<circle", StringComparison.Ordinal));
        RgbaRaster sector = Pixels((ref PixelSink sink) => sink.FillSector(center, radii, 0.3, Math.Tau - less, ink));
        RgbaRaster turn = Pixels((ref PixelSink sink) => sink.FillSector(center, radii, 0.3, Math.Tau, ink));
        Assert.Equal(whole, sector.Pixels.Span.SequenceEqual(turn.Pixels.Span));
    }
}
