namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>A logical segment under a resolved parent; source slices replace allocated joined path strings.</summary>
internal readonly record struct ClassNamespaceKey(int Parent, SourceSpan Name, bool Literal);

internal sealed class ClassNamespaceComparer(MermaidDocument document) : IEqualityComparer<ClassNamespaceKey> {
    public bool Equals(ClassNamespaceKey left, ClassNamespaceKey right) => left.Parent == right.Parent
        && ClassNames.Equal(document.Text(left.Name), left.Literal, document.Text(right.Name), right.Literal);

    public int GetHashCode(ClassNamespaceKey key) {
        var hash = new HashCode();
        hash.Add(key.Parent);
        foreach (char value in document.Text(key.Name)) {
            if (key.Literal || !char.IsWhiteSpace(value))
                hash.Add(value);
        }

        return hash.ToHashCode();
    }
}
