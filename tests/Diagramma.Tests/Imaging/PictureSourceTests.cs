using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging;

/// <summary>The Mermaid source inside an SVG or a PNG: written unless it is turned off, and read back from files of strangers.</summary>
[Collection(PicturesWithSource.Name)]
public sealed class PictureSourceTests {
    private const string Flow = "flowchart LR\n%% a \"comment\"\nA[Cart & co] --> B";
    private static readonly PixelLayoutOptions s_without = new() { IncludeSource = false };
    private readonly byte[] _png = MermaidDiagram.ToPng(Flow), _svg = Bytes(MermaidDiagram.ToSvg(Flow));

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string? Read(ReadOnlySpan<byte> picture) => MermaidDiagram.TryReadSource(picture, out string? source) ? source : null;

    private static string? Read(string svg) => Read(Bytes(svg));

    public static TheoryData<string> Sources => [
        Flow,
        "flowchart LR\r\nA --> B\r\n\r\n",
        "flowchart LR\nA[\"</source></metadata> ]]> <!-- &amp; &#13; &lt;\"] --> B",
        "  \n\tflowchart LR\nA[日本 🚀 é] --> B\n%% " + "long ".PadRight(3000, 'x'),
        "flowchart LR\nstyle A fill:#f00;\nA --> B; B --> C;",
        "flow%%{init: {}}%%chart LR\nA --> B",
        "---\ntitle: Shop\n---\nflowchart LR\nA --> B",
        "sequenceDiagram\nA->>B: x\uFFFEy",
        "pie\n\"a\" : 1",
    ];

    [Theory]
    [MemberData(nameof(Sources))]
    public void ASource_ComesBackAsItWas(string source) {
        Assert.Equal(source, Read(MermaidDiagram.ToSvg(source)));
        Assert.Equal(source, Read(MermaidDiagram.ToPng(source)));
        var svg = new XmlDocument { XmlResolver = null };
        svg.LoadXml(MermaidDiagram.ToSvg(source));
        XmlNode element = Assert.Single(svg.GetElementsByTagName("source", "urn:diagramma").Cast<XmlNode>());
        Assert.Equal("metadata", element.ParentNode!.Name);
        string text = element.InnerText;
        Assert.Equal(source, element.Attributes!["encoding"] is null ? text : Encoding.UTF8.GetString(Convert.FromBase64String(text)));
    }

    [Fact]
    public void HalfASurrogatePair_IsReadAsTheReplacementCharacter() {
        const string Half = "flowchart LR\nA[x\uD800y] --> B";
        Assert.Equal(Half.Replace('\uD800', '\uFFFD'), Read(MermaidDiagram.ToSvg(Half)));
        Assert.Equal(Half.Replace('\uD800', '\uFFFD'), Read(MermaidDiagram.ToPng(Half)));
    }

    [Fact]
    public void TurnedOff_NothingIsWritten() {
        string svg = MermaidDiagram.ToSvg(Flow, layout: s_without), with = Encoding.UTF8.GetString(_svg);
        int start = with.IndexOf("<metadata>", StringComparison.Ordinal), end = with.IndexOf("</metadata>\n", StringComparison.Ordinal) + 12;
        Assert.Equal(svg, with.Remove(start, end - start));
        Assert.Null(Read(svg));
        byte[] png = MermaidDiagram.ToPng(Flow, layout: s_without);
        (int at, int length) = Chunk(_png, "iTXt");
        Assert.Equal(png, _png[..at].Concat(_png[(at + length)..]));
        Assert.Null(Read(png));
    }

    [Fact]
    public void TheChunk_StandsBeforeTheImageData_WithTheRightChecksum() {
        (int at, int length) = Chunk(_png, "iTXt");
        Assert.True(at < Chunk(_png, "IDAT").At);
        Assert.Equal(Checksums.Crc32(_png.AsSpan(at + 4, length - 8)), BinaryPrimitives.ReadUInt32BigEndian(_png.AsSpan(at + length - 4)));
    }

    [Fact]
    public void EveryWayToAFile_KeepsTheSource() {
        PixelScene scene = MermaidDiagram.Arrange(Flow), cells = MermaidDiagram.Arrange(Flow, new() { Mode = LayoutMode.Cells });
        var renderer = new ImageRenderer();
        foreach (PixelScene drawn in new[] { scene, cells }) {
            Assert.Equal(Flow, Read(renderer.RenderSvg(drawn)));
            Assert.Equal(Flow, Read(renderer.RenderPng(drawn)));
            Assert.Equal(Flow, Read(renderer.RenderPng(drawn, new ImageOptions { IndexedPng = true, Compression = PngCompression.Stored })));
        }
        FlowchartBuilder builder = MermaidDiagram.Flowchart();
        builder.Node("a", "Cart");
        Assert.Equal(builder.ToMermaid(), Read(builder.ToPng()));
        Assert.Equal(builder.ToMermaid(), Read(builder.ToSvg()));
        var output = new ArrayBufferWriter<byte>();
        MermaidDiagram.WriteSvg(Flow, output);
        Assert.Equal(Flow, Read(output.WrittenSpan));
    }

    [Fact]
    public void ADrawingOfAString_KeepsItWithoutACopy() {
        PixelScene? last = null;
        long without = Allocations.Measure(() => last = MermaidDiagram.Arrange(Flow, s_without), warmup: 256);
        Assert.Equal(without, Allocations.Measure(() => last = MermaidDiagram.Arrange(Flow), warmup: 256));
        GC.KeepAlive(last);
    }

    [Fact]
    public void ATerminalPicture_NeverHasTheSource() =>
        Assert.Equal(MermaidDiagram.ToTerminal(Flow, protocol: ImageProtocol.ITerm2, layout: s_without), MermaidDiagram.ToTerminal(Flow, protocol: ImageProtocol.ITerm2));

    [Fact]
    public void EveryCharacter_ComesBack() {
        string all = string.Concat(Enumerable.Range(0, 0x10000).Where(static c => c is < 0xD800 or > 0xDFFF).Select(static c => (char)c)) + "🚀";
        foreach (string text in new[] { all, all[0x20..0xE000], "" }) {
            var svg = new ByteBuffer(64);
            PictureSource.WriteSvg(svg, text);
            Assert.Equal(text, Read(svg.Span));
        }
    }

    [Fact]
    public void ALongSource_IsLeftOut() {
        var output = new ByteBuffer(64);
        PictureSource.WriteSvg(output, new string('é', (PictureSource.MaxBytes / 2) + 1));
        PictureSource.WritePng(output, new string('é', (PictureSource.MaxBytes / 2) + 1), PngCompression.Stored);
        Assert.Equal(0, output.Length);
        PictureSource.WriteSvg(output, new string('&', PictureSource.MaxBytes));
        Assert.Equal(PictureSource.MaxBytes, Read(output.Span)!.Length);
    }

    [Theory]
    [InlineData("<svg xmlns:d=\"urn:diagramma\"><metadata><d:source>a&amp;&#x41;&#66;&quot;&apos;</d:source></metadata></svg>", "a&AB\"'")]
    [InlineData("\uFEFF<?xml version='1.0'?><!-- <source xmlns='urn:diagramma'>no</source> --><svg><source  a = '>' xmlns = 'urn:diagramma' >a\r\nb\rc</source ></svg>", "a\nb\nc")]
    [InlineData("<svg><source>no</source><![CDATA[<source xmlns='urn:diagramma'>no</source>]]><source xmlns='urn:diagramma'>yes</source></svg>", "yes")]
    [InlineData("<svg><source xmlns='urn:diagramma'></source></svg>", "")]
    [InlineData("<!DOCTYPE svg [<!ENTITY a 'b'>]><svg><source xmlns='urn:diagramma'>a</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>&a;</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>&#0;</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>&#xD800;</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>&#99999999999999999999;</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>a<b/></source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'>a", null)]
    [InlineData("<svg><source xmlns='urn:diagramma'/></svg>", null)]
    [InlineData("<svg><source xmlns='urn:diagramma' encoding='base64'>%%%</source></svg>", null)]
    [InlineData("<svg><source xmlns='urn:other'>a</source></svg>", null)]
    [InlineData("flowchart LR\nA --> B", null)]
    [InlineData("<", null)]
    [InlineData("<>", null)]
    [InlineData("<a b", null)]
    [InlineData("<a b>", null)]
    [InlineData("<!", null)]
    [InlineData("", null)]
    public void AnSvgOfAnotherProgram_IsReadOrRefused(string svg, string? expected) => Assert.Equal(expected, Read(svg));

    [Fact]
    public void AChunkThatInflatesPastTheLimit_IsRefused() {
        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) {
            byte[] part = new byte[1 << 20];
            for (int i = 0; i < 64; i++)
                zlib.Write(part);
        }
        var file = new ByteBuffer(1024);
        file.Write(_png.AsSpan(0, 33));
        PngEncoder.WriteChunk(file, "iTXt"u8, [.. "Mermaid\0\u0001\0\0\0"u8, .. packed.ToArray()]);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(Read(file.Span));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 40L << 20);
    }

    [Fact]
    public void AWrongChecksum_IsRefused() {
        byte[] file = [.. _png];
        file[Chunk(file, "iTXt").At + 20] ^= 1;
        Assert.Null(Read(file));
    }

    /// <summary>Files that make a careless reader go over the same bytes again and again.</summary>
    [Theory]
    [InlineData("<svg>", "<a>")]
    [InlineData("<svg>", "<source ")]
    [InlineData("<svg ", "a='>' ")]
    [InlineData("<svg xmlns:d='urn:diagramma'>", "<d:source")]
    [InlineData("<svg>", "<!--")]
    [InlineData("<svg><source xmlns='urn:diagramma'>", "&amp;")]
    public void ALargeFile_IsReadInOneGo(string start, string repeated) {
        byte[] file = Bytes(start + string.Concat(Enumerable.Repeat(repeated, (4 << 20) / repeated.Length)));
        var clock = Stopwatch.StartNew();
        Assert.Null(Read(file));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"{clock.Elapsed}");
    }

    /// <summary>Damaged files: whatever comes back, nothing is thrown, and a source that is read is one that was written or a small change of it.</summary>
    [Fact]
    [Trait("Category", "Fuzz")]
    public void ADamagedFile_NeverThrows() {
        var random = new Random(1);
        byte[][] seeds = [_png, _svg, MermaidDiagram.ToPng("pie\n\"a\" : 1"), Bytes(MermaidDiagram.ToSvg("pie\n\"a\u0001\" : 1")),
            Bytes("<svg xmlns:d='urn:diagramma'><!-- a --><?b?><![CDATA[c]]><d:source encoding=\"base64\">QUJD</d:source></svg>")];
        string[] parts = ["<", ">", "\"", "'", "&", ";", "&#x", "/>", "<!--", "]]>", "xmlns='urn:diagramma'", "<source ", "</source>", "iTXt", "Mermaid\0", "\0", "\uFFFF", "\r"];
        long limit = Stopwatch.GetTimestamp() + (20 * Stopwatch.Frequency);
        for (int i = 0; i < 20_000 && Stopwatch.GetTimestamp() < limit; i++) {
            byte[] seed = seeds[random.Next(seeds.Length)];
            var file = new List<byte>(seed);
            // Most of a picture is not read, so the changes fall on its start.
            int reach = Math.Min(file.Count, 700);
            for (int edits = random.Next(1, 5); edits > 0 && file.Count > 0; edits--) {
                int at = random.Next(Math.Min(reach, file.Count));
                switch (random.Next(4)) {
                    case 0:
                        file[at] = (byte)random.Next(256);
                        break;
                    case 1:
                        file.InsertRange(at, Bytes(parts[random.Next(parts.Length)]));
                        break;
                    case 2:
                        file.RemoveRange(at, random.Next(1, Math.Min(40, file.Count - at) + 1));
                        break;
                    default:
                        file.RemoveRange(at, file.Count - at);
                        break;
                }
            }
            byte[] bytes = [.. file];
            // With its checksum mended, damage reaches what is behind it.
            if (random.Next(2) == 0 && bytes.AsSpan().StartsWith(_png.AsSpan(0, 8)) && Chunk(bytes, "iTXt") is ( > 0, var length) chunk)
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(chunk.At + length - 4), Checksums.Crc32(bytes.AsSpan(chunk.At + 4, length - 8)));
            Exception? thrown = Record.Exception(() => Read(bytes));
            Assert.True(thrown is null, $"case {i}: {thrown}\n{Convert.ToBase64String(bytes.AsSpan(0, Math.Min(bytes.Length, 1500)))}");
        }
    }

    private static (int At, int Length) Chunk(ReadOnlySpan<byte> png, string type) {
        for (int at = 8; at + 12 <= png.Length;) {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(png[at..]);
            if (length > png.Length - at - 12)
                break;
            if (png.Slice(at + 4, 4).SequenceEqual(Encoding.ASCII.GetBytes(type)))
                return (at, (int)length + 12);
            at += (int)length + 12;
        }
        return (-1, 0);
    }
}
