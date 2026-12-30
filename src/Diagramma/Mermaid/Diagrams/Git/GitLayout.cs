using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>
/// Git graph scene path: parse into a <see cref="MermaidDocument"/>, replay the commands to find each commit's branch and parents,
/// then draw one lane per branch (ordered by <c>order</c>) with the commits along it and routed parent links (dotted for
/// cherry-picks). Statements that failed Mermaid's checks while parsing (<see cref="GitStatementData.Rejected"/>) change nothing.
/// Renderer limits are 3xx diagnostics.
/// </summary>
internal static partial class GitLayout {
    private sealed class Branch(string name, int head, float order, SourceSpan? span = null) {
        internal readonly string Name = name;
        internal readonly SourceSpan? Span = span;
        /// <summary>The written <c>order:</c>, 0 without one as in Mermaid 13; the main branch's is its configured order.</summary>
        internal readonly float Order = order;
        internal int Head = head;
        internal int Lane;
    }

    /// <summary>
    /// Mermaid 13's drawing order (diagram-gitgraph parser/build.ts <c>branchList</c>): by <c>order:</c>, 0 without one, and ties as
    /// created. So the branches without an order keep their creation order beside the main branch, and each ordered one follows.
    /// </summary>
    private static int[] LaneOrder(List<Branch> branches) {
        int[] lanes = new int[branches.Count];
        for (int i = 0; i < lanes.Length; i++)
            lanes[i] = i;
        Array.Sort(lanes, (a, b) => branches[a].Order != branches[b].Order ? branches[a].Order.CompareTo(branches[b].Order) : a.CompareTo(b));
        return lanes;
    }

    private static readonly AstName s_unnamed = new("c#", Number: AstName.Counted);

    private sealed class Commit(string id, int branch, string label, GitCommitType type, int first, int second, int cherry, bool explicitId, SourceSpan span) {
        internal readonly string Id = id;
        internal readonly int Branch = branch;
        internal readonly string Label = label;
        internal readonly GitCommitType Type = type;
        internal readonly int First = first;
        internal readonly int Second = second;
        internal readonly int Cherry = cherry;
        internal readonly bool ExplicitId = explicitId;
        internal readonly SourceSpan Span = span;
        /// <summary>The tags the text drawing writes after the id: as written, or a cherry-pick's <c>cherry-pick:&lt;source&gt;</c>.</summary>
        internal List<string>? Tags;
        /// <summary>Whether <c>type:</c> was written: a merge is then drawn as that type.</summary>
        internal bool Typed;
        /// <summary>Whether <c>tag:</c> was written, empty or not: a cherry-pick then does not name its source.</summary>
        internal bool Tagged;
        /// <summary>Its <c>data-ast</c> name (diagram-gitgraph parser/ast.ts).</summary>
        internal AstName? Ast { get => AstNames.Of(_ast); init => _ast = AstNames.Keep(value); }
        private readonly int _ast;
    }

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) => Read(document, width, null, null, out scene);

    /// <summary>Draws a parsed diagram as text, under the front matter title when the text has none of its own.</summary>
    internal static bool Arrange(MermaidDocument document, int width, string? caption, out TextScene? scene) => Read(document, width, null, caption, out scene);

    /// <summary>Draws a parsed diagram in pixels, from the same rows and with the same limits.</summary>
    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        // `gitGraph.diagramPadding` widens the room around the drawing on every side (diagram-gitgraph layout/layout.ts bounds).
        float padding = GitConfiguration.GitOptions(document).PaddingShift;
        var chart = new PixelChart(padding == 0 ? options : options with { Margin = MathF.Max(0, options.Margin + padding) }, caption);
        bool drawn = Read(document, 80, chart, null, out _);
        (scene, size) = (chart.Scene, chart.Size);
        return drawn;
    }

    private static bool Read(MermaidDocument document, int width, PixelChart? chart, string? caption, out TextScene? scene) {
        scene = null;
        if (chart is null && document.HasErrors)
            return false;
        string mainBranch = GitConfiguration.GitMainBranchName(document);
        // Mermaid 13 places the main branch by `gitGraph.mainBranchOrder` (diagram-gitgraph parser/build.ts).
        var branches = new List<Branch> { new(mainBranch, -1, GitConfiguration.GitOptions(document).MainBranchOrder) };
        // Branches and commits are the graph's nodes: the integrator's budget for pixels, the shared limit for cells.
        int maximumNodes = chart?.Options.MaxNodes ?? MermaidLimits.MaxNodes;
        var branchIds = new Dictionary<string, int>(StringComparer.Ordinal) { [mainBranch] = 0 };
        var commits = new List<Commit>();
        var commitIds = new Dictionary<string, int>(StringComparer.Ordinal);
        HashSet<string>? written = null;
        bool replaced = false;
        int current = 0;
        string direction = "LR";
        string? title = null;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow statement = ref document.Row(row);
            if (statement.Kind == SyntaxKind.GitDiagram) {
                ref GitDiagramData diagram = ref document.Table<GitDiagramData>().Items[statement.Payload];
                direction = DiagramDirections.Keyword(diagram.Direction);
                continue;
            }

            if (statement.Kind == SyntaxKind.Title) {
                // The last in-text title, when it is not empty, is drawn over the graph; else the front matter's (diagram-gitgraph
                // model.ts `title`, parser/parser.ts; D265), its blank runs as one space (shared parser/common-values.ts titleValue).
                title = new Title(new SyntaxNode(document, row)).TextSpan is { Length: > 0 } text ? TextDrops.OneLine(Decode(document.Text(text))) : null;
                continue;
            }
            if (statement.Kind < SyntaxKind.FlowchartDiagram || statement.Kind == SyntaxKind.GitTag)
                continue; // shared preamble and accessibility rows
            ref GitStatementData data = ref document.Table<GitStatementData>().Items[statement.Payload];
            if (data.Rejected)
                continue;
            if (!Value(document, data.Name, data.Quoted, GitQuoted.Name, out string? name, empty: true, lines: true)
                || !Value(document, data.Id, data.Quoted, GitQuoted.Id, out string? id, empty: true)
                || !Value(document, data.Tag, data.Quoted, GitQuoted.Tag, out string? tag, empty: true)
                || !Value(document, data.Parent, data.Quoted, GitQuoted.Parent, out string? parent, empty: true)) {
                return false;
            }
            // The text drawing's tags: every one written, `tag: ""` too (diagram-gitgraph model.ts `tags`).
            List<string>? tags = null;
            bool tagged = tag is not null;
            if (chart is null && tag is not null)
                (tags ??= []).Add(tag);
            // Mermaid draws no tag for `tag: ""`, and derives the id of a commit with `id: ""`.
            if (tag is { Length: 0 })
                tag = null;
            if (id is { Length: 0 })
                id = null;
            if (parent is { Length: 0 })
                parent = null;

            // A message is not drawn (Mermaid 13 neither): any line breaks or markup in it are fine.
            if (!Value(document, data.Message, data.Quoted, GitQuoted.Message, out _, empty: true, lines: true))
                return false;
            for (int child = statement.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                GitTagData more = document.Table<GitTagData>().Items[document.Row(child).Payload];
                if (!Value(document, more.Text, more.Quoted ? GitQuoted.Tag : GitQuoted.None, GitQuoted.Tag, out string? another, empty: true))
                    return false;
                tagged = true;
                if (chart is null)
                    (tags ??= []).Add(another ?? string.Empty);
                if (another is { Length: > 0 })
                    tag = tag is null ? another : string.Concat(tag, "\n", another);
            }

            switch (statement.Kind) {
                case SyntaxKind.GitCheckout:
                    if (!branchIds.TryGetValue(name!, out current))
                        return document.FailOnce(data.Name, DiagnosticCode.InvalidIdentifier);
                    continue;
                case SyntaxKind.GitBranch:
                    if (branches.Count + commits.Count >= maximumNodes)
                        return document.FailOnce(statement.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "branches and commits", chart is not null));
                    if (!branchIds.TryAdd(name!, branches.Count))
                        return document.FailOnce(data.Name, DiagnosticCode.DuplicateIdentifier);
                    branches.Add(new(name!, branches[current].Head, data.HasOrder ? data.Order : 0, statement.Span));
                    current = branches.Count - 1;
                    continue;
            }

            if (branches.Count + commits.Count >= maximumNodes)
                return document.FailOnce(statement.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximumNodes, "branches and commits", chart is not null));
            int first = branches[current].Head;
            int second = -1;
            int cherry = -1;
            AstName? ast = null;
            if (statement.Kind == SyntaxKind.GitMerge) {
                if (!branchIds.TryGetValue(name!, out int other))
                    return document.FailOnce(data.Name, DiagnosticCode.InvalidIdentifier);
                if (other == current || branches[other].Head < 0 || first < 0 || branches[other].Head == first)
                    return document.FailOnce(statement.Span, DiagnosticCode.InvalidOperation);
                second = branches[other].Head;
                ast = AstNames.On ? new("m:", name!, "#", AstName.Counted) : null;
            }
            else if (id is null)
                ast = s_unnamed;

            if (statement.Kind == SyntaxKind.GitCherryPick) {
                if (!commitIds.TryGetValue(id!, out cherry))
                    return document.FailOnce(data.Id, DiagnosticCode.InvalidIdentifier);
                Commit picked = commits[cherry];
                if (picked.Branch == current || first < 0 || (picked.Second >= 0 && parent is null))
                    return document.FailOnce(statement.Span, DiagnosticCode.InvalidOperation);
                if (parent is not null) {
                    if (!commitIds.TryGetValue(parent, out int chosen))
                        return document.FailOnce(data.Parent, DiagnosticCode.InvalidIdentifier);
                    if (chosen != picked.First && chosen != picked.Second)
                        return document.FailOnce(data.Parent, DiagnosticCode.InvalidOperation);
                }

                // Mermaid 13 (parser/build.ts cherryPick) names the parent it took when the picked commit is a merge.
                string picks = picked.Second >= 0 ? string.Concat(id, "|parent:", parent) : id!;
                tag = "🍒 " + picks + (tag is null ? "" : "\n" + tag);
                // A cherry-pick drops an empty tag, and without `tag:` names its source.
                tags?.RemoveAll(static written => written.Length == 0);
                if (chart is null && !tagged)
                    tags = [string.Concat("cherry-pick:", picks)];
                ast = AstNames.On ? new("cp:", id!, "#", AstName.Counted) : null;
                id = null;
            }

            string keyId = id ?? DerivedId(commits.Count, commitIds, written ??= WrittenIds(document));
            if (!commitIds.TryAdd(keyId, commits.Count)) {
                if (statement.Kind != SyntaxKind.GitCommit)
                    return document.FailOnce(data.Id, DiagnosticCode.DuplicateIdentifier);
                commitIds[keyId] = commits.Count;
                replaced = true;
            }
            // Mermaid 13 labels a commit by its id, never its message; an id-less commit by its derived id.
            string label = tag is null ? keyId : string.Concat(keyId, "\n", tag);
            commits.Add(new(keyId, current, label, data.Type, first, second, cherry, id is not null, statement.Span) { Tags = tags, Typed = !data.TypeSpan.IsEmpty, Tagged = tagged, Ast = ast });
            branches[current].Head = commits.Count - 1;
        }

        if (replaced)
            KeepLatestCommits(commits, commitIds);
        if (chart is not null) {
            int edges = 0;
            for (int i = 0; i < commits.Count; i++) {
                Commit commit = commits[i];
                edges += (commit.First >= 0 && commit.First != i ? 1 : 0)
                    + (commit.Second >= 0 && commit.Second != i ? 1 : 0)
                    + (commit.Cherry >= 0 && commit.Cherry != i ? 1 : 0);
                if (edges > chart.Options.MaxEdges)
                    return document.FailOnce(commit.Span, DiagnosticCode.TooManyEdges, Cap.Edges(chart.Options.MaxEdges, "links between commits", host: true));
            }
            return Draw(chart, branches, commits, direction, GitConfiguration.GitPaint(document, chart.Options), GitConfiguration.GitOptions(document), title);
        }
        return Draw(document, branches, commits, direction, string.IsNullOrWhiteSpace(title) ? caption : title, width, out scene);
    }

    /// <summary>The 32-bit golden-ratio constant of Mermaid 13's <c>nextId</c>.</summary>
    private const uint Golden = 0x9e3779b1;

    /// <summary>
    /// Mermaid 13's id for a commit written without one: <c>&lt;seq&gt;-</c> and the first seven hex digits of a multiplicative
    /// hash of the sequence number (<c>0-9e3779b</c>, <c>1-3c6ef36</c>, ...). An id already in use, or written as a commit's
    /// or merge's <c>id:</c> anywhere in the text, moves on to the next salt.
    /// </summary>
    internal static string DerivedId(int sequence, Dictionary<string, int> used, HashSet<string> written) {
        Buffer32<char> bufferStorage = default;
        Span<char> buffer = bufferStorage[..24];
        sequence.TryFormat(buffer, out int prefix, provider: CultureInfo.InvariantCulture);
        buffer[prefix++] = '-';
        for (uint salt = unchecked((uint)sequence + 1); ; salt = unchecked(salt + Golden)) {
            uint hash = unchecked(salt * Golden) >> 4;
            hash.TryFormat(buffer[prefix..], out int digits, "x7", CultureInfo.InvariantCulture);
            string id = new(buffer[..(prefix + digits)]);
            if (!used.ContainsKey(id) && !written.Contains(id))
                return id;
        }
    }

    /// <summary>The written commit and merge ids a derived id could take: only those of the <c>&lt;digits&gt;-&lt;hex&gt;</c> shape.</summary>
    private static HashSet<string> WrittenIds(MermaidDocument document) {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow statement = ref document.Row(row);
            if (statement.Kind is not (SyntaxKind.GitCommit or SyntaxKind.GitMerge))
                continue;
            ReadOnlySpan<char> id = document.Text(document.Table<GitStatementData>().Items[statement.Payload].Id);
            int dash = id.IndexOf('-');
            if (dash > 0 && id.Length - dash == 8 && !id[..dash].ContainsAnyExcept(MermaidText.Digits) && !id[(dash + 1)..].ContainsAnyExcept(HexDigits))
                ids.Add(id.ToString());
        }
        return ids;
    }

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdef");

    // References are identities, so replacing an id also retargets earlier
    // parent/cherry references. Keep the surviving commits in source sequence.
    private static void KeepLatestCommits(List<Commit> commits, Dictionary<string, int> ids) {
        int[] positions = new int[commits.Count];
        int count = 0;
        for (int i = 0; i < commits.Count; i++)
            if (ids[commits[i].Id] == i)
                positions[i] = count++;
        var survivors = new List<Commit>(count);
        for (int i = 0; i < commits.Count; i++) {
            Commit commit = commits[i];
            if (ids[commit.Id] != i)
                continue;
            survivors.Add(new(commit.Id, commit.Branch, commit.Label, commit.Type,
                Parent(commit.First), Parent(commit.Second), Parent(commit.Cherry), commit.ExplicitId, commit.Span) { Tags = commit.Tags, Typed = commit.Typed, Tagged = commit.Tagged, Ast = commit.Ast });
        }
        commits.Clear();
        commits.AddRange(survivors);

        int Parent(int index) => index < 0 ? -1 : positions[ids[commits[index].Id]];
    }

    /// <summary>
    /// Decodes a quoted value; a bare one is literal. Absent values are null. Ids, tags and branch names are drawn as written,
    /// markup, <c>&lt;br&gt;</c> and <c>fa:</c> icons included; only entity codes become their characters (diagram-gitgraph
    /// parser/convert.ts, D263, D268, #760). Where <paramref name="lines"/> allows line breaks (branch names, messages), a written
    /// <c>\n</c> is one, as Langium's string converter reads it (shared parser/common-values.ts <c>unquote</c>); elsewhere it is a
    /// blank, as a line break of the source is, which the browser shows as one.
    /// </summary>
    private static bool Value(MermaidDocument document, SourceSpan span, GitQuoted quoted, GitQuoted flag, out string? value, bool empty = false, bool lines = false) {
        value = null;
        if (span.IsEmpty && (quoted & flag) == 0)
            return true;
        value = (quoted & flag) != 0 ? MermaidText.DecodeReferences(MermaidText.UnescapeLangium(MermaidText.WithoutComments(document.Text(span)), stackalloc char[128], lineFeeds: lines), htmlBreaks: false) : MermaidText.WithoutComments(document.Text(span)).ToString();
        if (!lines && value.AsSpan().ContainsAny('\n', '\r'))
            value = value.ReplaceLineEndings(" ");
        return ((value.Length > 0 || empty) && ValidDiagramLabel(value, literal: true)) || document.FailOnce(span, DiagnosticCode.InvalidLabelText);
    }
}
