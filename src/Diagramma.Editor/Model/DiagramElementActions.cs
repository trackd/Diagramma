namespace Diagramma.Editor;

/// <summary>What edits an element of a diagram takes, for those types whose elements are the statements of their source.</summary>
[Flags]
public enum DiagramElementActions {
    /// <summary>None: it can be selected.</summary>
    None = 0,
    /// <summary><see cref="DiagramEdit.Rename"/>: it has a text, a name or a value of its own.</summary>
    Rename = 1,
    /// <summary><see cref="DiagramEdit.Delete"/>, with what is in it.</summary>
    Delete = 2,
    /// <summary><see cref="DiagramEdit.AddAfter"/>.</summary>
    AddAfter = 4,
    /// <summary><see cref="DiagramEdit.MoveUp"/>: there is one before it that it can change places with.</summary>
    MoveUp = 8,
    /// <summary><see cref="DiagramEdit.MoveDown"/>: there is one behind it that it can change places with.</summary>
    MoveDown = 16,
    /// <summary><see cref="DiagramEdit.Connect"/>: a link can start and end at it.</summary>
    Connect = 32,
    /// <summary><see cref="DiagramEdit.Add"/> with its id as the group: something can stand in it.</summary>
    AddInside = 64,
    /// <summary><see cref="DiagramEdit.MoveInto"/>: it can go to another place that is there, one of the <see cref="DiagramElement.Homes"/>.</summary>
    MoveInto = 128,
    /// <summary><see cref="DiagramEdit.ChangeKind"/>: it can become another of the <see cref="DiagramElement.Forms"/>.</summary>
    ChangeKind = 256,
}
