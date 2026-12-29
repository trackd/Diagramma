using Diagramma.Imaging;

namespace Diagramma.Mermaid;

/// <summary>Where a browser opens a link of a flowchart node or a class.</summary>
public enum MermaidLinkTarget : byte {
    /// <summary>As the page decides, which is mostly the same tab.</summary>
    Default,
    /// <summary>The same tab or frame (<c>_self</c>).</summary>
    Self,
    /// <summary>A new tab or window (<c>_blank</c>).</summary>
    Blank,
    /// <summary>The frame around this one (<c>_parent</c>).</summary>
    Parent,
    /// <summary>The whole window (<c>_top</c>).</summary>
    Top,
}

/// <summary>Writes the URLs of links, which are checked before they reach the source.</summary>
internal static class SourceLinks {
    /// <summary>What an unsafe URL becomes, as in Mermaid's own sanitizer.</summary>
    internal const string Blank = "about:blank";

    /// <summary>Writes the statement that makes a node a link.</summary>
    internal static void Click(MermaidSource source, string name, string url, string? tooltip, MermaidLinkTarget target) {
        CheckTarget(target);
        ArgumentNullException.ThrowIfNull(url);
        string id = source.Names.Use(name).Id!;
        SourceText output = source.Tail;
        output.Write("click ");
        output.Write(id);
        output.Write(" href ");
        Quoted(output, url);
        if (tooltip is not null) {
            output.Write(' ');
            SourceWriter.Quoted(output, tooltip, isMarkdown: false, TextPlace.Flowchart);
        }
        Target(output, target);
        output.Write('\n');
    }

    /// <summary>
    /// Writes the URL in quotes. A URL that the SVG writer would not keep, such as <c>javascript:</c> in any spelling, becomes
    /// <see cref="Blank"/>. What could end the statement or be read as Mermaid syntax is percent-encoded, which a browser
    /// reads as the same address.
    /// </summary>
    internal static void Quoted(SourceText output, string url) {
        output.Write('"');
        Write(output, url);
        output.Write('"');
    }

    /// <summary>Writes the URL as <see cref="Quoted"/> does, without the quotes.</summary>
    /// <param name="output">Where to.</param>
    /// <param name="url">The URL.</param>
    /// <param name="unquoted">
    /// Whether it stands without quotes, as in a sequence diagram, where <c>#</c> starts a comment and <c>;</c> ends the line. Both are
    /// then percent-encoded too, so a fragment does not work there.
    /// </param>
    internal static void Write(SourceText output, string url, bool unquoted = false) {
        ArgumentNullException.ThrowIfNull(url);
        string safe = SvgLinks.Check(url, relativeOnly: false) ?? Blank;
        int start = 0;
        Span<byte> bytes = stackalloc byte[4];
        for (int at = 0; at < safe.Length; at++) {
            char value = safe[at];
            bool encode = value switch {
                <= ' ' or '"' or '<' or '>' or '\\' or '^' or '`' or '{' or '|' or '}' or '\u007F' => true,
                >= '\u0080' and <= '\u009F' or '\u2028' or '\u2029' => true,
                '%' => at + 1 < safe.Length && safe[at + 1] == '%', // a Mermaid comment or directive
                '#' => unquoted,
                ';' => unquoted || EndsCode(safe.AsSpan(0, at)), // `#quot;` and the like are entity codes to Mermaid
                _ => false,
            };
            if (!encode)
                continue;
            output.Write(safe.AsSpan(start, at - start));
            int length = Encoding.UTF8.GetBytes([value], bytes);
            foreach (byte part in bytes[..length]) {
                output.Write('%');
                output.Write(Hex(part >> 4));
                output.Write(Hex(part & 15));
            }
            start = at + 1;
        }
        output.Write(safe.AsSpan(start));
    }

    /// <summary>Writes a space and the target, if there is one.</summary>
    internal static void Target(SourceText output, MermaidLinkTarget target) {
        output.Write(target switch {
            MermaidLinkTarget.Default => "",
            MermaidLinkTarget.Self => " _self",
            MermaidLinkTarget.Blank => " _blank",
            MermaidLinkTarget.Parent => " _parent",
            MermaidLinkTarget.Top => " _top",
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        });
    }

    internal static void CheckTarget(MermaidLinkTarget target) {
        if (target > MermaidLinkTarget.Top)
            throw new ArgumentOutOfRangeException(nameof(target));
    }

    private static bool EndsCode(ReadOnlySpan<char> before) {
        int at = before.Length - 1;
        while (at >= 0 && char.IsAsciiLetterOrDigit(before[at]))
            at--;
        return at >= 0 && at < before.Length - 1 && before[at] == '#';
    }

    private static char Hex(int digit) => (char)(digit < 10 ? '0' + digit : 'A' + digit - 10);
}
