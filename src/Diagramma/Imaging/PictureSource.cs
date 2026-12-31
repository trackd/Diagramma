using System.Buffers.Binary;
using System.Buffers.Text;
using System.IO.Compression;
using System.Text.Unicode;

namespace Diagramma.Imaging;

/// <summary>
/// The Mermaid source inside a picture (<see cref="PixelLayoutOptions.IncludeSource"/>): in an SVG a <c>&lt;source&gt;</c> of
/// <see cref="Namespace"/> in the <c>&lt;metadata&gt;</c>, in a PNG an <c>iTXt</c> chunk with the keyword <c>Mermaid</c>. Reading takes
/// files of strangers: it goes through a file once, looks at the first source only, never holds more than <see cref="MaxBytes"/> of
/// text, knows no DTD and no entities but XML's own five, and answers false to whatever is damaged.
/// </summary>
internal static class PictureSource {
    /// <summary>The longest source, in UTF-8 bytes, that is written and read. A longer one is left out of the picture.</summary>
    internal const int MaxBytes = 8 * 1024 * 1024;
    /// <summary>What the compressor's own rent of 8 KiB is below: the pool keeps one array of a size for each thread.</summary>
    private const int LeastRent = 8193;
    /// <summary>A shorter source gains nothing worth a compressor.</summary>
    private const int LeastCompressed = 128;
    /// <summary>The longest character reference: <c>&amp;#x0010FFFF;</c>.</summary>
    private const int LongestReference = 12;

    /// <summary>
    /// Leaves the source out of every picture, whatever the options say. Only this library's own tests set it: thousands of them compare the
    /// drawings of two sources, or look for a word that no drawing may have.
    /// </summary>
    internal static bool IsLeftOut { get; set; }

    private static ReadOnlySpan<byte> Namespace => "urn:diagramma"u8;
    private static ReadOnlySpan<byte> Keyword => "Mermaid\0"u8;
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // An XML reader turns a carriage return into a line feed unless it is written as a reference.
    private static readonly SearchValues<char> s_escaped = SearchValues.Create("&<>\r");
    private static readonly SearchValues<char> s_notInXml = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\v\f\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F\uFFFE\uFFFF");
    private static readonly SearchValues<byte> s_special = SearchValues.Create("&\r"u8);
    private static readonly SearchValues<byte> s_tagMarks = SearchValues.Create("\"'>"u8);
    private static readonly SearchValues<byte> s_space = SearchValues.Create(" \t\r\n"u8);
    private static readonly SearchValues<byte> s_nameEnd = SearchValues.Create(" \t\r\n=/>"u8);

    /// <summary>Whether a source is short enough to be written.</summary>
    private static bool Fits(ReadOnlySpan<char> source, out int bytes) {
        bytes = 0;
        // No character is less than a byte, so a longer text isn't even counted.
        return source.Length <= MaxBytes && (bytes = Encoding.UTF8.GetByteCount(source)) <= MaxBytes;
    }

    /// <summary>Writes the metadata of an SVG. A source with characters that XML can't hold is written as Base64.</summary>
    internal static void WriteSvg(IBufferWriter<byte> output, ReadOnlySpan<char> source) {
        if (!Fits(source, out int bytes))
            return;
        output.Write("<metadata><source xmlns=\""u8);
        output.Write(Namespace);
        if (source.ContainsAny(s_notInXml)) {
            output.Write("\" encoding=\"base64\">"u8);
            WriteBase64(output, source, bytes);
        }
        else {
            output.Write("\">"u8);
            WriteText(output, source);
        }
        output.Write("</source></metadata>\n"u8);
    }

    private static void WriteText(IBufferWriter<byte> output, ReadOnlySpan<char> text) {
        while (!text.IsEmpty) {
            int plain = text.IndexOfAny(s_escaped);
            WriteUtf8(output, plain < 0 ? text : text[..plain]);
            if (plain < 0)
                return;
            output.Write(text[plain] switch { '&' => "&amp;"u8, '<' => "&lt;"u8, '>' => "&gt;"u8, _ => "&#13;"u8 });
            text = text[(plain + 1)..];
        }
    }

    private static void WriteUtf8(IBufferWriter<byte> output, ReadOnlySpan<char> text) {
        while (!text.IsEmpty) {
            Utf8.FromUtf16(text, output.GetSpan(Math.Min(text.Length * 3, 4096)), out int read, out int written);
            output.Advance(written);
            text = text[read..];
        }
    }

    private static void WriteBase64(IBufferWriter<byte> output, ReadOnlySpan<char> source, int bytes) {
        byte[] rented = ArrayPool<byte>.Shared.Rent(Math.Max(bytes, LeastRent));
        try {
            Encoding.UTF8.GetBytes(source, rented);
            Span<byte> target = output.GetSpan(Base64.GetMaxEncodedToUtf8Length(bytes));
            Base64.EncodeToUtf8(rented.AsSpan(0, bytes), target, out _, out int written);
            output.Advance(written);
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>Writes the chunk of a PNG, which stands before the image's data. The text is compressed when that makes it shorter.</summary>
    internal static void WritePng(IBufferWriter<byte> output, ReadOnlySpan<char> source, PngCompression compression) {
        if (!Fits(source, out int bytes))
            return;
        // The keyword, whether it is compressed and how, and two empty texts: its language and the keyword in it.
        int head = Keyword.Length + 4, plain = head + bytes;
        bool compress = compression != PngCompression.Stored && bytes >= LeastCompressed;
        // Behind the text there is room for the longest that a compressor makes of it.
        int room = compress ? plain + (bytes / 8) + 64 : 0;
        byte[] rented = ArrayPool<byte>.Shared.Rent(Math.Max(plain + room, LeastRent));
        try {
            Span<byte> data = rented.AsSpan(0, plain);
            data[..head].Clear();
            Keyword.CopyTo(data);
            Encoding.UTF8.GetBytes(source, data[head..]);
            if (compress) {
                using var packed = new MemoryStream(rented, plain, room);
                packed.Write(data[..head]);
                using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
                    zlib.Write(data[head..]);
                if (packed.Position < plain) {
                    data = rented.AsSpan(plain, (int)packed.Position);
                    data[Keyword.Length] = 1;
                }
            }
            PngEncoder.WriteChunk(output, "iTXt"u8, data);
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>Reads the source back from a PNG or an SVG in UTF-8.</summary>
    internal static string? Read(ReadOnlySpan<byte> picture) =>
        picture.StartsWith(PngSignature) ? ReadPng(picture[PngSignature.Length..]) : ReadSvg(picture);

    private static string? ReadPng(ReadOnlySpan<byte> chunks) {
        while (chunks.Length >= 12) {
            uint length = BinaryPrimitives.ReadUInt32BigEndian(chunks);
            if (length > (uint)(chunks.Length - 12))
                return null;
            ReadOnlySpan<byte> chunk = chunks.Slice(4, 4 + (int)length), data = chunk[4..];
            if (chunk.StartsWith("IEND"u8))
                return null;
            if (chunk.StartsWith("iTXt"u8) && data.StartsWith(Keyword))
                return Checksums.Crc32(chunk) == BinaryPrimitives.ReadUInt32BigEndian(chunks[(4 + chunk.Length)..]) ? ReadText(data[Keyword.Length..]) : null;
            chunks = chunks[(8 + chunk.Length)..];
        }
        return null;
    }

    private static string? ReadText(ReadOnlySpan<byte> data) {
        if (data.Length < 2 || data[0] > 1 || data[1] != 0)
            return null;
        bool isCompressed = data[0] == 1;
        data = data[2..];
        for (int i = 0; i < 2; i++) {
            int end = data.IndexOf((byte)0);
            if (end < 0)
                return null;
            data = data[(end + 1)..];
        }
        return data.Length > MaxBytes ? null : isCompressed ? Inflate(data) : Text(data);
    }

    /// <summary>A few bytes can hold gigabytes of text, so it stops at <see cref="MaxBytes"/>.</summary>
    private static string? Inflate(ReadOnlySpan<byte> data) {
        var text = new ByteBuffer(Math.Min(data.Length * 4, MaxBytes));
        try {
            using var zlib = new ZLibStream(new MemoryStream(data.ToArray(), writable: false), CompressionMode.Decompress);
            for (int read; (read = zlib.Read(text.GetSpan(4096))) > 0;) {
                text.Advance(read);
                if (text.Length > MaxBytes)
                    return null;
            }
        }
        catch (InvalidDataException) {
            return null;
        }
        return Text(text.Span);
    }

    private static string? Text(ReadOnlySpan<byte> utf8) => utf8.Length <= MaxBytes && Utf8.IsValid(utf8) ? Encoding.UTF8.GetString(utf8) : null;

    /// <summary>Goes from tag to tag. Another program may have written the file again, so the namespace may have a prefix, declared further out.</summary>
    private static string? ReadSvg(ReadOnlySpan<byte> file) {
        if (file.StartsWith("\uFEFF"u8))
            file = file[3..];
        int start = file.IndexOfAnyExcept(s_space);
        if (start < 0 || file[start] != '<')
            return null;
        ReadOnlySpan<byte> prefix = default;
        while (file.IndexOf((byte)'<') is var open and >= 0) {
            file = file[open..];
            int length = file.StartsWith("<!--"u8) ? After(file, 4, "-->"u8)
                : file.StartsWith("<![CDATA["u8) ? After(file, 9, "]]>"u8)
                : file.StartsWith("<?"u8) ? After(file, 2, "?>"u8)
                : file.StartsWith("<!"u8) ? -1 // a DTD, in which entities are made
                : TagLength(file);
            if (length < 0)
                return null;
            ReadOnlySpan<byte> tag = file[..length];
            file = file[length..];
            if (tag[1] is (byte)'!' or (byte)'?' or (byte)'/')
                continue;
            int nameEnd = tag.IndexOfAny(s_nameEnd);
            ReadOnlySpan<byte> name = tag[1..nameEnd];
            if (!Attributes(tag[nameEnd..], ref prefix, out bool isOurs, out bool isBase64))
                return null;
            int colon = name.IndexOf((byte)':');
            if (name[(colon + 1)..].SequenceEqual("source"u8) && (colon < 0 ? isOurs : !prefix.IsEmpty && name[..colon].SequenceEqual(prefix)))
                return tag[^2] == '/' ? null : ReadElement(file, name, isBase64);
        }
        return null;

        static int After(ReadOnlySpan<byte> file, int from, ReadOnlySpan<byte> end) {
            return file[from..].IndexOf(end) is var at and >= 0 ? from + at + end.Length : -1;
        }
    }

    /// <summary>The length of a tag; a <c>&gt;</c> in a value doesn't end it. -1 when nothing does.</summary>
    private static int TagLength(ReadOnlySpan<byte> file) {
        for (int at = 1; file[at..].IndexOfAny(s_tagMarks) is var mark and >= 0;) {
            at += mark + 1;
            byte found = file[at - 1];
            if (found == '>')
                return at;
            int close = file[at..].IndexOf(found);
            if (close < 0)
                return -1;
            at += close + 1;
        }
        return -1;
    }

    /// <summary>Looks for the namespace and the encoding in a tag's attributes; false when they are damaged.</summary>
    private static bool Attributes(ReadOnlySpan<byte> rest, ref ReadOnlySpan<byte> prefix, out bool isOurs, out bool isBase64) {
        isOurs = isBase64 = false;
        while (true) {
            rest = rest.TrimStart(" \t\r\n"u8);
            if (rest.IsEmpty || rest[0] is (byte)'>' or (byte)'/')
                return true;
            int end = rest.IndexOfAny(s_nameEnd);
            ReadOnlySpan<byte> name = rest[..end];
            rest = rest[end..].TrimStart(" \t\r\n"u8);
            if (name.IsEmpty || rest.IsEmpty || rest[0] != '=')
                return false;
            rest = rest[1..].TrimStart(" \t\r\n"u8);
            if (rest.IsEmpty || rest[0] is not ((byte)'"' or (byte)'\'') || rest[1..].IndexOf(rest[0]) is not (var close and >= 0))
                return false;
            ReadOnlySpan<byte> value = rest.Slice(1, close);
            rest = rest[(close + 2)..];
            if (name.SequenceEqual("encoding"u8)) {
                isBase64 = value.SequenceEqual("base64"u8);
            }
            else if (value.SequenceEqual(Namespace) && name.StartsWith("xmlns"u8)) {
                if (name.Length == 5)
                    isOurs = true;
                else if (name[5] == ':')
                    prefix = name[6..];
            }
        }
    }

    private static string? ReadElement(ReadOnlySpan<byte> file, ReadOnlySpan<byte> name, bool isBase64) {
        int length = file.IndexOf((byte)'<');
        // Nothing but its own end may follow the text. No reference is longer than twelve bytes, so more than that for each byte is no source of ours.
        if (length < 0 || length > (long)MaxBytes * LongestReference || !file[length..].StartsWith("</"u8) || !file[(length + 2)..].StartsWith(name))
            return null;
        byte[] rented = ArrayPool<byte>.Shared.Rent(Math.Max(length, 1));
        try {
            int written = Unescape(file[..length], rented);
            if (written < 0)
                return null;
            Span<byte> text = rented.AsSpan(0, written);
            if (isBase64) {
                if (Base64.DecodeFromUtf8InPlace(text, out written) != OperationStatus.Done)
                    return null;
                text = text[..written];
            }
            return Text(text);
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>The text of an element, which is never longer than what stands for it; -1 for a reference that XML itself doesn't know.</summary>
    private static int Unescape(ReadOnlySpan<byte> raw, Span<byte> text) {
        int written = 0;
        while (!raw.IsEmpty) {
            int plain = raw.IndexOfAny(s_special);
            if (plain < 0)
                plain = raw.Length;
            raw[..plain].CopyTo(text[written..]);
            written += plain;
            raw = raw[plain..];
            if (raw.IsEmpty)
                break;
            if (raw[0] == '\r') {
                text[written++] = (byte)'\n';
                raw = raw[(raw.Length > 1 && raw[1] == '\n' ? 2 : 1)..];
                continue;
            }
            int end = raw[..Math.Min(raw.Length, LongestReference)].IndexOf((byte)';');
            if (end < 0 || !Reference(raw[1..end], out Rune rune))
                return -1;
            written += rune.EncodeToUtf8(text[written..]);
            raw = raw[(end + 1)..];
        }
        return written;
    }

    private static bool Reference(ReadOnlySpan<byte> name, out Rune rune) {
        rune = default;
        if (name.StartsWith("#"u8)) {
            bool isHex = name.StartsWith("#x"u8);
            name = name[(isHex ? 2 : 1)..];
            return Utf8Parser.TryParse(name, out uint value, out int read, isHex ? 'X' : 'D') && read == name.Length
                && Rune.TryCreate(value, out rune) && (value >= ' ' || value is '\t' or '\n' or '\r');
        }
        char named = name.SequenceEqual("amp"u8) ? '&' : name.SequenceEqual("lt"u8) ? '<' : name.SequenceEqual("gt"u8) ? '>'
            : name.SequenceEqual("quot"u8) ? '"' : name.SequenceEqual("apos"u8) ? '\'' : '\0';
        rune = new Rune(named);
        return named != 0;
    }
}
