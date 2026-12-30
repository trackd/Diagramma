using System.Collections.Frozen;
using System.Numerics;

namespace Diagramma.Mermaid.Generation;

/// <summary>What is known of one name. A default entry is an id that was made from another name.</summary>
internal struct NameEntry {
    internal string Name;

    /// <summary>What the source calls it; null where the key is only somebody else's id.</summary>
    internal string? Id;
    /// <summary>Of a participant, how often it is active at this point; of a container, its index.</summary>
    internal int Number;

    /// <summary>The last number that made another id from this one.</summary>
    internal int LastNumber;

    /// <summary>One more than the index of the next entry in the same bucket.</summary>
    internal int Next;
    internal NameState State;
}

[Flags]
internal enum NameState : byte { None = 0, Declared = 1, Mentioned = 2, Destroyed = 4 }

/// <summary>
/// The names of a diagram's elements. A name that is an identifier is its own id in the source; any other gets a readable one
/// (<c>Order API</c> becomes <c>Order_API</c>). A name may be used before its element is added.
/// </summary>
/// <remarks>A hash table of its own, because its compact copy is an array of entries and an id made for a name takes part in the same table.</remarks>
internal sealed class NameTable {
    private const int MaxDerived = 40;
    private const int Missing = 3; // how many unknown names a message lists

    /// <summary>Words that some Mermaid lexer reads as syntax where an identifier stands, in any case.</summary>
    private static readonly FrozenSet<string> s_reserved = FrozenSet.ToFrozenSet([
        "flowchart", "graph", "swimlane", "mermaid", "end", "subgraph", "style", "class", "classDef", "click", "direction", "linkStyle",
        "default", "interpolate", "href", "call", "_self", "_blank", "_parent", "_top", "accTitle", "accDescr", "actor", "participant", "note",
        "loop", "rect", "alt", "opt", "par", "par_over", "critical", "break", "box", "create", "destroy", "autonumber", "activate", "deactivate",
        "else", "and", "option", "sequenceDiagram", "over", "off", "title",
    ], StringComparer.OrdinalIgnoreCase);
    private static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> s_reservedSpans = s_reserved.GetAlternateLookup<ReadOnlySpan<char>>();

    private NameEntry[] _entries = [];
    private int[] _buckets = []; // one more than the index of a bucket's first entry
    private int _mask = -1;
    private int _count, _undeclared;

    /// <summary>The diagram type the names are for.</summary>
    internal SourceSyntax Syntax { get; set; } = SourceSyntax.Plain;

    internal int Capacity => _entries.Length;

    internal void Clear() {
        Array.Clear(_entries, 0, _count);
        Array.Clear(_buckets);
        _count = _undeclared = 0;
    }

    /// <summary>The entries alone. All names must be declared.</summary>
    internal NameEntry[] Copy() => _entries.AsSpan(0, _count).ToArray();

    /// <summary>Fills an empty table with the entries of another.</summary>
    internal void Load(NameEntry[] entries) {
        EnsureRoomFor(entries.Length);
        entries.CopyTo(_entries, 0);
        _count = entries.Length;
        for (int index = 0; index < _count; index++)
            Link(index);
    }

    /// <summary>Adds a name that nothing refers to; false if it is there already.</summary>
    internal bool TryAdd(string name) {
        if (IndexOf(name) >= 0)
            return false;
        Add(name);
        return true;
    }

    /// <summary>The number of a name; zero for one that is not there or has none.</summary>
    internal int NumberOf(string name) {
        ArgumentNullException.ThrowIfNull(name);
        return IndexOf(name) is var index and >= 0 ? _entries[index].Number : 0;
    }

    internal void EnsureRoomFor(int names) {
        if (_count + (long)names > _mask + 1)
            Grow(checked(_count + names));
    }

    /// <summary>The entry of a name that something refers to. The reference is valid until the next call.</summary>
    internal ref NameEntry Use(string name) => ref Find(name);

    /// <summary>The entry of a name whose element is being added.</summary>
    internal ref NameEntry Declare(string name) {
        ref NameEntry entry = ref Find(name);
        if ((entry.State & NameState.Declared) != 0)
            throw new ArgumentException($"The diagram already has '{ControlText.Visible(name)}'. Names must differ but labels need not: give this one a name of its own and '{ControlText.Visible(name)}' as its label.", nameof(name));
        entry.State |= NameState.Declared;
        _undeclared--;
        return ref entry;
    }

    /// <summary>Whether an element with this name was added.</summary>
    internal bool IsDeclared(string name) => IndexOf(name) is >= 0 and var index && (_entries[index].State & NameState.Declared) != 0;

    internal void ThrowIfUndeclared(string how) {
        if (_undeclared == 0)
            return;
        var message = new StringBuilder();
        int listed = 0;
        for (int index = 0; index < _count && listed < Missing; index++) {
            ref NameEntry entry = ref _entries[index];
            if (entry.Id is null || (entry.State & NameState.Declared) != 0)
                continue;
            message.Append(listed++ > 0 ? ", '" : "'").Append(entry.Name).Append('\'');
            if (Closest(entry.Name) is { } closest)
                message.Append(" (did you mean '").Append(closest).Append("'?)");
        }
        message.Append(_undeclared > Missing ? " and others are" : _undeclared > 1 ? " are" : " is").Append(" used but never added. Add ").Append(_undeclared > 1 ? "them " : "it ").Append(how);
        throw new InvalidOperationException(message.ToString());
    }

    /// <summary>The added name that <paramref name="name"/> is most likely a misspelling of.</summary>
    internal string? Closest(string name) {
        string? closest = null;
        int least = 2 + name.Length / 4; // one more than the mistakes allowed
        foreach (ref readonly NameEntry entry in _entries.AsSpan(0, _count)) {
            if (entry.Id is null || (entry.State & NameState.Declared) == 0 || Math.Abs(entry.Name.Length - name.Length) >= least)
                continue;
            int mistakes = Mistakes(name, entry.Name);
            if (mistakes < least)
                (closest, least) = (entry.Name, mistakes);
        }
        return closest;
    }

    /// <summary>The name in <paramref name="known"/> that <paramref name="name"/> is most likely a misspelling of.</summary>
    internal static string? Closest(string name, IEnumerable<string> known) {
        string? closest = null;
        int least = 2 + name.Length / 4;
        foreach (string other in known) {
            if (Math.Abs(other.Length - name.Length) < least && Mistakes(name, other) is var mistakes && mistakes < least)
                (closest, least) = (other, mistakes);
        }
        return closest;
    }

    /// <summary>How many letters must be typed differently, left out, added or swapped with the next, in any case of the letters.</summary>
    private static int Mistakes(string left, string right) {
        const int MaxLength = 63;
        if (left.Length > MaxLength || right.Length > MaxLength)
            return int.MaxValue;
        if (left.Length == 1 || right.Length == 1) // any other letter would be one mistake away
            return left.Equals(right, StringComparison.OrdinalIgnoreCase) ? 0 : int.MaxValue;
        Span<int> beforeLast = stackalloc int[MaxLength + 1], last = stackalloc int[MaxLength + 1], row = stackalloc int[MaxLength + 1];
        for (int column = 0; column <= right.Length; column++)
            last[column] = column;
        for (int line = 1; line <= left.Length; line++) {
            row[0] = line;
            for (int column = 1; column <= right.Length; column++) {
                char a = char.ToUpperInvariant(left[line - 1]), b = char.ToUpperInvariant(right[column - 1]);
                int least = Math.Min(Math.Min(last[column], row[column - 1]) + 1, last[column - 1] + (a == b ? 0 : 1));
                if (line > 1 && column > 1 && a == char.ToUpperInvariant(right[column - 2]) && b == char.ToUpperInvariant(left[line - 2]))
                    least = Math.Min(least, beforeLast[column - 2] + 1);
                row[column] = least;
            }
            Span<int> free = beforeLast;
            beforeLast = last;
            last = row;
            row = free;
        }
        return last[right.Length];
    }

    private ref NameEntry Find(string name) {
        ArgumentNullException.ThrowIfNull(name);
        int index = IndexOf(name);
        if (index >= 0 && _entries[index].Id is not null)
            return ref _entries[index];
        _undeclared++;
        if (index < 0) {
            index = Add(name);
            if (!Syntax.NamesAreIds || (IsIdentifier(name) && !s_reserved.Contains(name) && !Syntax.IsWord(name) && !Syntax.StartsWithWord(name))) {
                _entries[index].Id = name;
                return ref _entries[index];
            }
        }
        string id = Derive(name); // adds an entry, which may move the others
        _entries[index].Id = id;
        return ref _entries[index];
    }

    private int IndexOf(ReadOnlySpan<char> name) {
        if (_count == 0)
            return -1;
        int steps = 0;
        for (int next = _buckets[string.GetHashCode(name) & _mask]; next != 0; next = _entries[next - 1].Next) {
            if (name.SequenceEqual(_entries[next - 1].Name))
                return next - 1;
            if (++steps > _count)
                throw new InvalidOperationException("The builder was used by two threads at once.");
        }
        return -1;
    }

    private int Add(string name) {
        if (_count > _mask)
            Grow(_count + 1);
        int index = _count++;
        _entries[index].Name = name;
        Link(index);
        return index;
    }

    private void Link(int index) {
        ref int bucket = ref _buckets[_entries[index].Name.GetHashCode() & _mask];
        _entries[index].Next = bucket;
        bucket = index + 1;
    }

    private void Grow(int least) {
        int size = (int)Math.Max(16, BitOperations.RoundUpToPowerOf2((uint)least));
        NameEntry[] entries = new NameEntry[size];
        Array.Copy(_entries, entries, _count);
        int[] buckets = new int[size];
        (_entries, _buckets, _mask) = (entries, buckets, size - 1);
        for (int index = 0; index < _count; index++)
            Link(index);
    }

    private static bool IsIdentifier(string name) {
        if (name.Length is 0 or > MaxDerived || char.IsAsciiDigit(name[0]))
            return false;
        foreach (char value in name) {
            if (!char.IsAsciiLetterOrDigit(value) && value != '_')
                return false;
        }
        return true;
    }

    /// <summary>Makes an identifier from <paramref name="name"/> that is nobody's name or id, and keeps it from being taken.</summary>
    private string Derive(string name) {
        Span<char> buffer = stackalloc char[MaxDerived + 16];
        int length = 0;
        bool gap = false;
        foreach (char value in name) {
            if (length >= MaxDerived)
                break;
            if (!char.IsAsciiLetterOrDigit(value) && value != '_') {
                gap = length > 0;
                continue;
            }
            if (gap || (length == 0 && char.IsAsciiDigit(value)))
                buffer[length++] = gap ? '_' : 'n';
            gap = false;
            buffer[length++] = value;
        }
        if (length == 0)
            buffer[length++] = 'n';
        if (Syntax.StartsWithWord(buffer[..length])) {
            buffer[..length].CopyTo(buffer[2..]);
            "n_".CopyTo(buffer);
            length += 2;
        }
        if (s_reservedSpans.Contains(buffer[..length]) || Syntax.IsWord(buffer[..length]))
            buffer[length++] = '_';

        int end = length;
        int taken = IndexOf(buffer[..length]);
        if (taken >= 0) {
            // Going on from the last number keeps many names that shorten to one id, such as "漢" and "字", linear.
            int number = Math.Max(1, _entries[taken].LastNumber);
            buffer[length] = '_';
            do {
                _ = (++number).TryFormat(buffer[(length + 1)..], out int digits, provider: CultureInfo.InvariantCulture);
                end = length + 1 + digits;
            } while (IndexOf(buffer[..end]) >= 0);
            _entries[taken].LastNumber = number;
        }
        string id = new(buffer[..end]);
        Add(id);
        return id;
    }
}
