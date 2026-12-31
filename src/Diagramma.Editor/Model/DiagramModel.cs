using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Editor;

/// <summary>
/// What an editor shows and changes of a source: its elements, groups and links, each with its place in the text. It is a snapshot:
/// after an edit, read the new source.
/// </summary>
public sealed class DiagramModel {
    internal DiagramModel(string error) {
        (Elements, Groups, Links, ElementKinds, LinkKinds, Error) = ([], [], [], [], [], error);
    }

    private DiagramModel(SourceModel source) {
        Type = source.Type.Length > 0 ? source.Document.Type : null;
        IsEditable = source.Editable;
        HasLinks = source.HasLinks;
        Direction = source.Direction switch {
            "TB" => DiagramDirection.TopToBottom,
            "BT" => DiagramDirection.BottomToTop,
            "LR" => DiagramDirection.LeftToRight,
            "RL" => DiagramDirection.RightToLeft,
            _ => null,
        };
        var config = new ConfigEdit(source.Document);
        (Theme, Look, LayoutEngine) = (Written("theme"), Written("look"), Written("layout"));
        Elements = Copy(source.Elements, source.Document.Source);
        Groups = Copy(source.Groups, source.Document.Source);
        var links = new DiagramLink[source.Links.Count];
        for (int i = 0; i < links.Length; i++)
            links[i] = new DiagramLink(source.Links[i]);
        Links = Array.AsReadOnly(links);
        (DiagramKind[] elementKinds, DiagramKind[] linkKinds) = source.HasLinks ? Kinds.Of(source.Type) : (source.Offers.Kinds, source.Offers.LinkKinds);
        (ElementKinds, LinkKinds) = (Array.AsReadOnly(elementKinds), Array.AsReadOnly(linkKinds));

        string? Written(string key) {
            return config.Read(key) is { Length: > 0 } value ? value : null;
        }
    }

    /// <summary>Why nothing was read, for a source that is too long; null when it was read. The mistakes in a source are in its diagnostics.</summary>
    public string? Error { get; }

    /// <summary>The type of the diagram, or null when the source has none.</summary>
    public DiagramType? Type { get; }

    /// <summary>Whether edits can change its elements. If not, <see cref="DiagramEdit.SetSetting"/> is the one edit there is.</summary>
    public bool IsEditable { get; }

    /// <summary>
    /// Whether it has elements that can be linked, grouped and coloured: flowcharts, swimlanes, sequence, class, state and entity
    /// relationship diagrams. In any other type the elements are the statements that show something, a slice, a task or a node of a
    /// tree; <see cref="DiagramElement.Group"/> is the one it is in, and <see cref="DiagramElement.Actions"/> says what it takes. Some of
    /// those have links too: they have <see cref="LinkKinds"/>.
    /// </summary>
    public bool HasLinks { get; }

    /// <summary>Where the diagram flows; null for a type without a direction and for one that is not editable.</summary>
    public DiagramDirection? Direction { get; }

    /// <summary>The theme the source asks for in its front matter or a directive; null when it asks for none.</summary>
    public string? Theme { get; }

    /// <summary>The look the source asks for, such as <c>handDrawn</c>; null when it asks for none.</summary>
    public string? Look { get; }

    /// <summary>The <c>layout</c> the source asks for, such as <c>elk</c>; null when it asks for none.</summary>
    public string? LayoutEngine { get; }

    /// <summary>The elements, without the groups, in the order of the source.</summary>
    public IReadOnlyList<DiagramElement> Elements { get; }

    /// <summary>The groups: subgraphs, boxes, namespaces and states with states in them.</summary>
    public IReadOnlyList<DiagramElement> Groups { get; }

    /// <summary>The links, in the order of the source.</summary>
    public IReadOnlyList<DiagramLink> Links { get; }

    /// <summary>The kinds an element of this type can have, or for a type without <see cref="HasLinks"/> what can be added to it.</summary>
    public IReadOnlyList<DiagramKind> ElementKinds { get; }

    /// <summary>The kinds a link of this type can have; none when its elements cannot be linked.</summary>
    public IReadOnlyList<DiagramKind> LinkKinds { get; }

    /// <summary>The model of a document that is parsed already. It does not keep the document.</summary>
    /// <param name="document">The document, which is not disposed.</param>
    public static DiagramModel From(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        return new DiagramModel(new SourceModel(document));
    }

    /// <summary>The first element with this id, or else the first group, or null.</summary>
    /// <param name="id">A <see cref="DiagramElement.Id"/>.</param>
    public DiagramElement? FindElement(string id) => Named(Elements, id) ?? Named(Groups, id);

    /// <summary>The element whose name or label is at a place in the source, or else the innermost group around it, or null.</summary>
    /// <param name="offset">A UTF-16 offset; the place right behind the last character counts.</param>
    public DiagramElement? FindElementAt(int offset) => Around(Elements, offset) ?? Around(Groups, offset);

    /// <summary>The first link that is written at a place in the source, or null.</summary>
    /// <param name="offset">A UTF-16 offset; the place right behind the last character counts.</param>
    public DiagramLink? FindLinkAt(int offset) {
        DiagramLink? found = null;
        foreach (DiagramLink link in Links) {
            if (Holds(link.Span, offset) && (found is null || link.Span.Length < found.Span.Length))
                found = link;
        }
        return found;
    }

    /// <summary>The element or group that a part of the drawing shows, or null. With <see cref="PixelScene.HitTest"/> it tells what is at a point.</summary>
    /// <param name="scene">The drawing of the same source.</param>
    /// <param name="part">An index of <see cref="PixelScene.Parts"/>, or -1 for none.</param>
    public DiagramElement? FindElement(PixelScene scene, int part) {
        if (Part(scene, part) is not { Kind: not ScenePartKind.Edge } drawn)
            return null;
        if (drawn.Id.Length > 0)
            return FindElement(drawn.Id);
        // A start or an end of a state diagram has no id in the drawing.
        foreach (DiagramElement element in Elements) {
            if (element.Span == drawn.SourceSpan)
                return element;
        }
        return null;
    }

    /// <summary>The link that a part of the drawing shows, or null.</summary>
    /// <param name="scene">The drawing of the same source.</param>
    /// <param name="part">An index of <see cref="PixelScene.Parts"/>, or -1 for none.</param>
    public DiagramLink? FindLink(PixelScene scene, int part) {
        if (Part(scene, part) is not { Kind: ScenePartKind.Edge, SourceSpan: { } span })
            return null;
        // Links that share a statement are drawn in the order they are written.
        int before = 0;
        for (int i = 0; i < part; i++)
            before += scene.Parts[i] is { Kind: ScenePartKind.Edge } other && other.SourceSpan == span ? 1 : 0;
        DiagramLink? last = null;
        foreach (DiagramLink link in Links) {
            if (link.Span == span || (link.Span.Start == span.Start && !HasExact(span))) {
                last = link;
                if (before-- == 0)
                    break;
            }
        }
        return last;
    }

    private bool HasExact(SourceSpan span) {
        foreach (DiagramLink link in Links) {
            if (link.Span == span)
                return true;
        }
        return false;
    }

    private static ScenePart? Part(PixelScene scene, int part) {
        ArgumentNullException.ThrowIfNull(scene);
        return (uint)part < (uint)scene.Parts.Count ? scene.Parts[part] : null;
    }

    private static DiagramElement? Named(IReadOnlyList<DiagramElement> elements, string id) {
        foreach (DiagramElement element in elements) {
            if (element.Id == id)
                return element;
        }
        return null;
    }

    private static DiagramElement? Around(IReadOnlyList<DiagramElement> elements, int offset) {
        DiagramElement? found = null;
        foreach (DiagramElement element in elements) {
            if ((Holds(element.Span, offset) || Holds(element.LabelSpan, offset)) && (found is null || element.Span.Length < found.Span.Length))
                found = element;
        }
        return found;
    }

    private static bool Holds(SourceSpan span, int offset) => !span.IsEmpty && offset >= span.Start && offset <= span.End;

    private static System.Collections.ObjectModel.ReadOnlyCollection<DiagramElement> Copy(List<Element> elements, string source) {
        var copies = new DiagramElement[elements.Count];
        for (int i = 0; i < copies.Length; i++)
            copies[i] = new DiagramElement(elements[i], source);
        return Array.AsReadOnly(copies);
    }
}
