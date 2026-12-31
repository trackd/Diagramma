using System.Collections;

namespace Diagramma.Layout;

/// <summary>The types of <see cref="SecurityProfile.AllowedTypes"/>: a copy of what the host gave, each once and in the order of the enum, so that two lists with the same types are equal.</summary>
internal sealed class TypeList : IReadOnlyList<DiagramType>, IEquatable<TypeList> {
    private readonly DiagramType[] _types;
    /// <summary>A bit for each type.</summary>
    private readonly ulong _set;

    private TypeList(DiagramType[] types, ulong set) {
        (_types, _set) = (types, set);
    }

    /// <exception cref="ArgumentException">An entry is no diagram type.</exception>
    internal static TypeList Of(IReadOnlyList<DiagramType> types) {
        ulong set = 0;
        foreach (DiagramType type in types)
            set |= Enum.IsDefined(type) ? 1UL << (int)type : throw new ArgumentException($"{(int)type} is no diagram type.");
        return new(Array.FindAll(Enum.GetValues<DiagramType>(), type => (set & (1UL << (int)type)) != 0), set);
    }

    internal bool Has(DiagramType type) => (_set & (1UL << (int)type)) != 0;

    public int Count => _types.Length;
    public DiagramType this[int index] => _types[index];
    public IEnumerator<DiagramType> GetEnumerator() {
        foreach (DiagramType entry in _types)
            yield return entry;
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(TypeList? other) => other is not null && _set == other._set;
    public override bool Equals(object? obj) => Equals(obj as TypeList);
    public override int GetHashCode() => _set.GetHashCode();

    public override string ToString() => $"[{string.Join(", ", _types)}]";
}
