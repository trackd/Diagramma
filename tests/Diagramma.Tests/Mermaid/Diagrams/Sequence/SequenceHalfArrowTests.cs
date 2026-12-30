using System.Globalization;
using System.Text.RegularExpressions;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Half heads and central connections as Mermaid 13.0.0 draws them (diagram-sequence render/arrows.ts; probed with
/// tools/mermaid-comparison): v12's marker shapes, turned with the line, so a head's top is on the left of the message's travel.
/// </summary>
public sealed partial class SequenceHalfArrowTests {
    private static string Svg(string body) => FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
        "sequenceDiagram\nparticipant A\nparticipant B\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());

    // The head's points, after the one message line drawn at that height.
    private static (float LineY, float[] Ys, float[] Xs) Head(string svg) {
        Match line = MessageLinePattern().Match(svg);
        Match head = HeadPattern().Match(svg, line.Index + line.Length);
        Assert.True(line.Success && head.Success);
        float[] numbers = [.. head.Groups[1].Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(n => float.Parse(n, CultureInfo.InvariantCulture))];
        if (head.Groups[2].Success)
            numbers = [float.Parse(head.Groups[2].Value, CultureInfo.InvariantCulture), float.Parse(head.Groups[3].Value, CultureInfo.InvariantCulture),
                float.Parse(head.Groups[4].Value, CultureInfo.InvariantCulture), float.Parse(head.Groups[5].Value, CultureInfo.InvariantCulture)];
        return (float.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture),
            [.. numbers.Where((_, i) => i % 2 == 1)], [.. numbers.Where((_, i) => i % 2 == 0)]);
    }

    [Theory]
    // Rightwards, a top head is above the line; leftwards, below it (13.0.0: `B-|\A` with A first draws it 0.75 to 8.75 below).
    [InlineData("A-|\\B: x", true)]
    [InlineData("B-|\\A: x", false)]
    [InlineData("A-|/B: x", false)]
    [InlineData("B-|/A: x", true)]
    [InlineData("A-\\\\B: x", true)]
    [InlineData("B-//A: x", true)]
    // A reversed head sits at the sender and keeps the travel's side: `B/|-A` (leftwards) has its top below.
    [InlineData("B/|-A: x", false)]
    [InlineData("A/|-B: x", true)]
    [InlineData("A\\\\-B: x", false)]
    public void HalfHead_TopIsOnTheLeftOfTheTravel(string message, bool above) {
        (float lineY, float[] ys, _) = Head(Svg(message));
        float reach = above ? lineY - ys.Min() : ys.Max() - lineY;
        Assert.InRange(reach, 6.9f, 7.3f);
    }

    [Fact]
    public void SolidHalfHead_IsV12sMarkerAtMermaid13sPlace() {
        // 13.0.0, lifeline at 275: line to 268, head 260.1,107.05 270.1,115.05 260.1,115.05 on a line at 114.3 (10 by 8).
        (float lineY, float[] ys, float[] xs) = Head(Svg("A-|\\B: x"));
        Assert.Equal(10, xs.Max() - xs.Min(), 0.01f);
        Assert.Equal(8, ys.Max() - ys.Min(), 0.01f);
        Assert.Equal(0.75f, ys.Max() - lineY, 0.01f);
    }

    [Fact]
    public void CentralConnection_IsAFilledCircle() {
        string svg = Svg("A->>()B: to centre");
        Match circle = CirclePattern().Match(svg);
        Assert.True(circle.Success);
        Assert.DoesNotContain("fill=\"none\"", circle.Value, StringComparison.Ordinal);
    }

    [Theory]
    // 13.0.0, lifeline at 275: circle at 275 r 5, head 256.1 to 266.1 and 10 tall, so its tip stops 3.9 px short of the circle.
    [InlineData("A->>()B: to centre", 1)]
    [InlineData("B->>()A: leftwards", -1)]
    [InlineData("A()->>()B: both ends", 1)]
    public void CentralConnection_HeadStopsShortOfTheCircle(string message, int direction) {
        string svg = Svg(message);
        (_, float[] ys, float[] xs) = Head(svg);
        float[] centers = [.. CircleCenterPattern().Matches(svg).Select(match => float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))];
        Assert.NotEmpty(centers);
        // The target's circle: the right one for a rightward message, the left one for a leftward one.
        float cx = direction > 0 ? centers.Max() : centers.Min();
        Assert.Equal(10, xs.Max() - xs.Min(), 0.01f);
        Assert.Equal(10, ys.Max() - ys.Min(), 0.01f);
        float tip = direction > 0 ? xs.Max() : xs.Min();
        Assert.Equal(5 + 3.9f, direction * (cx - tip), 0.01f);
    }

    // 13.0.0 (heads probe, lifeline B at 275): the line ends the lifeline's half, messageEndGap (3 redux, 0 classic) and arrowGap 3
    // short, 4 more at a central circle, and v12's marker sits on that end by its reference point (render/arrows.ts HEADS): the
    // filled head 10 by 10 with its tip 4.9 short (1.9 classic), the async dart's tip 3.25 (0.25), the cross's reach 4 (1).
    [Theory]
    [InlineData("A->>B: x", false, 4.9f)]
    [InlineData("A->>B: x", true, 1.9f)]
    [InlineData("A-)B: x", false, 3.25f)]
    [InlineData("A-)B: x", true, 0.25f)]
    [InlineData("A-xB: x", false, 4f)]
    [InlineData("A-xB: x", true, 1f)]
    [InlineData("A->>()B: x", false, 8.9f)]
    [InlineData("A-)()B: x", false, 7.25f)]
    [InlineData("A-x()B: x", false, 8f)]
    [InlineData("A-x()B: x", true, 5f)]
    public void Heads_StopWhere13StopsThem(string message, bool classic, float short_) {
        string svg = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nparticipant A\nparticipant B\n" + message,
            new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions());
        (_, float[] ys, float[] xs) = Head(svg);
        float lifeline = LifelinePattern().Matches(svg).Select(match => float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).Max();
        Assert.Equal(short_, lifeline - xs.Max(), 0.01f);
        if (message.Contains(">>", StringComparison.Ordinal)) {
            Assert.Equal(10, xs.Max() - xs.Min(), 0.01f);
            Assert.Equal(10, ys.Max() - ys.Min(), 0.01f);
        }
    }

    [Fact]
    public void CentralConnection_MovesAHalfHeadBack4Px() {
        // 13.0.0, lifeline at 275: `A-|\()B` ends its line at 264 and the head's tip at 266.1, 8.9 px short of the circle's centre.
        string svg = Svg("A-|\\()B: x");
        (_, _, float[] xs) = Head(svg);
        float cx = float.Parse(CircleCenterPattern().Match(svg).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal(8.9f, cx - xs.Max(), 0.01f);
    }

    // Each against 13.0.0 (probed with tools/mermaid-comparison): the column it reports on the bad line, the 4th.
    [Theory]
    [InlineData("A->>(B: x", 5)]
    [InlineData("A->>)B: x", 5)]
    [InlineData("A->>()(): x", 7)]
    [InlineData("A->>( )B: x", 5)]
    [InlineData("A()B: x", 4)]
    [InlineData("A->>B(): x", 6)]
    [InlineData("()A->>B: x", 1)]
    [InlineData("A()->>: x", 7)]
    [InlineData("A-|B: x", 5)]
    [InlineData("A-\\B: x", 2)]
    [InlineData("A|\\-B: x", 6)]
    [InlineData("A-|\\: x", 5)]
    [InlineData("A/|B: x", 5)]
    [InlineData("A-|\\\\B: x", 5)]
    [InlineData("A-/|B: x", 2)]
    [InlineData("A--/B: x", 2)]
    [InlineData("A/-B: x", 5)]
    [InlineData("A\\\\\\-B: x", 7)]
    public void MalformedCentralAndHalfArrows_FailWhere13Fails_AndTheRestIsRead(string message, int column) {
        const string head = "sequenceDiagram\nparticipant A\nparticipant B\n";
        using MermaidDocument document = Diagramma.Mermaid.Parsing.SceneParser.Parse(head + message + "\nA->>B: after");
        Diagnostic error = document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(head.Length + column - 1, error.Span.Start);
        // Recovery: the next line is still read.
        bool after = false;
        foreach (SequenceMessage read in document.Descendants<SequenceMessage>())
            after |= read.Text.SequenceEqual("after");
        Assert.True(after);
    }

    [Theory]
    // 13.0.0 accepts these: `A(` is a participant, and a half head takes a central connection at either end.
    [InlineData("A(->>B: x")]
    [InlineData("A-|\\()B: x")]
    [InlineData("A()-//B: x")]
    [InlineData("A //- B: x")]
    [InlineData("A--|\\()B: x")]
    [InlineData("A()--//B: x")]
    [InlineData("A\\\\--B: x")]
    public void CentralAndHalfArrowVariants_AreAccepted(string message) =>
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nparticipant A\nparticipant B\n" + message));

    // 13.0.0 (arrows probe, A's lifeline at 75 and B's at 275): every line starts at the lifeline's 1 px half, or 3 more where a head
    // sits there, and ends the half, messageEndGap (3 redux, 0 classic) but at `->`, and arrowGap 3 before a solid head short
    // (layout/geometry.ts messageX), so a half head's line ends 7 or 4 px short in the redux family and 4 or 1 in the classic one.
    [Theory]
    [InlineData("A->B: x", false, 1, 1)]
    [InlineData("A->B: x", true, 1, 1)]
    [InlineData("A->>B: x", false, 1, 7)]
    [InlineData("A->>B: x", true, 1, 4)]
    [InlineData("A-|\\B: x", false, 1, 7)]
    [InlineData("A-|\\B: x", true, 1, 4)]
    [InlineData("A-\\\\B: x", false, 1, 4)]
    [InlineData("A-\\\\B: x", true, 1, 1)]
    [InlineData("A/|-B: x", false, 4, 4)]
    [InlineData("A/|-B: x", true, 4, 1)]
    [InlineData("A\\\\-B: x", false, 1, 4)]
    [InlineData("A\\\\-B: x", true, 1, 1)]
    [InlineData("A<<->>B: x", false, 7, 7)]
    [InlineData("A<<->>B: x", true, 4, 4)]
    public void MessageLine_StartsAndEndsWhere13DrawsIt(string message, bool classic, float start, float end) {
        string svg = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\nparticipant A\nparticipant B\n" + message,
            new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions());
        float[] lifelines = [.. LifelinePattern().Matches(svg).Select(match => float.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))];
        Match line = MessageLineEndsPattern().Match(svg);
        Assert.True(line.Success);
        float x1 = float.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture), x2 = float.Parse(line.Groups[3].Value, CultureInfo.InvariantCulture);
        Assert.Equal(start, MathF.Min(x1, x2) - lifelines.Min(), 0.01f);
        Assert.Equal(end, lifelines.Max() - MathF.Max(x1, x2), 0.01f);
    }

    [GeneratedRegex("<line x1=\"([\\d.]+)\" y1=\"([\\d.]+)\" x2=\"([\\d.]+)\" y2=\"\\2\" stroke=\"[^\"]+\" stroke-width=\"1.5\"")]
    private static partial Regex MessageLineEndsPattern();

    [GeneratedRegex("<circle cx=\"([\\d.]+)\" cy=\"[\\d.]+\" r=\"5\"")]
    private static partial Regex CircleCenterPattern();

    [GeneratedRegex("<line x1=\"[\\d.]+\" y1=\"([\\d.]+)\" x2=\"[\\d.]+\" y2=\"\\1\" stroke=\"[^\"]+\" stroke-width=\"1.5\"")]
    private static partial Regex MessageLinePattern();

    [GeneratedRegex("<polygon points=\"([^\"]+)\"|<line x1=\"([\\d.]+)\" y1=\"([\\d.]+)\" x2=\"([\\d.]+)\" y2=\"([\\d.]+)\"")]
    private static partial Regex HeadPattern();

    [GeneratedRegex("<line x1=\"([\\d.]+)\" y1=\"[\\d.]+\" x2=\"\\1\" y2=\"[\\d.]+\" stroke=\"[^\"]+\" stroke-width=\"2\"")]
    private static partial Regex LifelinePattern();

    [GeneratedRegex("<circle [^>]*r=\"5\"[^>]*>")]
    private static partial Regex CirclePattern();
}
