using System.Runtime.InteropServices;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>
/// Warns of a class that no <c>classDef</c> defines while one differs from it in case alone. Of any other such class nothing is said, as
/// Mermaid says nothing: its own documentation gives classes that the style sheet of the page defines. The types that ask an
/// <see cref="IDiagramClassResolver"/> have no <c>classDef</c>, so a class that a host knows never gets here.
/// </summary>
internal sealed class UnknownClasses {
    /// <summary>How many ways to write one name are kept; of a name with more nothing is said, so no source makes the search long.</summary>
    private const int MaxForms = 8;
    /// <summary>The largest table that a thread keeps for its next document.</summary>
    private const int MaxKept = 1024;

    [ThreadStatic]
    private static UnknownClasses? t_kept;

    /// <summary>The first and the number of the forms of a name, by its hash without case.</summary>
    private readonly Dictionary<int, (int First, int Count)> _byHash = [];
    private readonly List<(SourceSpan Name, bool Defined, int Next)> _forms = [];

    /// <summary>Called after a parse, for every type.</summary>
    internal static void Report(MermaidDocument document) {
        // Behind an error a classDef may be missing.
        if (document.HasErrors || (document.Table<StyleStatementData>().Items.Count == 0 && document.Table<JsonStatementData>().Items.Count == 0))
            return;
        UnknownClasses names = t_kept ?? new UnknownClasses();
        t_kept = null;
        if (names.Define(document))
            names.Use(document);
        if (names._forms.Count > MaxKept)
            return;
        names._byHash.Clear();
        names._forms.Clear();
        t_kept = names;
    }

    private bool Define(MermaidDocument document) {
        for (int row = 1; row < document.NodeCount; row++) {
            SourceSpan names = document.Row(row).Kind switch {
                SyntaxKind.StyleClassDefinition => document.Data<StyleStatementData>(row).Targets,
                SyntaxKind.JsonStatement when document.Data<JsonStatementData>(row) is { Kind: JsonStatementKind.ClassDefinition } statement => statement.Path,
                _ => default,
            };
            if (names.IsEmpty)
                continue;
            foreach (SourceSpan name in new NameList(document, names)) {
                if (!Find(document, name, out _))
                    Add(document, name, defined: true);
            }
        }
        return _forms.Count > 0;
    }

    private void Use(MermaidDocument document) {
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            SourceSpan names = current.Kind switch {
                SyntaxKind.StyleClassReference => current.Span,
                SyntaxKind.StyleClassAssignment => document.Data<StyleStatementData>(row).Value,
                SyntaxKind.TreemapItem => document.Data<TreemapItemData>(row).Class,
                SyntaxKind.JsonStatement when document.Data<JsonStatementData>(row) is { Kind: JsonStatementKind.ClassAssignment } statement => statement.Body,
                _ => default,
            };
            if (names.IsEmpty)
                continue;
            foreach (SourceSpan name in new NameList(document, names)) {
                if (Find(document, name, out SourceSpan meant) || meant.IsEmpty)
                    continue;
                // Kept as a form of the name, so that each is named once.
                Add(document, name, defined: false);
                document.Report(DiagnosticSeverity.Warning, name, DiagnosticCode.NotRendered,
                    $"No classDef defines the class \"{Start(name)}\". Did you mean \"{Start(meant)}\"? Large and small letters count.", default);
            }
        }

        ReadOnlySpan<char> Start(SourceSpan name) {
            return document.Text(name)[..Math.Min(name.Length, 40)];
        }
    }

    /// <summary>Whether a name is known as it is written, or has too many forms to say; else the first defined one that differs in case alone, or nothing.</summary>
    private bool Find(MermaidDocument document, SourceSpan name, out SourceSpan other) {
        other = default;
        ReadOnlySpan<char> written = document.Text(name);
        if (!_byHash.TryGetValue(Hash(written), out (int First, int Count) forms))
            return false;
        if (forms.Count >= MaxForms)
            return true;
        for (int i = forms.First; i >= 0; i = _forms[i].Next) {
            ReadOnlySpan<char> form = document.Text(_forms[i].Name);
            if (form.SequenceEqual(written))
                return true;
            // The last found is the first written.
            if (_forms[i].Defined && form.Equals(written, StringComparison.OrdinalIgnoreCase))
                other = _forms[i].Name;
        }
        return false;
    }

    private void Add(MermaidDocument document, SourceSpan name, bool defined) {
        ref (int First, int Count) forms = ref CollectionsMarshal.GetValueRefOrAddDefault(_byHash, Hash(document.Text(name)), out bool exists);
        _forms.Add((name, defined, exists ? forms.First : -1));
        forms = (_forms.Count - 1, forms.Count + 1);
    }

    private static int Hash(ReadOnlySpan<char> name) => string.GetHashCode(name, StringComparison.OrdinalIgnoreCase);
}
