using System.Buffers;
using System.Diagnostics.Tracing;
using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Buffers;

/// <summary>Buffers of the shared pools hold what others wrote: none of it may come out in a drawing, and none is given back twice.</summary>
// Alone: while a listener is on, each buffer that any thread rents or returns allocates for the event, in every other test too.
[Collection(SerialAllocations.Name)]
public sealed class PooledBufferTests {
    /// <summary>
    /// Every output of every sample, with the pools full of one pattern and then of another. The profile of a stranger's diagram bounds
    /// what is drawn; the terminal images are small, since each is as long as the PNG.
    /// </summary>
    [Fact]
    public void DirtyPools_ChangeNoOutput() {
        var faults = new List<string>();
        foreach ((string name, string source) in Samples()) {
            string[]? first = null;
            foreach (byte pattern in (ReadOnlySpan<byte>)[0x00, 0xA5, 0x3F]) {
                Dirty(pattern);
                string[] drawn = Outputs(source);
                first ??= drawn;
                for (int i = 0; i < drawn.Length; i++)
                    if (drawn[i] != first[i])
                        faults.Add($"{name}: output {i} with 0x{pattern:x2}");
            }
        }
        Assert.True(faults.Count == 0, string.Join('\n', faults));
    }

    /// <summary>A buffer given back twice is handed to two users at once, and one then draws the other's text.</summary>
    [Fact]
    public void NoBuffer_IsGivenBackTwice() {
        string[] sources = [.. Samples().Select(static sample => sample.Source),
            "flowchart LR\nA[", "sequenceDiagram\nA->>B: x\nend", "flowchart LR\nA[\"" + new string('x', 20_000) + "\"]", "pie\n\"a\" : x"];
        using var pools = new PoolListener();
        var worker = new Thread(() => {
            pools.Watch();
            foreach (string source in sources)
                Outputs(source);
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromMinutes(1)));
        Assert.True(pools.Returned > 100, $"{pools.Returned} buffers seen");
        Assert.True(pools.Twice.Count == 0, string.Join('\n', pools.Twice.Distinct().Take(5)));
    }

    private static IEnumerable<(string Name, string Source)> Samples() {
        var types = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string source in ImagingSamples.FixtureBlocks()) {
            string type = source.Split('\n').FirstOrDefault(static line => line.Length > 0 && char.IsAsciiLetter(line[0])) ?? "";
            type = type.Split(' ', ':')[0];
            int count = types.GetValueOrDefault(type);
            types[type] = count + 1;
            if (count < 2)
                yield return ($"{type} {count}", source);
        }
    }

    private static string[] Outputs(string source) {
        string text = MermaidDiagram.TryArrangeText(source, out TextScene? cells, new TextLayoutOptions { Now = new DateTime(2026, 1, 1) }) ? cells.ToText() : "";
        if (!MermaidDiagram.TryArrange(source, out PixelScene? scene, new PixelLayoutOptions { Now = new DateTime(2026, 1, 1), ImageLabels = true }))
            return [text, "", "", "", "", ""];
        var renderer = new ImageRenderer();
        var security = SecurityProfile.Standard with { MaxRasterPixels = 2_000_000 };
        bool small = scene.CanRasterize(out int width, out int height) && (long)width * height <= security.MaxRasterPixels;
        return [text, renderer.RenderSvg(scene), small ? Convert.ToHexString(renderer.RenderPng(scene)) : "",
            small ? renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Sixel }) : "",
            small ? renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.Kitty }) : "",
            small ? renderer.RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.ITerm2 }) : ""];
    }

    private static void Dirty(byte pattern) {
        Fill<byte>(pattern);
        Fill<char>(pattern);
        Fill<int>(pattern);
        Fill<uint>(pattern);
        Fill<long>(pattern);
        Fill<ulong>(pattern);
        Fill<float>(pattern);
        Fill<double>(pattern);
        Fill<bool>(pattern);
        Fill<Vector2>(pattern);
        Fill<Vector4>(pattern);
        Fill<(Vector2, Vector2)>(pattern);
        Fill<(int, int)>(pattern);
        Fill<GraphConnection>(pattern);

        static void Fill<T>(byte pattern) where T : struct {
            for (int size = 16; size <= 1 << 20; size *= 2) {
                // The thread's own slot, and some of those behind it.
                T[][] held = [ArrayPool<T>.Shared.Rent(size), ArrayPool<T>.Shared.Rent(size), ArrayPool<T>.Shared.Rent(size)];
                foreach (T[] array in held) {
                    // A bool is 0 or 1: another value is no bool that code could have left.
                    MemoryMarshal.AsBytes(array.AsSpan()).Fill(typeof(T) == typeof(bool) ? (byte)(pattern & 1) : pattern);
                    ArrayPool<T>.Shared.Return(array);
                }
            }
        }
    }

    /// <summary>The runtime tells of each buffer that a pool gives and gets, on the thread that does it.</summary>
    private sealed class PoolListener : EventListener {
        private const int Rented = 1, GivenBack = 3;
        private readonly HashSet<(int Buffer, int Size)> _inPool = [];
        private int _thread;

        public List<string> Twice { get; } = [];
        public int Returned { get; private set; }

        public void Watch() => _thread = Environment.CurrentManagedThreadId;

        protected override void OnEventSourceCreated(EventSource eventSource) {
            if (eventSource.Name == "System.Buffers.ArrayPoolEventSource")
                EnableEvents(eventSource, EventLevel.Verbose);
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData) {
            if (Environment.CurrentManagedThreadId != _thread || eventData.Payload is not [int buffer, int size, ..])
                return;
            if (eventData.EventId == Rented) {
                _inPool.Remove((buffer, size));
            }
            else if (eventData.EventId == GivenBack) {
                Returned++;
                if (!_inPool.Add((buffer, size)))
                    Twice.Add(Environment.StackTrace);
            }
        }
    }
}
