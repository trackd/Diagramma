using System.Collections;

namespace Diagramma.Layout;

/// <summary>
/// The hosts of <see cref="SecurityProfile.AllowedHosts"/>: a copy of what the host gave, in lower case, in order and each once, so that
/// two lists that allow the same are equal. What a browser would have to fold, decode or guess at is not allowed.
/// </summary>
internal sealed class HostList : IReadOnlyList<string>, IEquatable<HostList> {
    internal const string Mailto = "mailto:";
    private static readonly SearchValues<char> s_scheme = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+-.");
    private static readonly SearchValues<char> s_name = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_.");
    private static readonly SearchValues<char> s_digits = SearchValues.Create("0123456789");

    private readonly string[] _entries;
    /// <summary>Another list that must allow a URL as well: the drawing's profile and the writer's.</summary>
    private readonly HostList? _and;

    private HostList(string[] entries, HostList? and = null) {
        (_entries, _and) = (entries, and);
    }

    /// <exception cref="ArgumentException">An entry is no host.</exception>
    internal static HostList Of(IReadOnlyList<string> hosts) {
        var entries = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string host in hosts) {
            if (!IsEntry(host)) {
                throw new ArgumentException($"{(host is null ? "null" : $"'{host}'")} is no host that a security profile can allow. Write a name such as 'contoso.com', '*.contoso.com' for "
                    + "its sub-domains, or 'mailto:', without 'https://', a port or a path, and a name with other letters than a-z in its 'xn--' form.");
            }

            entries.Add(host.ToLowerInvariant());
        }
        return new([.. entries]);
    }

    /// <summary>What both lists allow; null allows everything.</summary>
    internal static HostList? Both(HostList? one, HostList? other) =>
        one is null ? other : other is null || one.Equals(other) ? one : new(one._entries, one._and is null ? other : Both(one._and, other));

    private static bool IsEntry(string? entry) {
        if (string.Equals(entry, Mailto, StringComparison.OrdinalIgnoreCase))
            return true;
        ReadOnlySpan<char> name = entry;
        bool below = name.StartsWith("*.", StringComparison.Ordinal);
        if (below)
            name = name[2..];
        if (!IsName(name))
            return false;
        // The URL standard reads a name whose last part is a number as an address, which it may write in other ways.
        ReadOnlySpan<char> last = name[(name.LastIndexOf('.') + 1)..];
        if (last.ContainsAnyExcept(s_digits) && !last.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return true;
        return !below && System.Net.IPAddress.TryParse(name, out System.Net.IPAddress? address) && name.SequenceEqual(address.ToString());
    }

    /// <summary>ASCII letters, digits, <c>-</c> and <c>_</c>, in parts that are not empty.</summary>
    private static bool IsName(ReadOnlySpan<char> name) =>
        name.Length is > 0 and <= 253 && name[0] != '.' && name[^1] != '.' && !name.ContainsAnyExcept(s_name) && name.IndexOf("..", StringComparison.Ordinal) < 0;

    /// <summary>Whether <paramref name="url"/> is relative, or a web address or a mail address that the list has.</summary>
    internal bool Allows(ReadOnlySpan<char> url) {
        url = url.Trim();
        if (url.Length > 1 && url[0] is '/' or '\\' && url[1] is '/' or '\\')
            return false;
        int colon = url.IndexOf(':');
        if (colon < 1 || !char.IsAsciiLetter(url[0]) || url[..colon].ContainsAnyExcept(s_scheme))
            return true;
        ReadOnlySpan<char> scheme = url[..colon], rest = url[(colon + 1)..];
        if (scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase))
            return Has(Mailto);
        // "https:host" and "https:/host" name a host for some readers and a path for others.
        if ((!scheme.Equals("http", StringComparison.OrdinalIgnoreCase) && !scheme.Equals("https", StringComparison.OrdinalIgnoreCase)) || !rest.StartsWith("//", StringComparison.Ordinal))
            return false;
        rest = rest[2..];
        // A "\" ends the host for a browser and not for other readers: it stays in, and IsName refuses it, as it does "@", "%" and "[".
        int end = rest.IndexOfAny('/', '?', '#');
        ReadOnlySpan<char> host = end < 0 ? rest : rest[..end];
        int port = host.IndexOf(':');
        if (port >= 0) {
            if (host[(port + 1)..].ContainsAnyExcept(s_digits))
                return false;
            host = host[..port];
        }
        if (host is [.. var absolute, '.'])
            host = absolute;
        return IsName(host) && Has(host);
    }

    private bool Has(ReadOnlySpan<char> host) {
        foreach (string entry in _entries) {
            // "*.contoso.com" is the names that end in ".contoso.com".
            bool found = entry[0] == '*' ? host.Length >= entry.Length && host.EndsWith(entry.AsSpan(1), StringComparison.OrdinalIgnoreCase)
                : host.Equals(entry, StringComparison.OrdinalIgnoreCase);
            if (found)
                return _and is null || _and.Has(host);
        }
        return false;
    }

    public int Count => _entries.Length;
    public string this[int index] => _entries[index];
    public IEnumerator<string> GetEnumerator() {
        foreach (string entry in _entries)
            yield return entry;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(HostList? other) => other is not null && _entries.AsSpan().SequenceEqual(other._entries) && Equals(_and, other._and);
    public override bool Equals(object? obj) => Equals(obj as HostList);
    public override int GetHashCode() {
        var hash = new HashCode();
        foreach (string entry in _entries)
            hash.Add(entry, StringComparer.Ordinal);
        return hash.ToHashCode();
    }

    public override string ToString() => $"[{string.Join(", ", _entries)}]";
}
