namespace Diagramma.Imaging;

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
