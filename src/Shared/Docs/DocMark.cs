using System.Buffers.Binary;
using System.IO.Compression;
using Diagramma.Mermaid;

namespace Diagramma.Shared.Docs;

/// <summary>
/// Marks the pictures that <c>diagramma docs</c> makes, so that it never replaces one that somebody else made, and compares pictures.
/// </summary>
internal static class DocMark {
    // The end of an SVG file: a comment.
    private static ReadOnlySpan<byte> Comment => "<!-- diagramma docs -->\n"u8;

    // A text chunk of a PNG, with its length and its checksum.
    private static ReadOnlySpan<byte> Text => "tEXtSoftware\0diagramma docs"u8;

    // The signature and the header chunk.
    private const int PngStart = 8 + 25;

    internal static byte[] Add(byte[] picture, bool isPng) {
        if (!isPng)
            return [.. picture, .. Comment];
        byte[] chunk = new byte[4 + Text.Length + 4];
        BinaryPrimitives.WriteInt32BigEndian(chunk, Text.Length - 4);
        Text.CopyTo(chunk.AsSpan(4));
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(4 + Text.Length), Crc(Text));
        return [.. picture.AsSpan(0, PngStart), .. chunk, .. picture.AsSpan(PngStart)];
    }

    internal static bool IsIn(ReadOnlySpan<byte> picture, bool isPng) => isPng
        ? picture.Length > PngStart + 4 + Text.Length && picture[(PngStart + 4)..].StartsWith(Text)
        : picture.TrimEnd("\r\n"u8).EndsWith(Comment[..^1]);

    /// <summary>
    /// Whether two pictures are the same. Git may have changed the ends of an SVG's lines, and another version of .NET may pack the same
    /// pixels of a PNG in another way.
    /// </summary>
    internal static bool AreSame(byte[] one, byte[] other, bool isPng) =>
        one.AsSpan().SequenceEqual(other) || (isPng ? SourceIn(one) == SourceIn(other) && Unpacked(one) is { } pixels && Unpacked(other) is { } others && pixels.AsSpan().SequenceEqual(others)
            : System.Text.Encoding.UTF8.GetString(one).ReplaceLineEndings("\n") == System.Text.Encoding.UTF8.GetString(other).ReplaceLineEndings("\n"));

    private static string? SourceIn(byte[] png) => MermaidDiagram.TryReadSource(png, out string? source) ? source : null;

    /// <summary>All that a PNG says but its Mermaid source, with its pixels unpacked; null for what is no PNG.</summary>
    private static byte[]? Unpacked(byte[] png) {
        try {
            using MemoryStream packed = new(), all = new();
            for (int at = 8; at < png.Length;) {
                int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
                ReadOnlySpan<byte> kind = png.AsSpan(at + 4, 4);
                // The source is packed too, and compared on its own.
                if (!kind.SequenceEqual("iTXt"u8))
                    (kind.SequenceEqual("IDAT"u8) ? packed : all).Write(png.AsSpan(at + (kind.SequenceEqual("IDAT"u8) ? 8 : 4), length + (kind.SequenceEqual("IDAT"u8) ? 0 : 4)));
                at += length + 12;
            }
            packed.Position = 0;
            using var pixels = new ZLibStream(packed, CompressionMode.Decompress);
            byte[] part = new byte[81920];
            for (int read; (read = pixels.Read(part)) > 0;) {
                // More than any picture that is drawn here: 16 megapixels with four bytes, and a byte for each line.
                if (all.Length > 80 * 1024 * 1024)
                    return null;
                all.Write(part, 0, read);
            }
            return all.ToArray();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or OverflowException) {
            return null;
        }
    }

    private static uint Crc(ReadOnlySpan<byte> bytes) {
        uint crc = uint.MaxValue;
        foreach (byte value in bytes) {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) * 0xedb88320);
        }
        return ~crc;
    }
}
