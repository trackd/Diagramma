namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>
/// Mermaid 13's git graph builder (v12's DB), run over the statements in order once they are parsed: branch heads, commit ids and their checks. A
/// statement that fails a check is an error on the offending value and changes nothing, so the next statement goes on from the
/// same state. Branch names and commit ids are compared by their value (a string's escapes applied), which the builder keeps in a
/// pooled arena, so lookups create no strings. Commit ids derived for commits without <c>id:</c> are never looked up.
/// The document keeps the builder, with its buffers, for the next parse.
/// </summary>
internal sealed class GitBuilder : SideTable {
    private struct CommitState {
        /// <summary>The index of its id in the key list, or -1 for a derived id.</summary>
        public int Key;
        public int Branch;
        public int First;
        public int Second;
        public bool Merge;
    }

    private char[]? _arena;
    private int _arenaLength;
    private PooledBuffer<SourceSpan> _branchKeys;
    private PooledBuffer<int> _heads;
    private SpanIdTable _branches;
    private PooledBuffer<SourceSpan> _commitKeys;
    /// <summary>For each commit id, the commit that holds it now: a later commit with the same id replaces the earlier one.</summary>
    private PooledBuffer<int> _latest;
    private SpanIdTable _commitIds;
    private PooledBuffer<CommitState> _commits;
    private int _current;

    /// <summary>
    /// Checks the statements of <paramref name="diagram"/> in order, from the main branch with no commits, and marks each that fails
    /// <see cref="GitStatementData.Rejected"/>. The main branch's name is read from the configuration only when there is one.
    /// </summary>
    internal static void Check(MermaidDocument document, int diagram) {
        GitBuilder builder = document.Scratch<GitBuilder>();
        builder.Clear();
        builder.Start(ThemeReader.HasConfiguration(document) ? GitConfiguration.GitMainBranchName(document) : "main");
        for (int row = document.Row(diagram).FirstChild; row >= 0; row = document.Row(row).NextSibling) {
            ref SyntaxRow statement = ref document.Row(row);
            if (statement.Kind is not (SyntaxKind.GitCommit or SyntaxKind.GitBranch or SyntaxKind.GitCheckout or SyntaxKind.GitMerge or SyntaxKind.GitCherryPick))
                continue;
            ref GitStatementData data = ref document.Table<GitStatementData>().Items[statement.Payload];
            bool quoted = (data.Quoted & GitQuoted.Name) != 0;
            data.Rejected = statement.Kind switch {
                SyntaxKind.GitBranch => !builder.Branch(document, data.Name, quoted),
                SyntaxKind.GitCheckout => !builder.Checkout(document, data.Name, quoted),
                SyntaxKind.GitMerge => !builder.Merge(document, data.Name, quoted, data.Id),
                SyntaxKind.GitCherryPick => !builder.CherryPick(document, statement.Span, data.Id, data.Parent),
                _ => builder.Commit(document, data.Id),
            };
        }
    }

    /// <summary>Starts with <paramref name="mainBranch"/> checked out and no commits.</summary>
    private void Start(ReadOnlySpan<char> mainBranch) {
        int key = Append(mainBranch);
        _current = AddBranch(new SourceSpan(key, mainBranch.Length), -1);
    }

    internal override void Clear() {
        _arenaLength = 0;
        _branchKeys.Clear();
        _heads.Clear();
        _branches.Clear();
        _commitKeys.Clear();
        _latest.Clear();
        _commitIds.Clear();
        _commits.Clear();
    }

    internal override void Release() {
        if (_arena is not null)
            ArrayPool<char>.Shared.Return(_arena);
        _arena = null;
        _arenaLength = 0;
        _branchKeys.Release();
        _heads.Release();
        _branches.Release();
        _commitKeys.Release();
        _latest.Release();
        _commitIds.Release();
        _commits.Release();
    }

    /// <summary>v12 <c>commit</c>. A repeated id warns and replaces the earlier commit. Never rejected: returns false.</summary>
    private bool Commit(MermaidDocument document, SourceSpan id) {
        int key = -1;
        if (Value(document, id, GitQuoted.Id) is var value && !value.IsEmpty) {
            key = Find(_commitIds, _commitKeys.Span, value);
            if (key >= 0) {
                Drop(value);
                document.Report(DiagnosticSeverity.Warning, id, DiagnosticCode.GitCommitReplaced);
            }
        }
        else {
            Drop(value);
        }

        Add(key, value, merge: false, Head(_current), -1);
        return false;
    }

    /// <summary>v12 <c>branch</c>: creates it at the current head and checks it out.</summary>
    private bool Branch(MermaidDocument document, SourceSpan name, bool quoted) {
        ReadOnlySpan<char> value = Value(document, name, quoted ? GitQuoted.Name : GitQuoted.None);
        if (Find(_branches, _branchKeys.Span, value) >= 0) {
            Drop(value);
            return Reject(document, name, DiagnosticCode.DuplicateIdentifier);
        }

        _current = AddBranch(Stored(value), _heads[_current]);
        return true;
    }

    /// <summary>v12 <c>checkout</c> and <c>switch</c>.</summary>
    private bool Checkout(MermaidDocument document, SourceSpan name, bool quoted) {
        int branch = FindBranch(document, name, quoted);
        if (branch < 0)
            return Reject(document, name, DiagnosticCode.InvalidIdentifier);
        _current = branch;
        return true;
    }

    /// <summary>v12 <c>merge</c>: its seven checks in v12's order, then the merge commit.</summary>
    private bool Merge(MermaidDocument document, SourceSpan name, bool quoted, SourceSpan id) {
        int head = Head(_current);
        int other = FindBranch(document, name, quoted);
        int otherHead = other < 0 ? -1 : Head(other);
        DiagnosticCode? failure = (head, other, otherHead) switch {
            ( >= 0, _, >= 0) when _commits[head].Branch == other => DiagnosticCode.InvalidOperation, // into itself
            _ when other == _current => DiagnosticCode.InvalidOperation, // the current branch
            ( < 0, _, _) => DiagnosticCode.InvalidOperation, // no commits here yet
            (_, < 0, _) => DiagnosticCode.InvalidIdentifier, // no such branch
            (_, _, < 0) => DiagnosticCode.InvalidOperation, // nothing on it yet
            _ when head == otherHead => DiagnosticCode.InvalidOperation, // nothing to merge
            _ => null,
        };
        if (failure is { } code)
            return Reject(document, name, code);

        int key = -1;
        ReadOnlySpan<char> value = Value(document, id, GitQuoted.Id);
        if (!value.IsEmpty && Find(_commitIds, _commitKeys.Span, value) >= 0) {
            Drop(value);
            return Reject(document, id, DiagnosticCode.DuplicateIdentifier);
        }

        if (value.IsEmpty)
            Drop(value);
        Add(key, value, merge: true, head, otherHead);
        return true;
    }

    /// <summary>v12 <c>cherryPick</c>: its five reachable checks in v12's order, then the new commit.</summary>
    private bool CherryPick(MermaidDocument document, SourceSpan statement, SourceSpan id, SourceSpan parent) {
        int source = FindCommit(document, id);
        if (source < 0)
            return Reject(document, id.IsEmpty ? Missing(document.SourceText, statement) : id, id.IsEmpty ? DiagnosticCode.InvalidArguments : DiagnosticCode.InvalidIdentifier);
        CommitState picked = _commits[source];
        ReadOnlySpan<char> value = Value(document, parent, GitQuoted.Parent);
        bool named = !value.IsEmpty;
        if (named) {
            int key = Find(_commitIds, _commitKeys.Span, value);
            Drop(value);
            if (key < 0 || !(IsKey(picked.First, key) || IsKey(picked.Second, key)))
                return Reject(document, parent, DiagnosticCode.InvalidOperation);
        }
        else {
            Drop(value);
        }

        int head = Head(_current);
        if ((picked.Merge && !named) || picked.Branch == _current || head < 0)
            return Reject(document, id, DiagnosticCode.InvalidOperation);
        Add(-1, [], merge: false, head, source);
        return true;
    }

    /// <summary>Where Mermaid reports a missing <c>id:</c>: zero-width after the statement and the blanks on its line.</summary>
    private static SourceSpan Missing(ReadOnlySpan<char> source, SourceSpan statement) {
        int gap = statement.End;
        while (gap < source.Length && source[gap] is ' ' or '\t')
            gap++;
        return new SourceSpan(gap, 0);
    }

    /// <summary>Reports a failed check at <paramref name="span"/>, with its quotes when it is a string's text, as Mermaid does.</summary>
    private static bool Reject(MermaidDocument document, SourceSpan span, DiagnosticCode code) {
        ReadOnlySpan<char> source = document.SourceText;
        if (span.Start > 0 && span.End < source.Length && source[span.Start - 1] is '"' or '\'' && source[span.End] == source[span.Start - 1])
            span = SourceSpan.FromBounds(span.Start - 1, span.End + 1);
        document.Error(span, code);
        return false;
    }

    private bool IsKey(int commit, int key) => commit >= 0 && _commits[commit].Key == key;

    /// <summary>The commit that holds <paramref name="commit"/>'s id now.</summary>
    private int Resolve(int commit) =>
        commit < 0 ? -1 : _commits[commit].Key is var key and >= 0 ? _latest[key] : commit;

    private int Head(int branch) => Resolve(_heads[branch]);

    private int FindBranch(MermaidDocument document, SourceSpan name, bool quoted) {
        ReadOnlySpan<char> value = Value(document, name, quoted ? GitQuoted.Name : GitQuoted.None);
        int branch = Find(_branches, _branchKeys.Span, value);
        Drop(value);
        return branch;
    }

    private int FindCommit(MermaidDocument document, SourceSpan id) {
        ReadOnlySpan<char> value = Value(document, id, GitQuoted.Id);
        int key = value.IsEmpty ? -1 : Find(_commitIds, _commitKeys.Span, value);
        Drop(value);
        return key < 0 ? -1 : _latest[key];
    }

    private int AddBranch(SourceSpan key, int head) {
        int branch = _branchKeys.Add(key);
        _heads.Add(head);
        _branches.Add(Arena, branch, _branchKeys.Span);
        return branch;
    }

    /// <summary>Adds a commit on the current branch; <paramref name="value"/>, unless empty, is its id, just appended to the arena.</summary>
    private void Add(int key, ReadOnlySpan<char> value, bool merge, int first, int second) {
        int commit = _commits.Count;
        if (key < 0 && !value.IsEmpty) {
            key = _commitKeys.Add(Stored(value));
            _latest.Add(commit);
            _commitIds.Add(Arena, key, _commitKeys.Span);
        }
        else if (key >= 0) {
            _latest[key] = commit;
        }

        _commits.Add(new CommitState { Key = key, Branch = _current, First = first, Second = second, Merge = merge });
        _heads[_current] = commit;
    }

    private ReadOnlySpan<char> Arena => _arena.AsSpan(0, _arenaLength);

    private int Find(in SpanIdTable table, ReadOnlySpan<SourceSpan> keys, ReadOnlySpan<char> value) => table.Find(Arena, value, keys);

    /// <summary>Where <paramref name="value"/>, the arena's tail, is stored.</summary>
    private SourceSpan Stored(ReadOnlySpan<char> value) => new(_arenaLength - value.Length, value.Length);

    /// <summary>Removes <paramref name="value"/>, the arena's tail, once it is not to be kept.</summary>
    private void Drop(ReadOnlySpan<char> value) => _arenaLength -= value.Length;

    /// <summary>
    /// The value at <paramref name="span"/>, appended to the arena: a string's body with its escapes applied as Langium's
    /// <c>convertEscapeCharacter</c> does, or a name as written. Empty when <paramref name="span"/> is.
    /// </summary>
    private ReadOnlySpan<char> Value(MermaidDocument document, SourceSpan span, GitQuoted quoted) {
        ReadOnlySpan<char> text = document.Text(span);
        int start = _arenaLength;
        if (quoted == GitQuoted.None || text.IndexOf('\\') < 0) {
            Append(text);
            return _arena.AsSpan(start, text.Length);
        }

        Reserve(text.Length);
        int length = start;
        for (int at = 0; at < text.Length; at++) {
            char c = text[at];
            if (c == '\\' && ++at < text.Length) {
                c = text[at] switch {
                    'b' => '\b',
                    'f' => '\f',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'v' => '\v',
                    '0' => '\0',
                    var escaped => escaped,
                };
            }
            else if (c == '\\') {
                break;
            }
            _arena![length++] = c;
        }

        _arenaLength = length;
        return _arena.AsSpan(start, length - start);
    }

    private int Append(ReadOnlySpan<char> text) {
        Reserve(text.Length);
        int start = _arenaLength;
        text.CopyTo(_arena.AsSpan(start));
        _arenaLength += text.Length;
        return start;
    }

    private void Reserve(int length) {
        if (_arena is not null && _arenaLength + length <= _arena.Length)
            return;
        char[] next = ArrayPool<char>.Shared.Rent(Math.Max(256, (_arenaLength + length) * 2));
        if (_arena is not null) {
            _arena.AsSpan(0, _arenaLength).CopyTo(next);
            ArrayPool<char>.Shared.Return(_arena);
        }

        _arena = next;
    }
}
