namespace Diagramma.Editor.CSharp;

/// <summary>
/// Writes lines between boxes, several plain ones in a row as one <c>Path</c>. Path also adds the boxes that show nothing but
/// their name, so these need no call of their own.
/// </summary>
/// <param name="code">The program.</param>
/// <param name="line">The call for one plain line.</param>
internal sealed class CSharpPaths(CSharpCode code, string line) {
    private const int Longest = 8; // names in one call
    private readonly List<string> _run = [];
    private readonly HashSet<string> _toAdd = new(StringComparer.Ordinal);

    /// <summary>Takes the plain boxes at the end of the program so far that the paths can add in the same order.</summary>
    /// <param name="plain">The two ends of each plain line, in the order they are written.</param>
    /// <param name="named">Boxes that the program names before the paths: only the first that a path adds can be one of them.</param>
    public void Begin(List<(string From, string To)> plain, params ReadOnlySpan<string> named) {
        List<string> last = code.TakePlain();
        if (last.Count == 0)
            return;
        var first = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach ((string from, string to) in plain) {
            first.TryAdd(from, first.Count);
            first.TryAdd(to, first.Count);
        }
        int start = last.Count, next = int.MaxValue;
        while (start > 0 && first.TryGetValue(last[start - 1], out int at) && at < next)
            (start, next) = (start - 1, at);
        foreach (string name in named)
            start = Math.Max(start, last.IndexOf(name));
        code.Plain(last[..start]);
        _toAdd.UnionWith(last[start..]);
    }

    public void Plain(string from, string to) {
        if (_run.Count == 0 || _run[^1] != from || _run.Count == Longest) {
            End();
            _run.Add(from);
        }
        _run.Add(to);
    }

    /// <summary>Writes the lines so far. Has to stand before any other call.</summary>
    public void End() {
        if (_run.Count == 0)
            return;
        bool adds = false;
        foreach (string name in _run)
            adds |= _toAdd.Remove(name);
        code.Call(adds || _run.Count > 2 ? CSharpNames.Path : line, _run.ConvertAll<string?>(CSharpText.Literal).ToArray());
        _run.Clear();
    }
}
