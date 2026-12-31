
namespace Diagramma.Mermaid.Comparison;

/// <summary>
/// Finds which part of the newer version each part of the older one is. Every step gives the parts that are left one key each and joins equal keys in
/// their order, so the work grows with the number of parts and not with its square, however alike they are.
/// </summary>
internal sealed class VersionMatcher {
    private delegate ulong PartKey(in VersionPart part, int at, bool old);

    private readonly VersionPart[] _old, _new;
    private readonly string _oldSource, _newSource;
    private readonly ulong[] _oldKeys, _newKeys;
    private readonly int[] _next;
    /// <summary>How many parts of the newer version stand in the same gap, for <see cref="JoinInPlace"/>.</summary>
    private readonly int[] _run;
    private readonly Dictionary<ulong, int> _first = [];

    /// <summary>The part of the newer version for each of the older, or -1; and the other way round.</summary>
    public int[] ToNew { get; }
    public int[] ToOld { get; }

    /// <summary>For each part of the newer version, whether it was moved.</summary>
    public bool[] Moved { get; }

    private VersionMatcher(DiagramVersion older, DiagramVersion newer) {
        (VersionPart[] old, VersionPart[] @new) = (older.Parts, newer.Parts);
        (_old, _new, _oldSource, _newSource) = (old, @new, older.Source, newer.Source);
        (_oldKeys, _newKeys, _next, _run) = (new ulong[old.Length], new ulong[@new.Length], new int[old.Length], new int[@new.Length]);
        (ToNew, ToOld, Moved) = (new int[old.Length], new int[@new.Length], new bool[@new.Length]);
        ToNew.AsSpan().Fill(-1);
        ToOld.AsSpan().Fill(-1);
    }

    public static VersionMatcher Match(DiagramVersion old, DiagramVersion @new) {
        var matcher = new VersionMatcher(old, @new);
        matcher.MatchBoxes();
        matcher.MatchLinks();
        matcher.FindMoved();
        return matcher;
    }

    /// <summary>Whether two parts that are the same one say something else.</summary>
    public static bool Differs(in VersionPart old, in VersionPart @new) =>
        old.IdHash != @new.IdHash || old.LabelHash != @new.LabelHash || old.Content != @new.Content;

    private void MatchBoxes() {
        if (_old.Length == 0 || _new.Length == 0)
            return;
        // The id, for all that have one.
        Join(static (in part, _, _) => part.IdHash == 0 ? 0 : Key(part, part.IdHash));

        // An id written anew, with the same text and the same links.
        ulong[] oldLinks = Links(old: true), newLinks = Links(old: false), oldPaths = Paths(_old), newPaths = Paths(_new);
        Join((in part, at, old) => part.IdHash == 0 || part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, (old ? oldLinks : newLinks)[at], (old ? oldPaths : newPaths)[at]));
        Join((in part, at, old) => part.IdHash == 0 || part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, (old ? oldLinks : newLinks)[at]));
        Join((in part, at, old) => part.IdHash == 0 || !part.Telling ? 0 : Key(part, part.Content, (old ? oldLinks : newLinks)[at]));

        // Without ids: the text, with as much around it as is the same.
        ulong[] oldAround = Around(_old), newAround = Around(_new);
        Join((in part, at, old) => part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, part.Content, (old ? oldPaths : newPaths)[at], (old ? oldAround : newAround)[at]), named: false);
        Join((in part, at, old) => part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, part.Content, (old ? oldPaths : newPaths)[at]), named: false);
        Join((in part, at, old) => part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, (old ? oldPaths : newPaths)[at]), named: false);
        Join(static (in part, _, _) => part.LabelHash == 0 ? 0 : Key(part, part.LabelHash, part.Content), named: false);
        Join(static (in part, _, _) => part.LabelHash == 0 ? 0 : Key(part, part.LabelHash), named: false);
        // One that shows no text: all it says, in its place, then anywhere.
        Join((in part, at, old) => part.LabelHash != 0 || part.IdHash != 0 ? 0 : Key(part, part.Content, (old ? oldPaths : newPaths)[at], (old ? oldAround : newAround)[at]), named: false);

        // Then by what is in it, and by its neighbours. The second round is for what is in a group that the first one found.
        for (int round = 0; round < 2; round++) {
            JoinByChildren();
            JoinInPlace(links: false);
            // More or fewer than there were: from the first on, those that show nearly the same.
            JoinInPlace(links: false, counted: false);
        }
    }

    private void MatchLinks() {
        if (_old.Length == 0 || _new.Length == 0)
            return;
        ulong[] oldAround = Around(_old), newAround = Around(_new);
        JoinLinks((in part, at, old) => part.Ordered ? Key(part, part.LabelHash, part.Content, (old ? oldAround : newAround)[at]) : 0);
        JoinLinks(static (in part, _, _) => Key(part, part.LabelHash, part.Content));
        JoinLinks(static (in part, _, _) => part.Ordered && part.LabelHash == 0 ? 0 : Key(part, part.LabelHash));
        JoinInPlace(links: true);
        // Where order says nothing, two links between the same boxes are the same one with another text.
        JoinLinks(static (in part, _, _) => part.Ordered ? 0 : Key(part, 0));

        void JoinLinks(PartKey key) {
            Join((in part, at, old) => key(in part, at, old) is not (not 0 and var rest) ? 0
                : TextHash.Add(TextHash.Add(rest, End(part.FromPart, part.FromHash, old)), End(part.ToPart, part.ToHash, old)), links: true);
        }
    }

    // The box at an end, by one number in both versions; what no part is known for goes by its name.
    private ulong End(int part, ulong name, bool old) => part < 0 ? name : 1 + (ulong)Canonical(part, old);

    private int Canonical(int part, bool old) => part < 0 ? -1 : !old ? part : ToNew[part] is >= 0 and var match ? match : _new.Length + part;

    private static ulong Key(in VersionPart part, ulong first, ulong second = 0, ulong third = 0, ulong fourth = 0) =>
        TextHash.Add(TextHash.Add(TextHash.Add(TextHash.Add((ulong)part.Syntax, first), second), third), fourth);

    /// <summary>The links of each box as a sum, so that their order does not count: which way, their text, and the box at the other end, or what that shows while it is not known.</summary>
    private ulong[] Links(bool old) {
        VersionPart[] parts = old ? _old : _new;
        ulong[] sums = new ulong[parts.Length];
        foreach (ref readonly VersionPart link in parts.AsSpan()) {
            if (link.Kind != DiagramPartKind.Link)
                continue;
            if (link.FromPart >= 0)
                sums[link.FromPart] += TextHash.Add(TextHash.Add(1, link.LabelHash), Other(link.ToPart, link.ToHash));
            if (link.ToPart >= 0)
                sums[link.ToPart] += TextHash.Add(TextHash.Add(2, link.LabelHash), Other(link.FromPart, link.FromHash));
        }
        return sums;

        ulong Other(int at, ulong name) {
            return at < 0 ? name : (old ? ToNew[at] >= 0 : ToOld[at] >= 0) ? End(at, name, old) : Shown(parts[at]);
        }
    }

    private static ulong Shown(in VersionPart part) => part.LabelHash != 0 ? part.LabelHash : part.IdHash;

    /// <summary>What the groups around each part show, the innermost last.</summary>
    private static ulong[] Paths(VersionPart[] parts) {
        ulong[] paths = new ulong[parts.Length];
        var waiting = new Stack<int>();
        for (int i = 0; i < parts.Length; i++) {
            // A group can be read behind what is in it.
            for (int at = i; at >= 0 && paths[at] == 0 && waiting.Count <= parts.Length; at = parts[at].Group)
                waiting.Push(at);
            while (waiting.TryPop(out int at))
                paths[at] = parts[at].Group is >= 0 and var group ? TextHash.Add(paths[group], Shown(parts[group])) : 1;
        }
        return paths;
    }

    /// <summary>What the nearest parts before and behind each one in its group show.</summary>
    private static ulong[] Around(VersionPart[] parts) {
        ulong[] around = new ulong[parts.Length];
        var last = new Dictionary<(int, bool), int>();
        for (int i = 0; i < parts.Length; i++) {
            (int, bool) row = (parts[i].Group, IsActor(parts[i]));
            if (last.TryGetValue(row, out int before)) {
                around[i] = TextHash.Add(1, Shown(parts[before]));
                around[before] = TextHash.Add(around[before], Shown(parts[i]));
            }
            last[row] = i;
        }
        return around;
    }

    /// <summary>The participants stand beside each other, and all else in a sequence diagram below each other.</summary>
    private static bool IsActor(in VersionPart part) => part.Syntax is SyntaxKind.SequenceParticipant or SyntaxKind.ZenUmlParticipant;


    /// <param name="key">The key of a part of the older (true) or the newer version; 0 for one that this step leaves out.</param>
    /// <param name="named">Whether two that both have an id can be the same: they have different ones by now.</param>
    /// <param name="links">Whether this is about the links, and else about all but them.</param>
    private void Join(PartKey key, bool named = true, bool links = false) {
        for (int i = 0; i < _old.Length; i++)
            _oldKeys[i] = ToNew[i] < 0 && _old[i].Kind == DiagramPartKind.Link == links ? key(in _old[i], i, true) : 0;
        for (int i = 0; i < _new.Length; i++)
            _newKeys[i] = ToOld[i] < 0 && _new[i].Kind == DiagramPartKind.Link == links ? key(in _new[i], i, false) : 0;
        JoinKeys((old, @new) => named || _old[old].IdHash == 0 || _new[@new].IdHash == 0);
    }

    private void JoinKeys(Func<int, int, bool>? fits = null) {
        _first.Clear();
        for (int i = _old.Length - 1; i >= 0; i--) {
            if (_oldKeys[i] == 0)
                continue;
            _next[i] = _first.TryGetValue(_oldKeys[i], out int behind) ? behind : -1;
            _first[_oldKeys[i]] = i;
        }
        if (_first.Count == 0)
            return;
        for (int i = 0; i < _new.Length; i++) {
            if (_newKeys[i] == 0 || !_first.TryGetValue(_newKeys[i], out int old) || old < 0)
                continue;
            _first[_newKeys[i]] = _next[old];
            if (fits is null || fits(old, i))
                (ToNew[old], ToOld[i]) = (i, old);
        }
    }

    /// <summary>A group whose text was changed is the one that its first known part is in now.</summary>
    private void JoinByChildren() {
        for (int i = 0; i < _old.Length; i++) {
            if (ToNew[i] is not (>= 0 and var child) || _old[i].Group is not (>= 0 and var old) || _new[child].Group is not (>= 0 and var @new) || ToNew[old] >= 0 || ToOld[@new] >= 0)
                continue;
            if (_old[old].Syntax == _new[@new].Syntax && (_old[old].IdHash == 0 || _new[@new].IdHash == 0))
                (ToNew[old], ToOld[@new]) = (@new, old);
        }
    }

    /// <summary>
    /// Between two neighbours that are known, as many parts of one kind as there were: they are the same ones when each says the same but for its text,
    /// or shows nearly the same text. Several that show little more than their text need the latter. For links, their ends say which are the same.
    /// </summary>
    private void JoinInPlace(bool links, bool counted = true) {
        Places(_old, old: true, links, counted, _oldKeys);
        Places(_new, old: false, links, counted, _newKeys);
        JoinKeys((old, @new) => links || ((_old[old].IdHash == 0 || _new[@new].IdHash == 0)
            && ((counted && _run[@new] == 1 && _old[old].LabelHash == 0 && _new[@new].LabelHash == 0) || (counted && _old[old].Content == _new[@new].Content && (_run[@new] == 1 || _new[@new].Telling)) || IsLike(_old[old].Label.Of(_oldSource), _new[@new].Label.Of(_newSource)))));
    }

    private void Places(VersionPart[] parts, bool old, bool links, bool counted, ulong[] keys) {
        int[] known = old ? ToNew : ToOld;
        keys.AsSpan().Clear();
        // The gap that is open in each row: the part before it, and those in it, linked from the last to the first.
        var gaps = new Dictionary<(int Group, bool Actor, SyntaxKind Syntax), (ulong Before, int Last, int Count)>();
        int[] linked = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++) {
            ref readonly VersionPart part = ref parts[i];
            if (links && !part.Ordered)
                continue;
            // Messages have all that stands between them as neighbours; boxes only those of their own kind.
            (int, bool, SyntaxKind) row = (Canonical(part.Group, old), IsActor(part), links ? default : part.Syntax);
            bool open = gaps.TryGetValue(row, out (ulong Before, int Last, int Count) gap);
            if (!open)
                gap = (1, -1, 0);
            if (known[i] >= 0) {
                ulong here = 2 + (ulong)(old ? known[i] : i);
                Close(row.Item1, gap, here);
                gap = (here, -1, 0);
            }
            else if (part.Kind == DiagramPartKind.Link == links) {
                linked[i] = gap.Last;
                gap = (gap.Before, i, gap.Count + 1);
            }
            gaps[row] = gap;
        }
        foreach (KeyValuePair<(int Group, bool Actor, SyntaxKind Syntax), (ulong Before, int Last, int Count)> row in gaps)
            Close(row.Key.Group, row.Value, 1);

        void Close(int group, (ulong Before, int Last, int Count) gap, ulong behind) {
            int number = gap.Count;
            for (int at = gap.Last; at >= 0; at = linked[at], number--) {
                if (!old)
                    _run[at] = gap.Count;
                ulong key = TextHash.Add(TextHash.Add(TextHash.Add((ulong)parts[at].Syntax, (ulong)(group + 1)), gap.Before), behind);
                keys[at] = links
                    ? TextHash.Add(TextHash.Add(key, End(parts[at].FromPart, parts[at].FromHash, old)), End(parts[at].ToPart, parts[at].ToHash, old))
                    : TextHash.Add(TextHash.Add(key, (ulong)number), counted ? (ulong)gap.Count : 0);
            }
        }
    }

    /// <summary>Whether the starts and the ends that two texts share are half of the longer one or more.</summary>
    private static bool IsLike(ReadOnlySpan<char> old, ReadOnlySpan<char> @new) {
        int shorter = Math.Min(old.Length, @new.Length), longer = Math.Max(old.Length, @new.Length), start = old.CommonPrefixLength(@new), end = 0;
        while (end < shorter - start && old[^(end + 1)] == @new[^(end + 1)])
            end++;
        return longer > 0 && (start + end) * 2 >= longer;
    }

    /// <summary>
    /// What is in another group, and of those that stay in theirs, the fewest that need a new place for the others to be in the order they were:
    /// all but the longest run that is still in order.
    /// </summary>
    private void FindMoved() {
        var rows = new Dictionary<(int, bool), List<int>>();
        for (int i = 0; i < _new.Length; i++) {
            if (ToOld[i] is not (>= 0 and var old))
                continue;
            ref readonly VersionPart part = ref _new[i];
            if (part.Kind == DiagramPartKind.Link && !part.Ordered)
                continue;
            if (Canonical(_old[old].Group, old: true) != part.Group) {
                Moved[i] = true;
                continue;
            }
            if (!part.Ordered)
                continue;
            (int, bool) row = (part.Group, IsActor(part));
            if (!rows.TryGetValue(row, out List<int>? places))
                rows.Add(row, places = []);
            places.Add(i);
        }
        var tails = new List<int>();
        int[] before = new int[_new.Length];
        foreach (List<int> places in rows.Values) {
            tails.Clear();
            foreach (int i in places) {
                int low = 0, high = tails.Count;
                while (low < high) {
                    int middle = (low + high) >>> 1;
                    if (ToOld[tails[middle]] < ToOld[i])
                        low = middle + 1;
                    else
                        high = middle;
                }
                before[i] = low == 0 ? -1 : tails[low - 1];
                if (low == tails.Count)
                    tails.Add(i);
                else
                    tails[low] = i;
                Moved[i] = true;
            }
            for (int at = tails[^1]; at >= 0; at = before[at])
                Moved[at] = false;
        }
    }
}
