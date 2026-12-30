using System.Runtime.InteropServices;
using Diagramma.Mermaid.Diagrams.Git;

namespace Diagramma.Mermaid;

/// <summary>Builds a git graph: commits on branches. Start with <see cref="MermaidDiagram.GitGraph"/>.</summary>
/// <remarks>
/// The order of the calls is the order of the commits. Each branch has a builder of its own, and a commit goes to the branch it is
/// called on, so there is no checkout: the builder that <see cref="MermaidDiagram.GitGraph"/> returns stands for the first branch,
/// and it still does after a call of <see cref="Branch"/>. To commit in turns, keep the builder that <see cref="InBranch"/> returns.
/// </remarks>
/// <example><code>
/// var graph = MermaidDiagram.GitGraph()
///     .Commit("start")
///     .Branch("search", search =&gt; search.Commit("index"))
///     .Merge("search");
/// Console.WriteLine(graph.ToMermaid());
/// </code></example>
public sealed class GitGraphBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    /// <summary>What Mermaid reads as something else than the name of a branch, unless it is in quotes.</summary>
    private static readonly string[] s_words = [
        "cherry-pick", "HIGHLIGHT", "gitGraph", "checkout", "REVERSE", "commit", "NORMAL", "branch", "switch", "merge", "LR", "TB", "BT", "title", "accTitle", "accDescr",
    ];

    /// <summary>A branch. Mermaid checks each statement against the ones before it, so what it would refuse is an error of the call.</summary>
    private struct Lane {
        internal string Name;

        /// <summary>The last commit, or -1.</summary>
        internal int Head;
        internal int? Order;
    }

    /// <summary>A commit; its parents are -1 where it has none.</summary>
    private struct Made {
        internal int Lane, First, Second;
        internal bool IsMerge;
    }

    private readonly GitGraphBuilder _graph;
    private readonly string _main;
    // Of the graph itself; the builders of the other branches use these.
    private readonly List<Lane> _lanes = [];
    private readonly List<Made> _commits = [];
    private readonly Dictionary<string, int> _laneOf, _commitOf;
    private List<GitGraphBuilder?>? _branches;
    private int _current;

    internal GitGraphBuilder(DiagramDirection direction, string mainBranch) : base(direction switch {
        DiagramDirection.LeftToRight => "gitGraph\n",
        DiagramDirection.TopToBottom => "gitGraph TB:\n",
        DiagramDirection.BottomToTop => "gitGraph BT:\n",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "A git graph runs from left to right, from top to bottom or from bottom to top."),
    }, s_syntax) {
        ArgumentNullException.ThrowIfNull(mainBranch);
        if (!IsPlain(mainBranch))
            throw new ArgumentException($"'{ControlText.Visible(mainBranch)}' cannot be the name of the first branch: use letters, digits, '-', '_', '.' and '/'.", nameof(mainBranch));
        _graph = this;
        _main = mainBranch;
        _laneOf = new(StringComparer.Ordinal);
        _commitOf = new(StringComparer.Ordinal);
        Start();
    }

    private GitGraphBuilder(GitGraphBuilder graph, int lane) : base(graph.Source) {
        _graph = graph;
        _main = graph._main;
        (_laneOf, _commitOf) = (graph._laneOf, graph._commitOf);
        Container = lane;
    }

    /// <summary>Adds a commit to this branch.</summary>
    /// <param name="id">What it shows, and the name <c>CherryPick</c> uses. Without one, Mermaid makes one up.</param>
    /// <param name="tag">A tag, such as a version.</param>
    /// <param name="kind">How it is drawn.</param>
    /// <param name="message">The commit message. No picture has it: mermaid.js can show it when the mouse is over the commit.</param>
    /// <exception cref="ArgumentException">There is a commit with this id already.</exception>
    public GitGraphBuilder Commit(string? id = null, string? tag = null, GitCommitType kind = GitCommitType.Normal, string? message = null) =>
        Commit(id, tag is null ? default : new ReadOnlySpan<string>(in tag), kind, message);

    /// <summary>Adds a commit with several tags to this branch.</summary>
    /// <param name="id">What it shows, and the name <c>CherryPick</c> uses. Null to have Mermaid make one up.</param>
    /// <param name="tags">Its tags.</param>
    /// <param name="kind">How it is drawn.</param>
    /// <param name="message">The commit message. No picture has it: mermaid.js can show it when the mouse is over the commit.</param>
    /// <exception cref="ArgumentException">There is a commit with this id already.</exception>
    public GitGraphBuilder Commit(string? id, ReadOnlySpan<string> tags, GitCommitType kind = GitCommitType.Normal, string? message = null) {
        string type = Type(kind);
        CheckNew(id);
        SourceText output = Line();
        output.Write("commit");
        Option(output, " id: ", id);
        Tags(output, tags);
        output.Write(type);
        Option(output, " msg: ", message);
        output.Write('\n');
        Add(id, second: -1, isMerge: false);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Commit(string?, ReadOnlySpan{string}, GitCommitType, string?)"/>
    public GitGraphBuilder Commit(string? id, string[] tags, GitCommitType kind = GitCommitType.Normal, string? message = null) {
        ArgumentNullException.ThrowIfNull(tags);
        return Commit(id, new ReadOnlySpan<string>(tags), kind, message);
    }

    /// <summary>Adds a commit for each id to this branch.</summary>
    /// <param name="ids">What the commits show.</param>
    public GitGraphBuilder Commits(params ReadOnlySpan<string> ids) {
        foreach (string id in ids)
            Commit(id);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Commits(ReadOnlySpan{string})"/>
    public GitGraphBuilder Commits(params string[] ids) {
        ArgumentNullException.ThrowIfNull(ids);
        return Commits(new ReadOnlySpan<string>(ids));
    }

    /// <summary>Adds a commit for each item to this branch, the first item first.</summary>
    /// <param name="items">The items.</param>
    /// <param name="id">What an item's commit shows.</param>
    /// <param name="tag">Its tag, or null.</param>
    /// <param name="kind">How it is drawn.</param>
    public GitGraphBuilder Commits<T>(IEnumerable<T> items, Func<T, string?> id, Func<T, string?>? tag = null, Func<T, GitCommitType>? kind = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(id);
        foreach (T item in items)
            Commit(id(item), tag?.Invoke(item), kind?.Invoke(item) ?? GitCommitType.Normal);
        return this;
    }

    /// <summary>Starts a branch at the last commit of this one, or goes on with the branch that has this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="commits">Adds its commits. What follows the call goes to this branch again.</param>
    /// <param name="order">
    /// Where it is drawn among the branches: those with a lower number come first, and those with the same number in the order they
    /// were added. The first branch has 0, as has every branch without a number.
    /// </param>
    public GitGraphBuilder Branch(string name, Action<GitGraphBuilder> commits, int? order = null) {
        ArgumentNullException.ThrowIfNull(commits);
        commits(InBranch(name, order));
        return this;
    }

    /// <summary>The builder of a branch, which starts at the last commit of this one if there is none with this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="order">Where it is drawn among the branches; see <see cref="Branch"/>.</param>
    /// <exception cref="ArgumentException">The branch is there and has another order.</exception>
    /// <example><code>
    /// var main = MermaidDiagram.GitGraph().Commit("init");
    /// var develop = main.InBranch("develop").Commit("work");
    /// main.Commit("fix");
    /// develop.Merge("main");
    /// main.Merge("develop", tag: "v1.0");
    /// Console.WriteLine(main.ToMermaid());
    /// </code></example>
    public GitGraphBuilder InBranch(string name, int? order = null) {
        ArgumentNullException.ThrowIfNull(name);
        if (order < 0)
            throw new ArgumentOutOfRangeException(nameof(order), order, "The order of a branch is zero or more.");
        string key = SourceWriter.Key(name);
        if (_laneOf.TryGetValue(key, out int lane)) {
            if (order is not null && order != _graph._lanes[lane].Order)
                throw new ArgumentException($"The branch '{ControlText.Visible(name)}' was added with another order. Leave it out to go on with it.", nameof(order));
        }
        else {
            SourceText output = Line();
            output.Write("branch ");
            WriteName(output, name);
            if (order is { } place) {
                output.Write(" order: ");
                output.Write(place);
            }
            output.Write('\n');
            lane = _graph._current = _graph._lanes.Count;
            _graph._lanes.Add(new() { Name = name, Head = _graph._lanes[Container].Head, Order = order });
            _laneOf.Add(key, lane);
        }
        return lane == 0 ? _graph : BuilderParts.Open(ref _graph._branches, _graph, lane, static (graph, part) => new GitGraphBuilder(graph, part));
    }

    /// <summary>Merges another branch into this one, which adds a commit to this one.</summary>
    /// <param name="branch">The name of the other branch.</param>
    /// <param name="id">What the commit shows, and the name <c>CherryPick</c> uses; nothing when left out.</param>
    /// <param name="tag">A tag, such as a version.</param>
    /// <param name="kind">How the commit is drawn; as a merge when left out.</param>
    /// <exception cref="ArgumentException">There is no such branch, or a commit with this id already.</exception>
    /// <exception cref="InvalidOperationException">One of the branches has no commit, or there is nothing to merge.</exception>
    public GitGraphBuilder Merge(string branch, string? id = null, string? tag = null, GitCommitType? kind = null) =>
        Merge(branch, id, tag is null ? default : new ReadOnlySpan<string>(in tag), kind);

    /// <summary>Merges another branch into this one, with several tags.</summary>
    /// <param name="branch">The name of the other branch.</param>
    /// <param name="id">What the commit shows, and the name <c>CherryPick</c> uses; null for nothing.</param>
    /// <param name="tags">The tags of the commit.</param>
    /// <param name="kind">How the commit is drawn; as a merge when left out.</param>
    /// <exception cref="ArgumentException">There is no such branch, or a commit with this id already.</exception>
    /// <exception cref="InvalidOperationException">One of the branches has no commit, or there is nothing to merge.</exception>
    public GitGraphBuilder Merge(string branch, string? id, ReadOnlySpan<string> tags, GitCommitType? kind = null) {
        ArgumentNullException.ThrowIfNull(branch);
        string type = kind switch {
            null => "",
            GitCommitType.Normal => " type: NORMAL",
            { } given => Type(given),
        };
        int here = Here(), head = _graph._lanes[here].Head;
        if (!_laneOf.TryGetValue(SourceWriter.Key(branch), out int other))
            throw Unknown("branch", branch, _laneOf.Keys, "Add it with Branch or InBranch first.", nameof(branch));
        string into = ControlText.Visible(_graph._lanes[here].Name), from = ControlText.Visible(branch);
        int last = _graph._lanes[other].Head;
        if (other == here)
            throw new InvalidOperationException($"'{from}' cannot be merged into itself. Call Merge on the branch that gets the commits.");
        if (head < 0 || last < 0)
            throw new InvalidOperationException($"'{from}' cannot be merged into '{into}', because '{(head < 0 ? into : from)}' has no commit yet.");
        if (head == last || _graph._commits[head].Lane == other)
            throw new InvalidOperationException($"'{from}' cannot be merged into '{into}', which has no commit of its own since it started there. Mermaid refuses that: add a commit to '{into}' first.");
        CheckNew(id);
        SourceText output = Line();
        output.Write("merge ");
        WriteName(output, branch);
        Option(output, " id: ", id);
        Tags(output, tags);
        output.Write(type);
        output.Write('\n');
        Add(id, last, isMerge: true);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Merge(string, string?, ReadOnlySpan{string}, GitCommitType?)"/>
    public GitGraphBuilder Merge(string branch, string? id, string[] tags, GitCommitType? kind = null) {
        ArgumentNullException.ThrowIfNull(tags);
        return Merge(branch, id, new ReadOnlySpan<string>(tags), kind);
    }

    /// <summary>Copies a commit of another branch to this one.</summary>
    /// <param name="id">The id of that commit.</param>
    /// <param name="tag">A tag for the copy; when left out, it says which commit was picked. Empty for none.</param>
    /// <param name="parent">Which parent to compare with, by its id. Only a merge needs it, and only a merge has two.</param>
    /// <exception cref="ArgumentException">There is no commit with this id yet, or <paramref name="parent"/> is not its parent.</exception>
    /// <exception cref="InvalidOperationException">The commit is on this branch, or this branch has no commit yet.</exception>
    public GitGraphBuilder CherryPick(string id, string? tag = null, string? parent = null) =>
        CherryPick(id, tag is null ? default : new ReadOnlySpan<string>(in tag), parent);

    /// <summary>Copies a commit of another branch to this one, with several tags.</summary>
    /// <param name="id">The id of that commit.</param>
    /// <param name="tags">The tags of the copy; without any, one says which commit was picked.</param>
    /// <param name="parent">Which parent to compare with, by its id. Only a merge needs it, and only a merge has two.</param>
    /// <exception cref="ArgumentException">There is no commit with this id yet, or <paramref name="parent"/> is not its parent.</exception>
    /// <exception cref="InvalidOperationException">The commit is on this branch, or this branch has no commit yet.</exception>
    public GitGraphBuilder CherryPick(string id, ReadOnlySpan<string> tags, string? parent = null) {
        ArgumentNullException.ThrowIfNull(id);
        int here = Here();
        if (!_commitOf.TryGetValue(SourceWriter.Key(id), out int commit))
            throw Unknown("commit", id, _commitOf.Keys, "Give a commit this id first.", nameof(id));
        Made picked = _graph._commits[commit];
        string shown = ControlText.Visible(id);
        if (picked.Lane == here)
            throw new InvalidOperationException($"'{shown}' is on this branch already. Call CherryPick on the branch that gets the copy.");
        if (_graph._lanes[here].Head < 0)
            throw new InvalidOperationException($"'{shown}' cannot be picked into '{ControlText.Visible(_graph._lanes[here].Name)}', which has no commit yet.");
        if (parent is null ? picked.IsMerge : !_commitOf.TryGetValue(SourceWriter.Key(parent), out int against) || (against != picked.First && against != picked.Second))
            throw new ArgumentException(parent is null ? $"'{shown}' is a merge. Say which of its parents to compare with: parent." : $"'{ControlText.Visible(parent)}' is not a parent of '{shown}'.", nameof(parent));
        SourceText output = Line();
        output.Write("cherry-pick");
        Option(output, " id: ", id);
        Option(output, " parent: ", parent);
        if (tags is [""])
            output.Write(" tag: \"\"");
        else
            Tags(output, tags);
        output.Write('\n');
        Add(null, commit, isMerge: false);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="CherryPick(string, ReadOnlySpan{string}, string?)"/>
    public GitGraphBuilder CherryPick(string id, string[] tags, string? parent = null) {
        ArgumentNullException.ThrowIfNull(tags);
        return CherryPick(id, new ReadOnlySpan<string>(tags), parent);
    }

    private protected override void Start() {
        _lanes.Clear();
        _commits.Clear();
        _laneOf.Clear();
        _commitOf.Clear();
        _current = 0;
        _lanes.Add(new() { Name = _main, Head = -1 });
        _laneOf.Add(_main, 0);
        if (_main == "main")
            return;
        Source.Elements.Write("%%{init: {\"gitGraph\": {\"mainBranchName\": \"");
        Source.Elements.Write(_main);
        Source.Elements.Write("\"}}}%%\n");
    }

    /// <summary>The number of this branch.</summary>
    private int Here() => Container < _graph._lanes.Count ? Container : throw new InvalidOperationException("The diagram was cleared, and this part of it is gone.");

    /// <summary>The text for a statement on this branch.</summary>
    private SourceText Line() {
        int here = Here();
        SourceText output = Source.Elements;
        if (_graph._current != here) {
            _graph._current = here;
            output.Write("checkout ");
            WriteName(output, _graph._lanes[here].Name);
            output.Write('\n');
        }
        return output;
    }

    private void CheckNew(string? id) {
        if (id is not null && _commitOf.ContainsKey(SourceWriter.Key(id)))
            throw new ArgumentException($"The diagram already has a commit '{ControlText.Visible(id)}'. Mermaid would draw only the last one: give this one another id.", nameof(id));
    }

    private void Add(string? id, int second, bool isMerge) {
        int commit = _graph._commits.Count;
        ref Lane lane = ref CollectionsMarshal.AsSpan(_graph._lanes)[Container];
        _graph._commits.Add(new() { Lane = Container, First = lane.Head, Second = second, IsMerge = isMerge });
        lane.Head = commit;
        if (id is not null)
            _commitOf.Add(SourceWriter.Key(id), commit);
    }

    private static ArgumentException Unknown(string kind, string name, IEnumerable<string> known, string how, string parameter) =>
        new($"There is no {kind} '{ControlText.Visible(name)}' yet{(NameTable.Closest(name, known) is { } closest ? $" (did you mean '{ControlText.Visible(closest)}'?)" : "")}. {how}", parameter);

    private static string Type(GitCommitType kind) => kind switch {
        GitCommitType.Normal => "",
        GitCommitType.Reverse => " type: REVERSE",
        GitCommitType.Highlight => " type: HIGHLIGHT",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static void Tags(SourceText output, ReadOnlySpan<string> tags) {
        foreach (string tag in tags)
            Option(output, " tag: ", tag);
    }

    private static void Option(SourceText output, string key, string? value) {
        if (value is null)
            return;
        output.Write(key);
        SourceWriter.Quoted(output, value, isMarkdown: false, TextPlace.Git);
    }

    private static void WriteName(SourceText output, string name) {
        if (IsPlain(name))
            output.Write(name);
        else
            SourceWriter.Quoted(output, name, isMarkdown: false, TextPlace.Git);
    }

    /// <summary>Whether Mermaid reads the name of a branch without quotes.</summary>
    private static bool IsPlain(string name) {
        if (name.Length == 0 || !(char.IsAsciiLetter(name[0]) || name[0] == '_') || name[^1] is '.' or '/' || Array.IndexOf(s_words, name) >= 0)
            return false;
        foreach (char value in name) {
            if (!char.IsAsciiLetterOrDigit(value) && value is not ('_' or '-' or '.' or '/'))
                return false;
        }
        return true;
    }
}
