using System.Collections;
using System.Globalization;
using Diagramma.Mermaid;

namespace Diagramma.PowerShell.Sources;

/// <summary>What is in objects, as a tree: a property with its value, and below it what a value holds.</summary>
/// <param name="reader">Says which properties count.</param>
/// <param name="depth">How many levels below an object to show.</param>
/// <param name="say">Tells of a property that could not be read.</param>
/// <param name="stop">Stops the work.</param>
internal sealed class ValueTree(ObjectReader reader, int depth, Action<string> say, CancellationToken stop) {
    private const int MostNodes = 5000, MostEntries = 100, LongestText = 100;

    private sealed record Node(string Text) {
        internal List<Node> Children { get; } = [];
    }

    private readonly List<Node> _top = [];
    private readonly HashSet<object> _around = new(ReferenceEqualityComparer.Instance);
    private int _count;

    /// <summary>How many properties and entries did not fit into the drawing.</summary>
    internal int LeftOut { get; private set; }

    internal void Fill(IReadOnlyList<PSObject> items) {
        for (int i = 0; i < items.Count; i++) {
            PSObject item = items[i];
            if (IsPlain(item)) {
                Add(_top, Line(item));
                continue;
            }
            (string? name, string? from) = NameOf(item);
            name ??= ObjectReader.NameOf(item);
            // One object without a name is the whole tree.
            Node? node = name is null && items.Count == 1 ? null : Add(_top, name ?? Place(i));
            Below(node?.Children ?? _top, item, from, 0);
        }
    }

    /// <summary>The text of a mindmap's middle, if one object is there and has a name.</summary>
    internal string? TakeRoot() {
        if (_top is not [{ Children.Count: > 0 } only])
            return null;
        _top.Clear();
        _top.AddRange(only.Children);
        return only.Text;
    }

    private Node? Add(List<Node> into, string text) {
        if (_count == MostNodes) {
            LeftOut++;
            return null;
        }
        _count++;
        var node = new Node(text.Length == 0 ? "\"\"" : text);
        into.Add(node);
        return node;
    }

    private static bool IsPlain(PSObject item) => item.BaseObject is not PSCustomObject && ObjectReader.IsPlain(item.BaseObject);

    private static string Place(int index) => string.Create(CultureInfo.InvariantCulture, $"[{index}]");

    /// <summary>What an object calls itself, and the property that says it.</summary>
    private static (string? Name, string? Property) NameOf(PSObject item) {
        foreach (string wanted in (string[])["Name", "DisplayName", "Title", "Id"]) {
            if (item.BaseObject is IDictionary table) {
                foreach (DictionaryEntry entry in table) {
                    if (wanted.Equals(entry.Key.ToString(), StringComparison.OrdinalIgnoreCase) && entry.Value is not null && ObjectReader.IsPlain(entry.Value))
                        return (wanted == "Id" ? $"{entry.Key}: {Line(entry.Value)}" : Line(entry.Value), wanted);
                }
            }
            else if (item.Properties[wanted] is { } property && new ObjectMember(wanted, property, null).Read(out _) is { } value && ObjectReader.IsPlain(value) && Line(value) is { Length: > 0 } text) {
                return (wanted == "Id" ? $"{property.Name}: {text}" : text, wanted);
            }
        }
        return (null, null);
    }

    private static string Line(object? value) {
        string text = (value is null ? null : Records.Unwrap(value)) switch {
            null => "null",
            // The day before the month or after it: nobody can tell from 02/01/2026.
            DateTime { TimeOfDay.Ticks: 0 } day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTime time => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            DateTimeOffset time => time.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
            var other => Selector.ToText(other) ?? "",
        };
        // One line, and not a whole file.
        text = string.Join(' ', text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));
        if (text.Length <= LongestText)
            return text;
        int end = char.IsHighSurrogate(text[LongestText - 1]) ? LongestText - 1 : LongestText;
        return string.Concat(text.AsSpan(0, end), "…");
    }

    /// <summary>An object's properties, without the one that is its name already.</summary>
    private void Below(List<Node> into, PSObject item, string? said, int level) {
        stop.ThrowIfCancellationRequested();
        object self = item.BaseObject is PSCustomObject ? item : item.BaseObject;
        _around.Add(self);
        foreach (ObjectMember member in reader.Members(item)) {
            if (member.Name.Equals(said, StringComparison.OrdinalIgnoreCase))
                continue;
            if (level >= depth) {
                // Something is here, which is not nothing.
                if (level > 0)
                    Add(into, "(deeper)");
                break;
            }
            object? value = member.Read(out Exception? problem);
            if (problem is not null) {
                say($"The property {Names.Clean(member.Name)} could not be read: {Names.Clean(problem.Message)}");
                Add(into, $"{member.Name}: (error)");
            }
            else {
                Value(into, member.Name, value, level + 1);
            }
        }
        _around.Remove(self);
    }

    /// <param name="into">Where to add it.</param>
    /// <param name="name">The property.</param>
    /// <param name="value">What it holds.</param>
    /// <param name="level">How many levels below the object this is.</param>
    private void Value(List<Node> into, string name, object? value, int level) {
        if (value is null || (ObjectReader.IsPlain(value) && Records.Unwrap(value) is not PSObject)) {
            string text = Line(value);
            Add(into, text.Length == 0 ? $"{name}: \"\"" : $"{name}: {text}");
            return;
        }
        var item = PSObject.AsPSObject(value);
        object self = item.BaseObject is PSCustomObject ? item : item.BaseObject;
        if (_around.Contains(self)) {
            Add(into, $"{name}: (circle)");
            return;
        }
        if (item.BaseObject is IEnumerable list and not IDictionary && (ObjectReader.IsList(list) || IsSequence(list))) {
            Entries(into, name, list, level);
            return;
        }
        // An object of .NET inside another is a value of it, as PowerShell's tables show it.
        if ((item.BaseObject is not (IDictionary or PSCustomObject) && ObjectReader.IsFramework(ObjectReader.FullNameOf(item))) || (ObjectReader.IsDeserialized(item) && ObjectReader.IsFramework(ObjectReader.FullNameOf(item)))) {
            Add(into, $"{name}: {Line(item)}");
            return;
        }
        if (Add(into, name) is { } node)
            Below(node.Children, item, null, level);
    }

    private static bool IsSequence(object value) => Array.Exists(value.GetType().GetInterfaces(), type => type.IsConstructedGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>));

    private void Entries(List<Node> into, string name, IEnumerable list, int level) {
        if (list is ICollection { Count: 0 }) {
            Add(into, $"{name}: (empty)");
            return;
        }
        if (Add(into, name) is not { } node)
            return;
        _around.Add(list);
        int i = 0;
        foreach (object? entry in list) {
            if (level >= depth) {
                Add(node.Children, "(deeper)");
                break;
            }
            if (i == MostEntries) {
                Add(node.Children, list is ICollection all ? string.Create(CultureInfo.InvariantCulture, $"({all.Count - i} more)") : "(more)");
                break;
            }
            PSObject? item = entry is null ? null : PSObject.AsPSObject(entry);
            if (item is null || IsPlain(item)) {
                Add(node.Children, Line(entry));
            }
            else if (_around.Contains(item.BaseObject is PSCustomObject ? item : item.BaseObject)) {
                Add(node.Children, $"{Place(i)}: (circle)");
            }
            else if (item.BaseObject is not IDictionary && ObjectReader.IsFramework(ObjectReader.FullNameOf(item))) {
                Add(node.Children, Line(item));
            }
            else if (ObjectReader.IsList(item.BaseObject)) {
                Entries(node.Children, Place(i), (IEnumerable)item.BaseObject, level + 1);
            }
            else {
                (string? called, string? from) = NameOf(item);
                if (Add(node.Children, called ?? Place(i)) is { } child)
                    Below(child.Children, item, from, level + 1);
            }
            i++;
        }
        _around.Remove(list);
    }

    internal void Draw(TreeViewBuilder builder) => Draw(builder, static (into, node) => into.InEntry(node.Text));

    internal void Draw(MindmapBuilder builder) => Draw(builder, static (into, node) => into.InTopic(node.Text));

    private void Draw<T>(T root, Func<T, Node, T> open) {
        var pending = new Stack<(T Into, Node Node)>();
        for (int i = _top.Count - 1; i >= 0; i--)
            pending.Push((root, _top[i]));
        while (pending.TryPop(out (T Into, Node Node) next)) {
            T into = open(next.Into, next.Node);
            for (int i = next.Node.Children.Count - 1; i >= 0; i--)
                pending.Push((into, next.Node.Children[i]));
        }
    }
}
