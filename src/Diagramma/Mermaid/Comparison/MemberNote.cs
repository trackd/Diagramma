namespace Diagramma.Mermaid.Comparison;

/// <summary>What stands behind a member of a class or a field of an entity in a comparison, in brackets, since a sign before it is its visibility.</summary>
/// <param name="Text">The words, after a space.</param>
/// <param name="Mark">What happened to it, as <see cref="Of"/> has it.</param>
internal readonly record struct MemberNote(string Text, LabelDecoration Mark) {
    /// <summary>
    /// The bits of a decoration that no text style uses. The layout carries them to the drawn text, and <see cref="Rendering.PixelScene.MarkChanges"/>
    /// makes them its colour, so nothing else sees them.
    /// </summary>
    internal const LabelDecoration Added = (LabelDecoration)1024, Removed = (LabelDecoration)2048, Changed = Added | Removed, Operation = (LabelDecoration)4096;
    /// <summary>All of them.</summary>
    internal const LabelDecoration Bits = Changed | Operation;

    internal static LabelDecoration Of(DiagramChangeKind kind) => kind switch {
        DiagramChangeKind.Added => Added,
        DiagramChangeKind.Removed => Removed,
        _ => Changed,
    };

    internal static DiagramChangeKind? KindOf(LabelDecoration decoration) => (decoration & Changed) switch {
        Added => DiagramChangeKind.Added,
        Removed => DiagramChangeKind.Removed,
        Changed => DiagramChangeKind.Changed,
        _ => null,
    };
}
