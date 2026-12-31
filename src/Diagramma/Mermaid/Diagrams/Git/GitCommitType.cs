namespace Diagramma.Mermaid;

/// <summary>The <c>type:</c> of a commit, merge or cherry-pick: how it is drawn.</summary>
public enum GitCommitType : byte {
    /// <summary>A plain dot: <c>NORMAL</c>.</summary>
    Normal,
    /// <summary>A crossed dot, for a commit that takes another one back: <c>REVERSE</c>.</summary>
    Reverse,
    /// <summary>A square, to stand out: <c>HIGHLIGHT</c>.</summary>
    Highlight,
}
