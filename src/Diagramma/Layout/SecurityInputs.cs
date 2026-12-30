using System.Buffers;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Layout;

/// <summary>What a <see cref="SecurityProfile"/> does to arrange: the resolvers it narrows and the parts it rewrites.</summary>
internal static class SecurityInputs {
    /// <summary>The options with the resolvers <see cref="SecurityProfile.References"/> allows.</summary>
    internal static LayoutSettings Narrow(in LayoutSettings options, SecurityProfile security) => security.References switch {
        ReferencePolicy.None => options with { ImageResolver = null, IconResolver = null, Security = null },
        ReferencePolicy.Checked => options with {
            ImageResolver = options.ImageResolver is { } images ? new CheckedImages(images, security.Links == LinkPolicy.RelativeOnly, security.Hosts, plain: true) : null,
            IconResolver = options.IconResolver is { } icons ? new CheckedIcons(icons) : null,
            Security = null,
        },
        _ when security.Hosts is not null && options.ImageResolver is { } images =>
            options with { ImageResolver = new CheckedImages(images, relativeOnly: false, security.Hosts, plain: false), Security = null },
        _ => options with { Security = null },
    };

    /// <summary>Drops the links and callbacks the profile does not keep, and applies its BiDi policy to the parts' text.</summary>
    internal static void Filter(PixelScene scene, SecurityProfile security) {
        scene.Security = security;
        if (security.Hosts is null && security.KeepUncheckedLinks && security.KeepCallbacks && security.Bidi is BidiPolicy.Default or BidiPolicy.Keep)
            return;
        bool relativeOnly = security.Links == LinkPolicy.RelativeOnly;
        // Label links were checked as they were read, so only a narrower policy drops more of them.
        if (!security.KeepUncheckedLinks && security.Links is LinkPolicy.None or LinkPolicy.RelativeOnly)
            scene.MapLabelLinks(security.Links, static (_, links, label) => links == LinkPolicy.None || Imaging.Svg.SvgLinks.Check(label.Link!.Url, relativeOnly: true) is null ? null : label.Link);
        if (security.Hosts is { } allowed)
            scene.MapLabelLinks(allowed, static (_, hosts, label) => Imaging.Svg.SvgLinks.Check(label.Link!.Url, relativeOnly: false, hosts) is null ? null : label.Link);
        scene.MapParts(part => {
            ScenePart kept = part;
            if (security.Hosts is { } hosts && part.Link is { } named && Imaging.Svg.SvgLinks.Check(named.Url, relativeOnly: false, hosts) is null)
                kept = kept with { Link = null };
            if (!security.KeepUncheckedLinks && part.Link is { } link && (security.Links == LinkPolicy.None || !link.TryGetSafeUrl(relativeOnly, out _)))
                kept = kept with { Link = null };
            if (!security.KeepCallbacks && part.Callbacks.Count > 0)
                kept = kept with { Callbacks = Array.Empty<SceneCallback>() };
            if (security.Bidi is BidiPolicy.Isolate or BidiPolicy.Strip) {
                string text = BidiText.Apply(kept.Text, security.Bidi);
                string? tooltip = kept.Tooltip is null ? null : BidiText.Apply(kept.Tooltip, security.Bidi);
                if (!ReferenceEquals(text, kept.Text) || !ReferenceEquals(tooltip, kept.Tooltip))
                    kept = kept with { Text = text, Tooltip = tooltip };
            }
            return kept;
        });
    }

    /// <summary>
    /// Whether an SVG may name the image at <paramref name="url"/>, which the image check kept, since whoever opens the SVG fetches it.
    /// Under <see cref="ReferencePolicy.None"/> only a picture written into the diagram, which fetches nothing.
    /// </summary>
    internal static bool Allows(ReferencePolicy references, string url) => references switch {
        ReferencePolicy.None => url.StartsWith("data:", StringComparison.OrdinalIgnoreCase),
        ReferencePolicy.Checked => CheckedImages.Plain(url) && CheckedImages.Plain(SvgLinks.Decoded(url)),
        _ => true,
    };

    /// <summary>
    /// An image lookup that is asked only for a URL the image check keeps (relative only when <paramref name="relativeOnly"/>), with
    /// no <c>..</c> segment and no IP-literal host, as written and decoded: the host's URL reader may decode it. Without
    /// <paramref name="plain"/>, for any URL that the check and <paramref name="hosts"/> keep.
    /// </summary>
    private sealed class CheckedImages(IDiagramImageResolver inner, bool relativeOnly, HostList? hosts, bool plain) : IDiagramImageResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            image = default;
            string url = reference.ToString();
            return SvgLinks.CheckImage(url, relativeOnly, hosts) is { } kept && (!plain || kept == url && Allows(ReferencePolicy.Checked, url)) && inner.TryResolve(reference, span, out image);
        }

        internal static bool Plain(string url) {
            if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                return true;
            ReadOnlySpan<char> path = url.AsSpan();
            int query = path.IndexOfAny('?', '#');
            if (query >= 0)
                path = path[..query];
            foreach (Range segment in path.SplitAny('/', '\\'))
                if (path[segment] is "..")
                    return false;
            int scheme = url.IndexOf("://", StringComparison.Ordinal);
            // "http:host" and "http:/host" name a host too for some URL readers.
            if (scheme < 0)
                return !url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
            ReadOnlySpan<char> host = url.AsSpan(scheme + 3);
            int end = host.IndexOfAny(@"/\?#");
            host = end < 0 ? host : host[..end];
            int at = host.LastIndexOf('@');
            host = host[(at + 1)..];
            if (host.StartsWith('['))
                return false;
            int colon = host.LastIndexOf(':');
            host = colon < 0 ? host : host[..colon];
            return Named(host);
        }

        /// <summary>Whether a host is a name: its last part is no number, which makes a host an address (the URL standard, "ends in a number").</summary>
        private static bool Named(ReadOnlySpan<char> host) {
            // The full stops of other scripts divide a host as "." does.
            if (host.ContainsAny('\u3002', '\uff0e', '\uff61'))
                return false;
            host = host.TrimEnd('.');
            ReadOnlySpan<char> last = host[(host.LastIndexOf('.') + 1)..];
            if (last.IsEmpty || !last.ContainsAnyExcept(s_digits) || last.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!System.Text.Ascii.IsValid(last)) {
                // A URL reader folds the digits of other scripts to ASCII; no top-level domain in another script holds a digit.
                foreach (System.Text.Rune rune in last.EnumerateRunes())
                    if (System.Text.Rune.GetNumericValue(rune) >= 0)
                        return false;
            }
            return true;
        }

        private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");
    }

    /// <summary>An icon lookup that is asked only for a name or <c>pack:name</c> of letters, digits, <c>_</c> and <c>-</c>.</summary>
    private sealed class CheckedIcons(IDiagramIconResolver inner) : IDiagramIconResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = default;
            int colon = reference.IndexOf(':');
            return Name(colon < 0 ? reference : reference[..colon]) && (colon < 0 || Name(reference[(colon + 1)..]))
                && inner.TryResolve(reference, span, out icon);
        }

        private static bool Name(ReadOnlySpan<char> name) => !name.IsEmpty && !name.ContainsAnyExcept(s_name);

        private static readonly SearchValues<char> s_name = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_-");
    }
}

/// <summary>Bidirectional controls in text, under a <see cref="BidiPolicy"/>.</summary>
internal static class BidiText {
    /// <summary>What the labels of a cell drawing do on this thread: the policy of the profile it is drawn under.</summary>
    [ThreadStatic] internal static BidiPolicy t_cells;

    /// <summary>The embeddings and overrides (U+202A-202E), the isolates (U+2066-2069), LRM, RLM and ALM.</summary>
    internal static readonly SearchValues<char> Controls = SearchValues.Create("\u202A\u202B\u202C\u202D\u202E\u2066\u2067\u2068\u2069\u200E\u200F\u061C");

    private static readonly SearchValues<char> s_surrogates = SearchValues.Create(string.Create(0xe000 - 0xd800, 0, static (span, _) => {
        for (int i = 0; i < span.Length; i++)
            span[i] = (char)(0xd800 + i);
    }));

    /// <summary><paramref name="text"/> itself when it holds no control or the policy keeps them, else the text the policy makes.</summary>
    internal static string Apply(string text, BidiPolicy policy) =>
        policy is BidiPolicy.Default or BidiPolicy.Keep || text.AsSpan().IndexOfAny(Controls) < 0 ? text : Apply(text.AsSpan(), policy);

    /// <summary>
    /// A label, title or description of a cell drawing under the policy of this thread, each line isolated on its own, since an isolate
    /// ends with its line, and before the blanks that end the line, which a row leaves out. The isolates take no cell.
    /// </summary>
    internal static string ForCells(string text) {
        if (t_cells == BidiPolicy.Keep || text.AsSpan().IndexOfAny(Controls) < 0)
            return text;
        if (t_cells == BidiPolicy.Strip)
            return Apply(text.AsSpan(), BidiPolicy.Strip);
        var builder = new StringBuilder(text.Length + 8);
        foreach (Range range in text.AsSpan().Split('\n')) {
            ReadOnlySpan<char> line = text.AsSpan()[range];
            if (range.Start.Value > 0)
                builder.Append('\n');
            ReadOnlySpan<char> written = line.TrimEnd(' ');
            if (written.IndexOfAny(Controls) < 0)
                builder.Append(line);
            else
                builder.Append(Apply(written, BidiPolicy.Isolate)).Append(line[written.Length..]);
        }
        return builder.ToString();
    }

    /// <summary>
    /// <paramref name="text"/> with U+FFFD, a cell wide as well, for each half of a surrogate pair that stands alone, as the SVG has it: no
    /// encoding can write one, and a strict one throws.
    /// </summary>
    private static string WellFormed(string text) {
        int first = text.AsSpan().IndexOfAny(s_surrogates);
        for (; first >= 0 && first < text.Length; first++) {
            if (!char.IsSurrogate(text[first]))
                continue;
            if (first + 1 == text.Length || !char.IsSurrogatePair(text[first], text[first + 1]))
                break;
            first++;
        }
        if (first < 0 || first >= text.Length)
            return text;
        return string.Create(text.Length, (text, first), static (span, state) => {
            state.text.CopyTo(span);
            for (int i = state.first; i < span.Length; i++) {
                if (!char.IsSurrogate(span[i]))
                    continue;
                if (i + 1 < span.Length && char.IsSurrogatePair(span[i], span[i + 1]))
                    i++;
                else
                    span[i] = '\ufffd';
            }
        });
    }

    /// <summary>
    /// A drawing whose rows each close what their text opens, unless the policy keeps controls as written: the labels do so
    /// themselves (<see cref="ForCells"/>), and this holds when a new path does not.
    /// </summary>
    internal static string CloseRows(string drawing) {
        drawing = WellFormed(drawing);
        if (t_cells == BidiPolicy.Keep || drawing.AsSpan().IndexOfAny(Controls) < 0)
            return drawing;
        var builder = new StringBuilder(drawing.Length + 8);
        // The pops a row still needs, innermost last, and how many of them end an isolate.
        List<char> open = [];
        int isolates = 0;
        bool changed = false;
        foreach (char c in drawing) {
            if (c == '\n') {
                Close();
            }
            else if (c is '\u202A' or '\u202B' or '\u202D' or '\u202E') {
                open.Add('\u202C');
            }
            else if (c is '\u2066' or '\u2067' or '\u2068') {
                open.Add('\u2069');
                isolates++;
            }
            else if (c == '\u202C') {
                if (open.Count > 0 && open[^1] == c)
                    open.RemoveAt(open.Count - 1);
            }
            else if (c == '\u2069' && isolates > 0) {
                // The end of an isolate ends the embeddings in it: each is passed once.
                int last = open.Count - 1;
                while (open[last] != c)
                    last--;
                open.RemoveRange(last, open.Count - last);
                isolates--;
            }
            builder.Append(c);
        }
        Close();
        return changed ? builder.ToString() : drawing;

        void Close() {
            changed |= open.Count > 0;
            for (int i = open.Count - 1; i >= 0; i--)
                builder.Append(open[i]);
            open.Clear();
            isolates = 0;
        }
    }

    /// <summary>Whether <paramref name="text"/> is one isolate from its first character to its last, as a label of a cell drawing can be.</summary>
    private static bool Isolated(ReadOnlySpan<char> text) {
        if (text.Length < 2 || text[0] != '\u2068')
            return false;
        int open = 0;
        for (int i = 0; i < text.Length; i++) {
            if (text[i] is '\u2066' or '\u2067' or '\u2068')
                open++;
            else if (text[i] == '\u2069' && --open == 0)
                return i == text.Length - 1;
        }
        return false;
    }

    /// <summary>
    /// Strip drops every control. Isolate keeps them inside FIRST STRONG ISOLATE … POP DIRECTIONAL ISOLATE, and drops a pop that
    /// would close more isolates than the text opened, which would end the wrapper early; the closing pop ends what the text embeds.
    /// </summary>
    internal static string Apply(ReadOnlySpan<char> text, BidiPolicy policy) {
        if (policy == BidiPolicy.Isolate && Isolated(text))
            return text.ToString();
        var builder = new StringBuilder(text.Length + 2);
        if (policy == BidiPolicy.Isolate)
            builder.Append('\u2068');
        int open = 0;
        foreach (char c in text) {
            if (!Controls.Contains(c)) {
                builder.Append(c);
                continue;
            }
            if (policy == BidiPolicy.Strip)
                continue;
            if (c is '\u2066' or '\u2067' or '\u2068')
                open++;
            else if (c == '\u2069') {
                if (open == 0)
                    continue;
                open--;
            }
            builder.Append(c);
        }
        if (policy == BidiPolicy.Isolate) {
            builder.Append('\u2069', open);
            builder.Append('\u2069');
        }
        return builder.ToString();
    }
}
