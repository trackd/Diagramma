using static Diagramma.Text.Fonts.OpenTypeFont;

namespace Diagramma.Text.Fonts;

/// <summary>
/// Finds an installed font by the name of its family, in the folders where Windows, macOS and Linux keep fonts. Of each file it reads the names and the
/// weight alone, and nothing is kept: a font may be installed while the program runs.
/// </summary>
internal static class SystemFonts {
    private const int Regular = 400, SemiBold = 600, Bold = 700, NormalWidth = 5;
    /// <summary>What is read of a file at most for its list of tables, for its names and for a collection's list of fonts.</summary>
    private const int MaxHeader = 12 + (64 * 16), MaxNames = 1 << 16, MaxFonts = 256;

    /// <summary>A font that has the name: where it is, and how far it is from the style that is looked for.</summary>
    private readonly record struct Found(string Path, int Index, int Weight, int Width, bool Italic) {
        internal int Distance(int weight) => Math.Abs(Weight - weight) + (Math.Abs(Width - NormalWidth) * 1000);
    }

    /// <summary>The folders, whether they exist or not.</summary>
    internal static string[] Folders() {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows()) {
            return [Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts")];
        }

        if (OperatingSystem.IsMacOS())
            return ["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library", "Fonts")];
        return ["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local", "share", "fonts"), Path.Combine(home, ".fonts")];
    }

    /// <summary>The font of a family with its bold and italic ones, or null when no folder has a font of that name that can be drawn.</summary>
    internal static FontFile? Find(string family, ReadOnlySpan<string> folders) {
        string wanted = Clean(family);
        if (wanted.Length == 0)
            return null;
        var found = new List<Found>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 8, IgnoreInaccessible = true, AttributesToSkip = 0 };
        byte[] buffer = ArrayPool<byte>.Shared.Rent(MaxNames);
        try {
            foreach (string folder in folders) {
                if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder))
                    continue;
                foreach (string path in Directory.EnumerateFiles(folder, "*", options)) {
                    if (Path.GetExtension(path.AsSpan()) is not { Length: 4 } type
                        || !(type.Equals(".ttf", StringComparison.OrdinalIgnoreCase) || type.Equals(".otf", StringComparison.OrdinalIgnoreCase) || type.Equals(".ttc", StringComparison.OrdinalIgnoreCase))) {
                        continue;
                    }

                    try {
                        Read(path, wanted, buffer, found);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
                        // A file that this user may not read, or that went away: the next one.
                    }
                }
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
        // The order in which a folder gives its files is not the same everywhere.
        found.Sort(static (a, b) => string.CompareOrdinal(a.Path, b.Path) is not 0 and var order ? order : a.Index.CompareTo(b.Index));
        FontFile? bold = Load(found, Bold, italic: false), italic = Load(found, Regular, italic: true), both = Load(found, Bold, italic: true);
        return Load(found, Regular, italic: false, bold, italic, both) ?? italic ?? bold ?? both;
    }

    private static FontFile? Load(List<Found> fonts, int weight, bool italic, FontFile? bold = null, FontFile? slanted = null, FontFile? both = null) {
        while (true) {
            int best = -1;
            for (int i = 0; i < fonts.Count; i++) {
                Found font = fonts[i];
                if (font.Italic == italic && (font.Weight >= SemiBold) == (weight >= SemiBold) && (best < 0 || font.Distance(weight) < fonts[best].Distance(weight)))
                    best = i;
            }
            if (best < 0)
                return null;
            try {
                return new FontFile(fonts[best].Path, fonts[best].Index) { Bold = bold, Italic = slanted, BoldItalic = both };
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentOutOfRangeException) {
                // It can't be drawn, as a font of pictures: the next best.
                fonts.RemoveAt(best);
            }
        }
    }

    private static void Read(string path, string wanted, byte[] buffer, List<Found> found) {
        using Microsoft.Win32.SafeHandles.SafeFileHandle file = File.OpenHandle(path);
        ReadOnlySpan<byte> head = Part(file, buffer, 0, 12 + (MaxFonts * 4));
        if (!head.StartsWith("ttcf"u8)) {
            ReadFont(file, path, 0, 0, wanted, buffer, found);
            return;
        }
        Span<uint> starts = stackalloc uint[(int)Math.Min(U32(head, 8), MaxFonts)];
        for (int i = 0; i < starts.Length; i++)
            starts[i] = U32(head, 12 + (i * 4));
        for (int i = 0; i < starts.Length; i++)
            ReadFont(file, path, i, starts[i], wanted, buffer, found);
    }

    private static void ReadFont(Microsoft.Win32.SafeHandles.SafeFileHandle file, string path, int index, long start, string wanted, byte[] buffer, List<Found> found) {
        ReadOnlySpan<byte> head = Part(file, buffer, start, MaxHeader);
        (uint names, uint length) = Entry(head, "name"u8);
        (uint style, uint size) = Entry(head, "OS/2"u8);
        (uint header, uint headerSize) = Entry(head, "head"u8);
        if (length == 0 || !HasFamily(Part(file, buffer, names, (int)Math.Min(length, MaxNames)), wanted))
            return;
        if (size >= 64 && Part(file, buffer, style, 64) is { Length: 64 } metrics) {
            found.Add(new(path, index, U16(metrics, 4), U16(metrics, 6), (U16(metrics, 62) & 1) != 0));
            return;
        }
        // Courier of macOS has no OS/2 table: its header says which one is bold and which italic.
        int traits = headerSize >= 46 && Part(file, buffer, header, 46) is { Length: 46 } old ? U16(old, 44) : 0;
        found.Add(new(path, index, (traits & 1) != 0 ? Bold : Regular, NormalWidth, (traits & 2) != 0));
    }

    private static (uint Start, uint Length) Entry(ReadOnlySpan<byte> head, ReadOnlySpan<byte> tag) {
        for (int at = 12, end = Math.Min(head.Length - 15, 12 + (U16(head, 4) * 16)); at < end; at += 16) {
            if (head[at..].StartsWith(tag))
                return (U32(head, at + 8), U32(head, at + 12));
        }

        return default;
    }

    private static ReadOnlySpan<byte> Part(Microsoft.Win32.SafeHandles.SafeFileHandle file, byte[] buffer, long start, int length) {
        int count = 0;
        while (count < length && RandomAccess.Read(file, buffer.AsSpan(count, length - count), start + count) is > 0 and var read)
            count += read;
        return buffer.AsSpan(0, count);
    }
}
