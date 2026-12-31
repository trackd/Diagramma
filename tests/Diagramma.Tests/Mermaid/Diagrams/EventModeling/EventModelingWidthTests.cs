using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

[Collection(SerialImaging.Name)]
public sealed class EventModelingWidthTests {
    private const string Body = "eventmodeling\ntf 01 ui Shop.Browse\ntf 02 command Shop.PlaceOrder\ntf 03 event Shop.OrderPlaced ->> 02\nrf 04 readmodel Shop.OrderView";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowHeaders_ReclaimUnusedRoomAndPreserveFramesAndSourceHits(bool modern) {
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(Body, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(Body, modern, 300);
        Assert.True(actual.Size.X < baseline.Size.X - 60);
        Assert.Equal(baseline.Size.Y, actual.Size.Y);
        // Mermaid 13's indigo lane labels are a fixed 12 px (emSwimlaneLabelFontSize); the content text keeps its budget.
        Assert.True(actual.Drawing.Labels.Where(label => !IsLaneLabel(label)).Min(label => label.FontSize) * MathF.Min(1, 300 / actual.Size.X) >= 8);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        Assert.Equal(baseline.Drawing.Labels.Select(label => (label.Value, label.FontSize, label.FontFamily, label.Decoration)),
            actual.Drawing.Labels.Select(label => (label.Value, label.FontSize, label.FontFamily, label.Decoration)));
        float? shift = null;
        float first = float.PositiveInfinity;
        for (int i = 0; i < actual.Scene.Parts.Count; i++) {
            if (actual.Scene.Parts[i].Kind != ScenePartKind.Node)
                continue;
            (Vector2 beforeMin, Vector2 beforeMax) = baseline.Scene.PartBounds(i);
            (Vector2 min, Vector2 max) = actual.Scene.PartBounds(i);
            shift ??= min.X - beforeMin.X;
            Assert.InRange(MathF.Abs(min.X - beforeMin.X - shift.Value), 0, 0.001f);
            Assert.Equal(beforeMin.Y, min.Y);
            Assert.Equal(beforeMax.Y, max.Y);
            Assert.InRange(MathF.Abs(max.X - min.X - (beforeMax.X - beforeMin.X)), 0, 0.001f);
            Assert.Equal(i, actual.Scene.HitTest((min + max) / 2, 0));
            first = MathF.Min(first, min.X);
        }
        IEnumerable<GeometryLabel> headers = actual.Drawing.Labels.Where(IsLaneLabel);
        Assert.True(first >= headers.Max(label => label.Left + label.Width) + 19.9f);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RoomyHintsAndLongHeaders_KeepTheirNaturalDrawing(bool modern, bool longHeader) {
        string source = longHeader ? Body.Replace("Shop.", new string('W', 40) + ".", StringComparison.Ordinal) : Body;
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, longHeader ? 300 : 2000);
        Assert.Equal(Svg(baseline), Svg(actual));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SvgWidthPolicy_RemainsIndependentOfNarrowPreparation(bool modern, bool responsive) {
        string source = "%%{init:{'eventmodeling':{'useMaxWidth':" + responsive.ToString().ToLowerInvariant() + "}}}%%\n" + Body;
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        Assert.Equal(responsive, actual.Scene.UseMaxWidth);
        Assert.True(actual.Size.X < baseline.Size.X);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredPadding_RemainsOutsideTheCompactedHeaderReserve(bool modern) {
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render("%%{init:{'eventmodeling':{'padding':50}}}%%\n" + Body, modern, 300);
        PixelCommand background = actual.Drawing.Commands.First(command => command.Kind == PixelCommandKind.FillRectangle);
        Assert.Equal(new Vector2(50, 50), background.A);
        float right = 0;
        for (int i = 0; i < actual.Scene.Parts.Count; i++) {
            if (actual.Scene.Parts[i].Kind == ScenePartKind.Node)
                right = MathF.Max(right, actual.Scene.PartBounds(i).Max.X);
        }

        Assert.True(actual.Size.X - right >= 50);
    }

    private static string Svg((PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) result) => SvgEncoder.EncodeToString(result.Scene, new RasterOptions());

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LongFrameNames_WrapToMeasuredHostRoomAndKeepSourceIdentity(bool modern, bool qualified) {
        string name = (qualified ? "Shop." : "") + "ReviewTheRequestedOrderBeforeConfirmingPayment";
        string source = "eventmodeling\ntf 1 ui " + name;
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        Assert.True(actual.Size.X < baseline.Size.X - 100);
        Assert.True(actual.Size.Y >= baseline.Size.Y);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        int node = Enumerable.Range(0, actual.Scene.Parts.Count).Single(index => actual.Scene.Parts[index].Kind == ScenePartKind.Node);
        (Vector2 min, Vector2 max) = actual.Scene.PartBounds(node);
        Assert.Equal(node, actual.Scene.HitTest((min + max) / 2, 0));
        GeometryLabel[] labels = actual.Drawing.Labels.Where(label => label.Value != (qualified ? "UI/A: Shop" : "UI/Automation")).ToArray();
        Assert.True(labels.Length > baseline.Drawing.Labels.Count - 1);
        Assert.Equal("ReviewTheRequestedOrderBeforeConfirmingPayment", string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => Assert.Equal(baseline.Drawing.Labels[^1].FontSize, label.FontSize));
        Assert.All(labels, label => Assert.True(label.Left >= min.X && label.Left + label.Width <= max.X));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VeryLongFrameNames_ExpandLaneHeightWithoutLosingCharacters(bool modern) {
        string name = new('W', 200);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render("eventmodeling\ntf 1 ui " + name, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render("eventmodeling\ntf 1 ui " + name, modern, 300);
        GeometryLabel[] labels = actual.Drawing.Labels.Where(label => label.Value.Length > 0 && label.Value.All(character => character == 'W')).ToArray();
        Assert.True(actual.Size.Y > baseline.Size.Y);
        Assert.Equal(name, string.Concat(labels.Select(label => label.Value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoomyFrameNameBudget_KeepsNaturalSvg(bool modern) {
        const string source = "eventmodeling\ntf 1 ui Shop.ReviewTheRequestedOrderBeforeConfirmingPayment";
        Assert.Equal(Svg(Render(source, modern, null)), Svg(Render(source, modern, 2000)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowFrameNames_PreserveAuthoredFontsAndDataRows(bool modern) {
        const string source = "%%{init:{'themeVariables':{'fontSize':'24px'}}}%%\neventmodeling\ntf 1 ui Shop.ReviewTheRequestedOrderBeforeConfirmingPayment [[D]]\ndata D {\nfirst\n  second\n}";
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        Assert.True(actual.Size.X < baseline.Size.X);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        GeometryLabel[] before = baseline.Drawing.Labels.Where(label => label.Value is "first" or "second").ToArray();
        GeometryLabel[] after = actual.Drawing.Labels.Where(label => label.Value is "first" or "second").ToArray();
        Assert.Equal(2, after.Length);
        Assert.Equal(before.Select(label => (label.Value, label.FontSize, label.FontFamily)), after.Select(label => (label.Value, label.FontSize, label.FontFamily)));
        // An authored font size sets the content; Mermaid 13's indigo lane label stays at its own 12 px.
        Assert.All(actual.Drawing.Labels, label => Assert.Equal(modern && IsLaneLabel(label) ? 12 : 24, label.FontSize));
        Assert.Equal(before[1].Left - before[0].Left, after[1].Left - after[0].Left, 3);
        Assert.Equal(before[1].Y - before[0].Y, after[1].Y - after[0].Y, 3);
    }

    private static bool IsLaneLabel(GeometryLabel label) => label.Value.StartsWith("UI/A: ", StringComparison.Ordinal)
        || label.Value.StartsWith("C/RM: ", StringComparison.Ordinal) || label.Value.StartsWith("Stream: ", StringComparison.Ordinal);

    private static (PixelSceneBuilder Drawing, PixelScene Scene, Vector2 Size) Render(string source, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width });
        Assert.True(EventModelingLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        return (drawing, drawing.Build(size.X, size.Y, theme: options.Theme), size);
    }
}
