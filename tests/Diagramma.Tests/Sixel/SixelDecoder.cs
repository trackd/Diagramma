namespace Diagramma.Tests.Sixel;

internal sealed record SixelImage(int Width, int Height, byte[] Pixels, Dictionary<int, (int R, int G, int B)> Registers);

/// <summary>Minimal reference decoder for the subset the encoder emits; strict, so it fails on surprises.</summary>
internal static class SixelDecoder {
    public static SixelImage Decode(string sixel) {
        const string start = "\u001bP0;1q\"1;1;";
        if (!sixel.StartsWith(start, StringComparison.Ordinal) || !sixel.EndsWith("\u001b\\", StringComparison.Ordinal))
            throw new FormatException("Missing sixel introducer or terminator.");
        int i = start.Length;
        int width = Number(sixel, ref i);
        Expect(sixel, ref i, ';');
        int height = Number(sixel, ref i);
        byte[] pixels = new byte[width * height];
        var registers = new Dictionary<int, (int, int, int)>();
        int end = sixel.Length - 2, x = 0, band = 0, color = -1;
        while (i < end) {
            char c = sixel[i];
            switch (c) {
                case '#':
                    i++;
                    color = Number(sixel, ref i);
                    if (i < end && sixel[i] == ';') {
                        i++;
                        if (Number(sixel, ref i) != 2)
                            throw new FormatException("Only RGB color definitions are expected.");
                        Expect(sixel, ref i, ';');
                        int r = Number(sixel, ref i);
                        Expect(sixel, ref i, ';');
                        int g = Number(sixel, ref i);
                        Expect(sixel, ref i, ';');
                        int b = Number(sixel, ref i);
                        if (!registers.TryAdd(color, (r, g, b)))
                            throw new FormatException($"Register {color} defined twice.");
                    }
                    else if (!registers.ContainsKey(color)) {
                        throw new FormatException($"Register {color} selected before definition.");
                    }
                    break;
                case '$':
                    i++;
                    x = 0;
                    break;
                case '-':
                    i++;
                    x = 0;
                    band++;
                    break;
                case '!': {
                    i++;
                    int count = Number(sixel, ref i);
                    Paint(sixel[i++], count);
                    break;
                }
                case >= '?' and <= '~':
                    i++;
                    Paint(c, 1);
                    break;
                default:
                    throw new FormatException($"Unexpected '{c}' at {i}.");
            }
        }
        return new(width, height, pixels, registers);

        void Paint(char value, int count) {
            int mask = value - '?';
            if (mask != 0 && color < 0)
                throw new FormatException("Ink before any color was selected.");
            for (int n = 0; n < count; n++, x++) {
                for (int bit = 0; bit < 6; bit++) {
                    if ((mask & (1 << bit)) == 0)
                        continue;
                    int y = (band * 6) + bit;
                    if (y >= height || x >= width)
                        throw new FormatException("Ink outside the declared canvas.");
                    pixels[(y * width) + x] = (byte)color;
                }
            }
        }
    }

    private static int Number(string text, ref int i) {
        int startIndex = i, value = 0;
        while (i < text.Length && char.IsAsciiDigit(text[i]))
            value = (value * 10) + (text[i++] - '0');
        return i == startIndex ? throw new FormatException($"Expected a number at {i}.") : value;
    }

    private static void Expect(string text, ref int i, char value) {
        if (text[i] != value)
            throw new FormatException($"Expected '{value}' at {i}.");
        i++;
    }
}
