namespace Diagramma.Imaging;

/// <summary>The unit of an iTerm2 width or height.</summary>
public enum ITerm2Unit : byte {
    /// <summary><c>auto</c>: the image's own size.</summary>
    Auto,
    /// <summary>Character cells (a bare number).</summary>
    Cells,
    /// <summary>Pixels (<c>Npx</c>).</summary>
    Pixels,
    /// <summary>Percent of the session's width or height (<c>N%</c>).</summary>
    Percent,
}

/// <summary>The width or height of an iTerm2 inline image. The default is <c>auto</c>.</summary>
/// <param name="Value">The number; not used for <c>auto</c>.</param>
/// <param name="Unit">What the number counts.</param>
public readonly record struct ITerm2Size(int Value, ITerm2Unit Unit) {
    /// <summary>The image's own size.</summary>
    public static ITerm2Size Auto => default;
    /// <summary>A size in character cells.</summary>
    public static ITerm2Size Cells(int count) => new(count, ITerm2Unit.Cells);
    /// <summary>A size in pixels.</summary>
    public static ITerm2Size Pixels(int count) => new(count, ITerm2Unit.Pixels);
    /// <summary>A percentage of the session's size.</summary>
    public static ITerm2Size Percent(int percent) => new(percent, ITerm2Unit.Percent);
}

/// <summary>Options for an iTerm2 inline image.</summary>
public readonly record struct ITerm2Options {
    /// <summary>Displayed width; <c>auto</c> by default.</summary>
    public ITerm2Size Width { get; init; }
    /// <summary>Displayed height; <c>auto</c> by default.</summary>
    public ITerm2Size Height { get; init; }
    /// <summary>Stretch to exactly <see cref="Width"/> × <see cref="Height"/> (<c>preserveAspectRatio=0</c>); by default the aspect ratio is kept.</summary>
    public bool Stretch { get; init; }
    /// <summary>
    /// Base64 characters per part, or 0 for one <c>File=</c> sequence. A positive value sends <c>MultipartFile=</c>, then
    /// <c>FilePart=</c> sequences of at most this many characters (rounded down to a multiple of 4, at least 4), then
    /// <c>FileEnd</c>, for terminals and multiplexers that limit the length of one escape sequence.
    /// </summary>
    public int PartLength { get; init; }
}

/// <summary>
/// iTerm2 inline images: <c>OSC 1337 ; File=inline=1;size=…;width=…;height=…;preserveAspectRatio=… : base64 ST</c>
/// around PNG bytes, or the multipart form. Also understood by WezTerm and others. Writing into a reused writer
/// allocates nothing.
/// </summary>
internal static class ITerm2Encoder {
    private const string Osc = "\u001b]1337;";
    private const string End = "\u001b\\";
    private const int Group = 3072;

    /// <summary>Wraps PNG bytes in an inline-image sequence (or the multipart sequences).</summary>
    public static void Write(IBufferWriter<char> output, ReadOnlySpan<byte> png, in ITerm2Options options = default) {
        ArgumentNullException.ThrowIfNull(output);
        Check(options.Width);
        Check(options.Height);
        ArgumentOutOfRangeException.ThrowIfNegative(options.PartLength, nameof(options));
        bool multipart = options.PartLength > 0;
        TerminalText.Write(output, Osc);
        TerminalText.Write(output, multipart ? "MultipartFile=inline=1;size=" : "File=inline=1;size=");
        TerminalText.Write(output, png.Length);
        TerminalText.Write(output, ";width=");
        Size(output, options.Width);
        TerminalText.Write(output, ";height=");
        Size(output, options.Height);
        TerminalText.Write(output, options.Stretch ? ";preserveAspectRatio=0" : ";preserveAspectRatio=1");
        if (!multipart) {
            TerminalText.Write(output, ":");
            // Encode in 3-byte multiples so only the final group carries padding.
            while (!png.IsEmpty) {
                int take = Math.Min(Group, png.Length);
                TerminalText.Base64(output, png[..take]);
                png = png[take..];
            }
            TerminalText.Write(output, End);
            return;
        }
        TerminalText.Write(output, End);
        int partBytes = Math.Max(1, options.PartLength / 4) * 3;
        while (!png.IsEmpty) {
            int part = Math.Min(partBytes, png.Length);
            TerminalText.Write(output, Osc + "FilePart=");
            for (ReadOnlySpan<byte> rest = png[..part]; !rest.IsEmpty;) {
                int take = Math.Min(Group, rest.Length);
                TerminalText.Base64(output, rest[..take]);
                rest = rest[take..];
            }
            TerminalText.Write(output, End);
            png = png[part..];
        }
        TerminalText.Write(output, Osc + "FileEnd" + End);
    }

    /// <summary>Wraps PNG bytes in an inline-image sequence and returns it as a string.</summary>
    public static string Encode(ReadOnlySpan<byte> png, in ITerm2Options options = default) {
        TextBufferWriter output = TextBufferWriter.Rent();
        try {
            Write(output, png, options);
            return output.ToString();
        }
        finally {
            TextBufferWriter.Return(output);
        }
    }

    private static void Check(ITerm2Size size) {
        if (size.Unit > ITerm2Unit.Percent || size.Value < 0 || (size.Unit != ITerm2Unit.Auto && size.Value == 0))
            throw new ArgumentOutOfRangeException(nameof(size), "Sizes other than auto need a positive value.");
    }

    private static void Size(IBufferWriter<char> output, ITerm2Size size) {
        if (size.Unit == ITerm2Unit.Auto) {
            TerminalText.Write(output, "auto");
            return;
        }
        TerminalText.Write(output, size.Value);
        if (size.Unit == ITerm2Unit.Pixels)
            TerminalText.Write(output, "px");
        else if (size.Unit == ITerm2Unit.Percent)
            TerminalText.Write(output, "%");
    }
}
