using System.Security.Cryptography;

namespace Diagramma.Mermaid.Comparison;

/// <summary>
/// 64-bit hashes of source text, not the same in every process: nobody can write names that all fall together. Nothing that is shown or written depends on
/// their values.
/// </summary>
internal static class TextHash {
    private static readonly ulong s_seed = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong))) | 1;

    public static ulong Add(ulong hash, ulong value) {
        hash = (hash ^ value ^ s_seed) * 0x9E3779B97F4A7C15;
        hash ^= hash >> 32;
        hash *= 0xD6E8FEB86659FD93;
        return (hash ^ (hash >> 29)) is var mixed and not 0 ? mixed : 1;
    }

    /// <summary>A name or a label, with every run of white space as one space; 0 for an empty one.</summary>
    public static ulong Of(ReadOnlySpan<char> text) {
        text = text.Trim();
        if (text.IsEmpty)
            return 0;
        if (MermaidText.NeedsDecoding(text))
            text = MermaidText.Decode(text).AsSpan().Trim();
        return AddText(1, text);
    }

    /// <summary>Text as it is written, with every run of white space as one space.</summary>
    public static ulong AddText(ulong hash, ReadOnlySpan<char> text) {
        bool space = false;
        foreach (char c in text) {
            if (char.IsWhiteSpace(c)) {
                space = true;
                continue;
            }
            hash = Add(hash, space ? c | 0x10000u : c);
            space = false;
        }
        return hash;
    }

    /// <summary>
    /// The rest of a statement, without white space, quotes and comments. With <paramref name="wordsOnly"/>, without the signs between what is in it too,
    /// so that one more of those is no change of it.
    /// </summary>
    public static ulong AddStatement(ulong hash, ReadOnlySpan<char> text, bool wordsOnly) {
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (c == '%' && i + 1 < text.Length && text[i + 1] == '%' && text[..i].TrimEnd(' ') is [] or [.., '\n' or '\t']) {
                int end = text[i..].IndexOf('\n');
                if (end < 0)
                    break;
                i += end;
                continue;
            }
            if (!char.IsWhiteSpace(c) && c is not ('"' or '\'') && (!wordsOnly || char.IsLetterOrDigit(c)))
                hash = Add(hash, c);
        }
        return hash;
    }
}
