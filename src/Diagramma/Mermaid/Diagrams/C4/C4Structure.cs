namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Conditional source-ordered identities for structural styles and shared declarations.</summary>
internal struct C4Structure : IDisposable {
    private struct Entry {
        internal int First, Last, Parent;
        internal SourceSpan Alias, ParentSpan;
        internal bool Boundary, Bound;
    }

    private PooledBuffer<Entry> _entries;
    private PooledBuffer<int> _owners;

    internal readonly bool Enabled => _owners.Count != 0;
    internal readonly int Owner(int row) => (uint)row < (uint)_owners.Count ? _owners[row] - 1 : -1;
    internal readonly int First(int row) => _entries[Owner(row)].First;
    internal readonly int Last(int row) => _entries[Owner(row)].Last;
    internal readonly SourceSpan Alias(int row) => _entries[Owner(row)].Alias;
    internal readonly int Parent(int row) {
        int parent = _entries[Owner(row)].Parent;
        return parent < 0 ? -1 : _entries[parent].Last;
    }
    internal readonly bool Validate(MermaidDocument document, int maximumDepth, bool host = false) {
        for (int owner = 0; owner < _entries.Count; owner++) {
            int depth = 0;
            int parent = _entries[owner].Parent;
            while (parent >= 0 && depth++ < _entries.Count)
                parent = _entries[parent].Parent;
            if (parent >= 0) {
                int first = parent;
                SourceSpan span = default;
                do {
                    SourceSpan candidate = Provenance(document, parent);
                    if (candidate.Start >= span.Start)
                        span = candidate;
                    parent = _entries[parent].Parent;
                } while (parent != first);
                return Error(document, span, DiagnosticCode.CyclicContainment);
            }
            if (_entries[owner].Boundary && depth >= maximumDepth)
                return Error(document, Provenance(document, owner), DiagnosticCode.NestingTooDeep, Cap.Depth(maximumDepth, "Boundaries", host));
        }
        return true;
    }

    private readonly SourceSpan Provenance(MermaidDocument document, int owner) => _entries[owner].ParentSpan.IsEmpty
        ? document.Row(_entries[owner].Last).Span : _entries[owner].ParentSpan;

    internal static bool HasSharedDeclarations(MermaidDocument document) =>
        document.Table<C4DiagramData>().Items.Count > 0 && document.Table<C4DiagramData>().Items[0].SharedDeclarations;

    internal static bool HasUpdates(MermaidDocument document) =>
        document.Table<C4DiagramData>().Items.Count > 0 && document.Table<C4DiagramData>().Items[0].StructuralUpdates;

    internal static C4Structure Create(MermaidDocument document, bool enabled, int maximum, out bool valid) {
        C4Structure result = default;
        valid = true;
        if (!enabled)
            return result;
        try {
            valid = result.Read(document, maximum);
            return result;
        }
        catch {
            result.Dispose();
            throw;
        }
    }

    private bool Read(MermaidDocument document, int maximum) {
        for (int row = 0; row < document.NodeCount; row++)
            _owners.Add(0);
        for (int row = 1; row < document.NodeCount; row++) {
            SyntaxKind kind = document.Row(row).Kind;
            if (kind is SyntaxKind.C4Element or SyntaxKind.C4Boundary) {
                bool boundary = kind == SyntaxKind.C4Boundary;
                SourceSpan alias = Data(document, row).Id;
                int owner = alias.Start == 0 ? -1 : Find(document, document.Text(alias), boundary);
                if (owner < 0) {
                    if (_entries.Count >= maximum) {
                        return Error(document, document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximum, "elements", maximum < C4Layout.MaxElements));
                    }
                    owner = _entries.Add(new Entry { First = row, Boundary = boundary, Bound = alias.Start > 0 });
                }
                ref Entry entry = ref _entries[owner];
                entry.Last = row;
                entry.Alias = alias;
                entry.Parent = Owner(document.Row(row).Parent);
                entry.ParentSpan = default;
                _owners[row] = owner + 1;
                int ordinal = 0;
                for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                    if (document.Row(child).Kind != SyntaxKind.C4Argument)
                        continue;
                    ref C4ArgumentData argument = ref document.Table<C4ArgumentData>().Items[document.Row(child).Payload];
                    if (C4Arguments.Consumed(kind, Data(document, row).Kind, ordinal++) && C4Arguments.Key(document, argument.Name) is "alias")
                        Rename(document, owner, C4Arguments.InnerValue(document, argument.Value));
                }
            }
            else if (kind == SyntaxKind.C4Style && (C4StyleKind)Data(document, row).Kind == C4StyleKind.UpdateElementStyle) {
                int first = document.Row(row).FirstChild;
                if (first < 0 || document.Row(first).Kind != SyntaxKind.C4Argument)
                    continue;
                ref C4ArgumentData target = ref document.Table<C4ArgumentData>().Items[document.Row(first).Payload];
                if (!target.Name.IsEmpty)
                    continue;
                int owner = Find(document, C4Arguments.RawValue(document, target.Value));
                if (owner < 0)
                    continue;
                _owners[row] = owner + 1;
                // The target stays bound for the entire call, even if a named
                // alias update changes which object a later lookup would find.
                int ordinal = 0;
                for (int child = first; child >= 0; child = document.Row(child).NextSibling) {
                    if (document.Row(child).Kind != SyntaxKind.C4Argument)
                        continue;
                    if (!C4Arguments.Consumed(kind, Data(document, row).Kind, ordinal++))
                        continue;
                    ref C4ArgumentData argument = ref document.Table<C4ArgumentData>().Items[document.Row(child).Payload];
                    if (C4Arguments.Key(document, argument.Name) is "alias") {
                        Rename(document, owner, C4Arguments.InnerValue(document, argument.Value));
                    }
                    else if (C4Arguments.Key(document, argument.Name) is "parentBoundary") {
                        SourceSpan span = C4Arguments.InnerValue(document, argument.Value);
                        ReadOnlySpan<char> value = document.Text(span);
                        int parent = Find(document, value, true);
                        if (parent < 0 && value is not "global") {
                            Warn(document, span);
                            continue;
                        }
                        _entries[owner].Parent = parent;
                        _entries[owner].ParentSpan = span;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>Elements take precedence over boundaries; final-array aliases alone do not establish a binding.</summary>
    internal readonly int Find(MermaidDocument document, ReadOnlySpan<char> alias) {
        int owner = Find(document, alias, false);
        return owner >= 0 ? owner : Find(document, alias, true);
    }

    private readonly int Find(MermaidDocument document, ReadOnlySpan<char> alias, bool boundary) {
        for (int index = 0; index < _entries.Count; index++) {
            ref readonly Entry entry = ref _entries[index];
            if (entry.Boundary == boundary && entry.Bound && document.Text(entry.Alias).SequenceEqual(alias))
                return index;
        }
        return -1;
    }

    internal readonly int Endpoint(MermaidDocument document, SourceSpan alias) {
        int owner = Find(document, C4Arguments.RawValue(document, alias));
        return owner < 0 ? -1 : _entries[owner].Last;
    }

    private void Rename(MermaidDocument document, int owner, SourceSpan alias) {
        ref Entry entry = ref _entries[owner];
        entry.Bound = false;
        int other = Find(document, document.Text(alias), entry.Boundary);
        if (other < 0 || owner < other) {
            if (other >= 0)
                _entries[other].Bound = false;
            entry.Bound = true;
        }
        entry.Alias = alias;
    }

    public void Dispose() {
        _owners.Release();
        _entries.Release();
    }

    private static void Warn(MermaidDocument document, SourceSpan span) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span && diagnostic.Severity == DiagnosticSeverity.Warning)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
    }

    private static bool Error(MermaidDocument document, SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span == span && diagnostic.Severity == DiagnosticSeverity.Error)
                return false;
        }

        document.Error(span, code, cap);
        return false;
    }

    private static ref C4CallData Data(MermaidDocument document, int row) => ref document.Table<C4CallData>().Items[document.Row(row).Payload];
}
