using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.IO.Pipelines;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Diagramma.Text;

namespace Diagramma.Tests.Mermaid.Limits;

/// <summary>A drawing stops where it is, for a caller's token and for a profile's deadline, and leaves nothing behind.</summary>
[Collection(SerialAllocations.Name)]
public sealed class CancellationTests {
    private const string Source = "flowchart LR\n  a[Cart] -->|pays| b{Paid?}\n  b --> c[Ship]\n  b --> a";
    private static readonly PixelScene s_scene = MermaidDiagram.Arrange(Source);
    private static readonly TextScene s_text = MermaidDiagram.ArrangeText(Source);

    private static readonly Dictionary<string, Action<CancellationToken>> s_calls = new(StringComparer.Ordinal) {
        ["ToSvg"] = token => MermaidDiagram.ToSvg(Source, cancellationToken: token),
        ["ToPng"] = token => MermaidDiagram.ToPng(Source, cancellationToken: token),
        ["ToTerminal"] = token => MermaidDiagram.ToTerminal(Source, cancellationToken: token),
        ["ToText"] = token => MermaidDiagram.ToText(Source, cancellationToken: token),
        ["WriteSvg"] = token => MermaidDiagram.WriteSvg(Source, new ArrayBufferWriter<byte>(), cancellationToken: token),
        ["WritePng"] = token => MermaidDiagram.WritePng(Source, new ArrayBufferWriter<byte>(), cancellationToken: token),
        ["Arrange"] = token => MermaidDiagram.Arrange(Source, cancellationToken: token),
        ["Arrange document"] = token => MermaidDiagram.Arrange(Parsed(), cancellationToken: token),
        ["TryArrange document"] = token => MermaidDiagram.TryArrange(Parsed(), out _, cancellationToken: token),
        ["TryArrange"] = token => MermaidDiagram.TryArrange(Source, out _, cancellationToken: token),
        ["ArrangeText"] = token => MermaidDiagram.ArrangeText(Source, cancellationToken: token),
        ["ArrangeText document"] = token => MermaidDiagram.ArrangeText(Parsed(), cancellationToken: token),
        ["TryArrangeText document"] = token => MermaidDiagram.TryArrangeText(Parsed(), out _, cancellationToken: token),
        ["TryArrangeText"] = token => MermaidDiagram.TryArrangeText(Source, out _, cancellationToken: token),
        ["builder ToSvg"] = token => Built().ToSvg(cancellationToken: token),
        ["builder ToPng"] = token => Built().ToPng(cancellationToken: token),
        ["builder WriteSvg"] = token => Built().WriteSvg(new ArrayBufferWriter<byte>(), cancellationToken: token),
        ["builder WritePng"] = token => Built().WritePng(new ArrayBufferWriter<byte>(), cancellationToken: token),
        ["builder ToTerminal"] = token => Built().ToTerminal(cancellationToken: token),
        ["builder ToText"] = token => Built().ToText(cancellationToken: token),
        ["builder Arrange"] = token => Built().Arrange(cancellationToken: token),
        ["RenderSvg"] = token => new ImageRenderer().RenderSvg(s_scene, cancellationToken: token),
        ["TryRenderSvg"] = token => new ImageRenderer().TryRenderSvg(s_scene, out _, cancellationToken: token),
        ["RenderPng"] = token => new ImageRenderer().RenderPng(s_scene, cancellationToken: token),
        ["TryRenderPng"] = token => new ImageRenderer().TryRenderPng(s_scene, out _, cancellationToken: token),
        ["RenderTerminal"] = token => new ImageRenderer().RenderTerminal(s_scene, cancellationToken: token),
        ["RenderPng of text"] = token => new ImageRenderer().RenderPng(s_text, cancellationToken: token),
        ["RenderSvg of text"] = token => new ImageRenderer().RenderSvg(s_text, cancellationToken: token),
        ["Kitty"] = token => new ImageRenderer().RenderTerminal(s_scene, new ImageOptions { Protocol = ImageProtocol.Kitty }, token),
        ["ITerm2"] = token => new ImageRenderer().RenderTerminal(s_scene, new ImageOptions { Protocol = ImageProtocol.ITerm2 }, token),
    };

    public static TheoryData<string> Calls() => [.. s_calls.Keys];

    private static MermaidDocument Parsed() => new MermaidParserContext().Parse(Source);
    private static FlowchartBuilder Built() => MermaidDiagram.Flowchart().Nodes("Cart", "Paid").Edge("Cart", "Paid", "pays");

    [Theory]
    [MemberData(nameof(Calls))]
    public void CancelledToken_StopsTheCallWithThatToken(string call) {
        using var stop = new CancellationTokenSource();
        s_calls[call](stop.Token); // one that nobody cancels changes nothing
        stop.Cancel();
        Assert.Equal(stop.Token, Assert.Throws<OperationCanceledException>(() => s_calls[call](stop.Token)).CancellationToken);
    }

    /// <summary>The token is looked at while the call runs, not only before it.</summary>
    [Theory]
    [MemberData(nameof(Calls))]
    public void TokenCancelledDuringTheCall_StopsIt(string call) {
        int checks = 0;
        using (WorkWatch.Begin(() => checks++))
            s_calls[call](default);
        Assert.True(checks > 0, "Nothing in this call looks at its token.");
        using var stop = new CancellationTokenSource();
        int seen = 0;
        using (WorkWatch.Begin(() => {
            if (++seen == (checks + 1) / 2)
                stop.Cancel();
        }))
            Assert.Equal(stop.Token, Assert.Throws<OperationCanceledException>(() => s_calls[call](stop.Token)).CancellationToken);
        Assert.InRange(seen, 1, ((checks + 1) / 2) + 1);
    }

    [Fact]
    public void TokenCancelledFromAnotherThread_StopsALargeLayoutSoon() {
        var source = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < 1500; i++)
            source.Append('n').Append(i).Append("-->n").Append((i * 7 + 1) % 1500).Append('\n').Append('n').Append(i).Append("-->n").Append((i * 13 + 5) % 1500).Append('\n');
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        long start = Stopwatch.GetTimestamp();
        Assert.Throws<OperationCanceledException>(void () => {
            while (true)
                MermaidDiagram.ToSvg(source.ToString(), cancellationToken: stop.Token);
        });
        Assert.InRange(Stopwatch.GetElapsedTime(start), TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deadline_StopsARunningLayout(bool text) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(Source);
        SecurityProfile late = SecurityProfile.Standard with { Deadline = TimeSpan.FromTicks(1) };
        bool Draw(SecurityProfile? security) => text
            ? OrNull.ArrangeText(document, new TextLayoutOptions { Security = security }) is not null
            : OrNull.Arrange(document, new PixelLayoutOptions { Security = security }) is not null;

        int all = 0, before = 0;
        using (WorkWatch.Begin(() => all++))
            Assert.True(Draw(null));
        using (WorkWatch.Begin(() => before++))
            Assert.False(Draw(late));
        Assert.True(before < all, $"{before} of {all} checks were passed.");
        Diagnostic only = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.DeadlineExceeded, only.Code);
        Assert.True(Draw(null));
        Assert.True(document.Diagnostics.IsEmpty);
    }

    /// <summary>A caller's token stops a drawing under a profile too, and is no deadline.</summary>
    [Fact]
    public void TokenUnderADeadline_ThrowsForTheToken() {
        using var stop = new CancellationTokenSource();
        var options = new PixelLayoutOptions { Security = SecurityProfile.Strict };
        using (WorkWatch.Begin(stop.Cancel))
            Assert.Throws<OperationCanceledException>(() => MermaidDiagram.Arrange(Source, options, stop.Token));
        Assert.NotNull(MermaidDiagram.Arrange(Source, options));
    }

    /// <summary>
    /// The web editor's own way: one parser context and one renderer for every drawing, a width to fit, and the strict profile with its
    /// deadline. A stop at any point throws for the token, and the drawing after it is the one the editor would have shown.
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\n  a[Cart] -->|pays| b{Paid?}\n  subgraph s [Later]\n    c --> d\n  end\n  b --> c\n  b --> a")]
    [InlineData("---\nconfig:\n  layout: elk\n---\nflowchart TD\n  a --> b & c\n  b --> d\n  c --> d")]
    [InlineData("swimlane-beta LR\n  subgraph one\n    a --> b\n  end\n  subgraph two\n    c\n  end\n  b --> c")]
    [InlineData("sequenceDiagram\n  A->>B: hello\n  loop often\n    B-->>A: hi\n  end")]
    [InlineData("stateDiagram-v2\n  [*] --> Open\n  state Open {\n    x --> y\n  }\n  Open --> [*]")]
    public void EditorsDrawing_StopsForTheTokenAndDrawsTheNext(string source) {
        using var reader = new MermaidParserContext();
        var images = new ImageRenderer();
        SecurityProfile security = SecurityProfile.Strict with { Deadline = TimeSpan.FromMinutes(5) };
        string? Draw(CancellationToken token) {
            MermaidDocument document = reader.Parse(source);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 400, Security = security }, token);
            return scene is not null && images.TryRenderSvg(scene, out string? svg, new ImageOptions { Security = security }, token) ? svg : null;
        }

        string? expected = Draw(default);
        Assert.NotNull(expected);
        int checks = 0;
        using (WorkWatch.Begin(() => checks++))
            Assert.Equal(expected, Draw(default));
        Assert.True(checks > 10, $"{checks} checks");
        for (int at = 1; at < checks; at += Math.Max(1, checks / 20)) {
            using var stop = new CancellationTokenSource();
            int seen = 0;
            using (WorkWatch.Begin(() => {
                if (++seen == at)
                    stop.Cancel();
            }))
                Assert.Equal(stop.Token, Assert.Throws<OperationCanceledException>(() => Draw(stop.Token)).CancellationToken);
            Assert.Equal(expected, Draw(default));
        }
    }

    public static TheoryData<string> Fixtures() =>
        [.. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison"), "*.mmd").Select(Path.GetFileNameWithoutExtension).OfType<string>().Where(name => !name.Contains('-'))];

    /// <summary>
    /// Stops a drawing of each type at many of its checks. Every buffer has to be back in the pool, and the next drawing on the same
    /// thread has to be the one that a drawing without a stop gives, messages included.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void StoppedDrawing_LeavesNothingBehind(string type) {
        const int Stops = 12;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Comparison", type + ".mmd")));
        var options = new PixelLayoutOptions { Now = new DateTime(2026, 1, 7) };
        var renderer = new ImageRenderer();
        using var rented = new RentedBuffers();
        foreach (string output in (string[])["svg", "png", "sixel", "text"]) {
            string Draw() {
                string drawn = output == "text" ? OrNull.ArrangeText(document, new TextLayoutOptions { Now = options.Now })?.ToString() ?? ""
                    : OrNull.Arrange(document, options) is not { } scene ? ""
                    : output == "svg" ? renderer.RenderSvg(scene)
                    : output == "png" ? Convert.ToBase64String(renderer.RenderPng(scene))
                    : renderer.RenderTerminal(scene);
                return drawn + string.Join('\n', document.Diagnostics.ToArray());
            }

            _ = Draw();
            string expected = Draw();
            int checks = 0;
            using (WorkWatch.Begin(() => checks++))
                _ = Draw();
            for (int stop = 0; stop < Math.Min(Stops, checks); stop++) {
                int at = 1 + (int)((long)stop * checks / Math.Min(Stops, checks)), seen = 0;
                rented.Clear();
                Assert.Throws<OperationCanceledException>(() => {
                    using (WorkWatch.Begin(() => {
                        if (++seen == at)
                            throw new OperationCanceledException();
                    }))
                        _ = Draw();
                });
                TextBufferWriter.Rent().Dispose(); // the one each thread keeps for its next drawing
                Assert.True(rented.Count == 0, $"{output}, stopped at check {at} of {checks}: {rented.Count} buffers are not back.");
                Assert.Equal(expected, Draw());
            }
        }
    }

    /// <summary>What this thread has rented from the shared pools and not given back.</summary>
    private sealed class RentedBuffers : EventListener {
        private readonly HashSet<int> _out = [];
        private readonly int _thread = Environment.CurrentManagedThreadId;

        public int Count => _out.Count;
        public void Clear() => _out.Clear();

        protected override void OnEventSourceCreated(EventSource eventSource) {
            if (eventSource.Name == "System.Buffers.ArrayPoolEventSource")
                EnableEvents(eventSource, EventLevel.Verbose);
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData) {
            const int Rented = 1, Returned = 3;
            if (Environment.CurrentManagedThreadId != _thread || eventData.Payload is not [int buffer, ..])
                return;
            if (eventData.EventId == Rented)
                _out.Add(buffer);
            else if (eventData.EventId == Returned)
                _out.Remove(buffer);
        }
    }

    [Fact]
    public async Task WriteSvgAndWritePng_WriteWhatTheOthersReturn() {
        var buffer = new ArrayBufferWriter<byte>();
        MermaidDiagram.WriteSvg(Source, buffer, DiagramTheme.Default, 500);
        Assert.Equal(MermaidDiagram.ToSvg(Source, DiagramTheme.Default, 500), Encoding.UTF8.GetString(buffer.WrittenSpan));

        var pipe = new Pipe(new PipeOptions(pauseWriterThreshold: 0));
        MermaidDiagram.WritePng(Source, pipe.Writer, DiagramTheme.Default);
        await pipe.Writer.CompleteAsync();
        ReadResult read = await pipe.Reader.ReadAsync();
        Assert.Equal(MermaidDiagram.ToPng(Source, DiagramTheme.Default), read.Buffer.ToArray());
    }

    [Fact]
    public void WriteSvg_OfAFaultySource_WritesNothing() {
        var buffer = new ArrayBufferWriter<byte>();
        Assert.Throws<MermaidException>(() => MermaidDiagram.WriteSvg("flowchart LR\na[", buffer));
        Assert.Throws<MermaidException>(() => MermaidDiagram.WritePng("flowchart LR\na[", buffer));
        Assert.Equal(0, buffer.WrittenCount);
        Assert.Throws<ArgumentNullException>(() => MermaidDiagram.WriteSvg(Source, null!));
        Assert.Throws<ArgumentNullException>(() => MermaidDiagram.WritePng(Source, null!));
        FlowchartBuilder faulty = MermaidDiagram.Flowchart().Raw("a[");
        Assert.Throws<MermaidException>(() => faulty.WriteSvg(buffer));
        Assert.Throws<MermaidException>(() => faulty.WritePng(buffer));
        Assert.Equal(0, buffer.WrittenCount);
        Assert.Throws<ArgumentNullException>(() => Built().WriteSvg(null!));
        Assert.Throws<ArgumentNullException>(() => Built().WritePng(null!));
    }
}
