using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Parsing;
using Diagramma.Rendering;

namespace Diagramma.Imaging;

/// <summary>
/// How a diagram type of Mermaid 13 names what it draws in <c>data-ast</c> (core/src/parser-kit/ast.ts and each type's parser):
/// the prefixes of a node, group, edge and note, null for what has no id. An id is the prefix and the name as written, with
/// <paramref name="Escaped"/> percent-encoded; an edge has its ends' names, joined by <paramref name="Join"/>; a note its number.
/// A later part of the same id has <paramref name="Again"/>, for an edge <paramref name="AgainEdge"/>, and its count. Where an
/// item is named by its place in a tree, <paramref name="Path"/> joins the names from the outermost in.
/// </summary>
internal sealed record SvgAstScheme(string? Node = "n:", string? Group = "s:", string? Edge = "e:", string? Note = "note:",
    string Join = ">", char Again = '@', char AgainEdge = '#', string Escaped = SvgAstScheme.Reserved, char Path = '\0') {
    /// <summary>What Mermaid escapes in a name unless the type says otherwise.</summary>
    internal const string Reserved = "%>@#";
}

/// <summary>Works out the <c>data-ast</c> id of each part of a scene.</summary>
internal static partial class SvgAstIds {
    /// <summary>
    /// The ids by part of a diagram of the type with <paramref name="scheme"/>, null for a flowchart's; a part Mermaid 13 gives none has null.
    /// Only while it is arranged: the names are gone after that.
    /// </summary>
    internal static string?[] Of(IReadOnlyList<ScenePart> parts, SvgAstScheme? scheme) {
        scheme ??= new();
        if (scheme.Path == '.')
            return Values(parts);
        var ids = new string?[parts.Count];
        string?[]? paths = scheme.Path == '\0' ? null : new string?[parts.Count];
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        int notes = 0;
        var text = new StringBuilder();
        for (int i = 0; i < ids.Length; i++) {
            ScenePart part = parts[i];
            bool edge = part.Kind == ScenePartKind.Edge;
            text.Clear();
            if (part.Ast is { Prefix: null, Number: >= 0 and int same }) {
                ids[i] = ids[same];
                continue;
            }
            if (part.Ast is { } given) {
                if (given.Prefix is null || Path(i, given.Name) is not { } name)
                    continue;
                text.Append(given.Prefix).Append(name).Append(given.Suffix);
                if (given.Number == AstName.Counted) {
                    ids[i] = text.Append(CultureInfo.InvariantCulture, $"{++CollectionsMarshal.GetValueRefOrAddDefault(seen, text.ToString(), out _)}").ToString();
                    continue;
                }
                if (given.Number >= 0)
                    text.Append(CultureInfo.InvariantCulture, $"{given.Number}");
                if (given.Sub >= 0)
                    text.Append(given.Join).Append(CultureInfo.InvariantCulture, $"{given.Sub}");
            }
            else if (edge) {
                int from = part.AstReversed ? part.To : part.From, to = part.AstReversed ? part.From : part.To;
                if (scheme.Edge is null || Name(from) is not { } start || Name(to) is not { } end)
                    continue;
                text.Append(scheme.Edge).Append(start).Append(scheme.Join).Append(end);
            }
            else if (part.Kind == ScenePartKind.Note) {
                if (scheme.Note is null)
                    continue;
                text.Append(scheme.Note).Append(CultureInfo.InvariantCulture, $"{++notes}");
            }
            else {
                if ((part.Kind == ScenePartKind.Node ? scheme.Node : scheme.Group) is not { } prefix
                    || (paths is null ? Name(i) : Path(i, part.Text)) is not { } name)
                    continue;
                text.Append(prefix).Append(name);
            }
            string id = text.ToString();
            int count = ++CollectionsMarshal.GetValueRefOrAddDefault(seen, id, out _);
            ids[i] = count == 1 ? id : string.Create(CultureInfo.InvariantCulture, $"{id}{(edge ? scheme.AgainEdge : scheme.Again)}{count}");
        }
        return ids;

        // An edge's end is named as the part is, by its own name where it has one.
        string? Name(int index) {
            if (index < 0)
                return null;
            string name = parts[index].Ast is { } given ? given.Name + given.Suffix : parts[index].Id;
            return name.Length == 0 ? null : Escape(name, scheme.Escaped);
        }

        string? Path(int index, string name) {
            string escaped = Escape(name, scheme.Escaped);
            if (paths is null)
                return escaped;
            return paths[index] = parts[index].From >= 0 && paths[parts[index].From] is { } parent ? parent + scheme.Path + escaped : escaped;
        }
    }

    /// <summary>
    /// The paths of JSON and YAML values (diagram-json parser/ast.ts). A box has its value's path and a row its key; a later
    /// row of the same key has <c>@2</c>, which the box it leads to and the values in that go through.
    /// </summary>
    private static string?[] Values(IReadOnlyList<ScenePart> parts) {
        var ids = new string?[parts.Count];
        var written = new string?[parts.Count];
        var row = new Dictionary<int, int>();
        foreach (ScenePart part in parts)
            if (part.Kind == ScenePartKind.Edge)
                row.TryAdd(part.To, part.From);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < ids.Length; i++) {
            ScenePart part = parts[i];
            if (part.Ast is not { Prefix: not null } value)
                continue;
            if (part.From < 0) {
                // An item of an array that has no box is one step on from the array's row.
                string path = value.Name;
                (written[i], ids[i]) = (path, row.TryGetValue(i, out int from) && written[from] is { } source && path.StartsWith(source, StringComparison.Ordinal)
                    ? ids[from] + path[source.Length..] : path);
                continue;
            }
            bool item = value.Suffix.Length > 0;
            string id = Mermaid.Diagrams.Json.JsonLowering.Step(ids[part.From]!, value.Name, item);
            written[i] = Mermaid.Diagrams.Json.JsonLowering.Step(written[part.From]!, value.Name, item);
            int count = ++CollectionsMarshal.GetValueRefOrAddDefault(seen, id, out _);
            ids[i] = count == 1 ? id : string.Create(CultureInfo.InvariantCulture, $"{id}@{count}");
        }
        return ids;
    }

    /// <summary>
    /// A name as Mermaid reads it from its source (core preprocess): without comments, the double quotes of a tag's attributes as
    /// single ones, and <c>#quot;</c> as the reference <c>&amp;quot;</c>, which an id keeps.
    /// </summary>
    private static string Read(string name) {
        if (!name.AsSpan().ContainsAny('#', '%', '='))
            return name;
        string text = MermaidLabelText.TagQuotes(MermaidText.WithoutComments(name)).ToString();
        return text.Contains('#') ? Reference().Replace(text, static match => {
            string reference = "&" + (char.IsAsciiDigit(match.Value[1]) ? match.Value : match.Value[1..]);
            return MermaidText.DecodeReferences(reference) == reference ? match.Value : reference;
        }) : text;
    }

    [GeneratedRegex(@"#\w+;")]
    private static partial Regex Reference();

    /// <summary>
    /// <see cref="Read"/>'s name with each character of <paramref name="set"/>, and each that XML cannot hold, as <c>%XX</c>, from U+0080 on
    /// <c>%XXXX</c> (shared/src/parser/support.ts <c>idEscaper</c>).
    /// </summary>
    internal static string Escape(string name, string set) {
        name = Read(name);
        StringBuilder? made = null;
        int copied = 0;
        for (int i = 0; i < name.Length; i++) {
            char unit = name[i];
            if (char.IsHighSurrogate(unit) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1])) {
                i++;
                continue;
            }
            if (!set.Contains(unit, StringComparison.Ordinal) && !s_control.Contains(unit) && !char.IsSurrogate(unit))
                continue;
            (made ??= new()).Append(name, copied, i - copied).Append('%').Append(((int)unit).ToString(unit < 0x80 ? "X2" : "X4", CultureInfo.InvariantCulture));
            copied = i + 1;
        }
        return made is null ? name : made.Append(name, copied, name.Length - copied).ToString();
    }

    private static readonly SearchValues<char> s_control = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\v\f\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f\u007f\ufffe\uffff");
}
