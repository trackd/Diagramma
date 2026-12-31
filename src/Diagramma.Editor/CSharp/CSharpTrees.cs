using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Ishikawa;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Treemap;
using Diagramma.Mermaid.Diagrams.TreeView;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A tree as C#: every node is a call, and what stands in it a lambda.</summary>
internal abstract class CSharpTree(SourceModel model, CSharpCode code, SyntaxKind kind) : CSharpDiagram(model, code) {
    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() => Children(Model.Diagram, 0);

    /// <summary>Writes what stands in a node, after the first <paramref name="skipped"/> nodes of it.</summary>
    protected void Children(SyntaxNode parent, int skipped = 0) {
        foreach (SyntaxNode child in parent.Children()) {
            if (child.Kind != kind) {
                if (parent == Model.Diagram)
                    TryShared(child);
            }
            else if (skipped-- <= 0) {
                Comments(child.Span.Start);
                Node(child);
            }
        }
    }

    protected bool HasChildren(SyntaxNode parent) {
        foreach (SyntaxNode child in parent.Children()) {
            if (child.Kind == kind)
                return true;
        }
        return false;
    }

    protected abstract void Node(SyntaxNode node);
}

/// <summary>A mindmap as C#.</summary>
internal sealed class CSharpMindmap(SourceModel model, CSharpCode code) : CSharpTree(model, code, SyntaxKind.MindmapNode) {
    private SyntaxNode _root;

    protected override string Factory {
        get {
            var arguments = new List<string> { "\"\"" };
            if (!_root.IsDefault) {
                (string text, string shape, string icon) = Look(_root);
                arguments = [text, shape, icon];
            }
            return $"{CSharpNames.Mindmap}({string.Join(", ", arguments.FindAll(argument => argument.Length > 0))})";
        }
    }

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.MindmapNode) {
                _root = node;
                Comments(node.Span.Start);
                Children(node);
            }
            else {
                TryShared(node);
            }
        }
    }

    protected override void Node(SyntaxNode node) {
        (string text, string shape, string icon) = Look(node);
        if (HasChildren(node)) {
            Code.Open(CSharpNames.Topic, "topic", text, shape);
            Children(node);
            Code.Close(icon);
        }
        else if (shape.Length == 0 && icon.Length == 0 && text[0] == '"') {
            Code.Plain(CSharpNames.Topic, CSharpNames.Topics, Decode(node.As<MindmapNode>().Label));
        }
        else {
            Code.Call(CSharpNames.Topic, text, shape, icon);
        }
    }

    private (string Text, string Shape, string Icon) Look(SyntaxNode node) {
        MindmapNode topic = node.As<MindmapNode>();
        string icon = "";
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind == SyntaxKind.MindmapIcon)
                icon = Named(CSharpNames.IconArgument, Text(child.As<MindmapIcon>().Value.ToString()))!;
            else if (child.Kind == SyntaxKind.MindmapClass)
                Code.Lost($"The classes {child.As<MindmapClass>().Names} of a topic, which only a style sheet of the page gives a look.");
        }
        return (Label(topic.Label, topic.LabelForm, readsMarkdown: true), topic.Shape == MindmapNodeShape.Default ? "" : Of(topic.Shape), icon);
    }
}

/// <summary>A fishbone diagram as C#.</summary>
internal sealed class CSharpIshikawa(SourceModel model, CSharpCode code) : CSharpTree(model, code, SyntaxKind.IshikawaNode) {
    private string _effect = "\"\"";

    protected override string Factory => $"{CSharpNames.Ishikawa}({_effect})";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.IshikawaNode) {
                _effect = Text(Decode(node.As<IshikawaNode>().Text));
                Children(node);
            }
            else {
                TryShared(node);
            }
        }
    }

    protected override void Node(SyntaxNode node) {
        string text = Decode(node.As<IshikawaNode>().Text);
        if (!HasChildren(node)) {
            Code.Plain(CSharpNames.Cause, CSharpNames.Causes, text);
            return;
        }
        Code.Open(CSharpNames.Cause, "cause", Text(text));
        Children(node);
        Code.Close();
    }
}

/// <summary>A tree of folders and files as C#.</summary>
internal sealed class CSharpTreeView(SourceModel model, CSharpCode code) : CSharpTree(model, code, SyntaxKind.TreeViewNode) {
    protected override string Factory => $"{CSharpNames.TreeView}()";

    protected override void Node(SyntaxNode node) {
        TreeViewNode entry = node.As<TreeViewNode>();
        string name = Decode(entry.Name), description = Decode(entry.Description), highlight = "";
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind != SyntaxKind.StyleClassReference)
                continue;
            if (child.Text.SequenceEqual("highlight"))
                highlight = Named(CSharpNames.HighlightArgument, "true")!;
            else
                Code.Lost($"The class {child.Text} of {name}, which only a style sheet of the page gives a look.");
        }
        string about = description.Length == 0 ? "" : Text(description), icon = entry.Icon.IsEmpty ? "" : Named(CSharpNames.IconArgument, Text(entry.Icon.ToString()))!;
        if (entry.IsFolder || HasChildren(node)) {
            Code.Open(entry.IsFolder ? CSharpNames.Folder : CSharpNames.Entry, "folder", Text(name));
            Children(node);
            string rest = string.Join(", ", new List<string> { about, icon, highlight }.FindAll(argument => argument.Length > 0));
            Code.Close(rest);
        }
        else if (about.Length + icon.Length + highlight.Length == 0) {
            Code.Plain(CSharpNames.File, CSharpNames.Files, name);
        }
        else {
            Code.Call(CSharpNames.File, Text(name), about, icon, highlight);
        }
    }
}

/// <summary>A treemap as C#.</summary>
internal sealed class CSharpTreemap(SourceModel model, CSharpCode code) : CSharpTree(model, code, SyntaxKind.TreemapItem) {
    // The styles of the classes, null for one that MermaidStyle has no place for.
    private readonly Dictionary<string, string?> _styles = new(StringComparer.Ordinal);

    private readonly HashSet<string> _whole = new(StringComparer.Ordinal);

    protected override string Factory => $"{CSharpNames.Treemap}()";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.StyleClassDefinition)
                continue;
            StyleClassDefinition definition = node.As<StyleClassDefinition>();
            _ = TryStyle(definition.Declarations, out string? style, partly: true);
            foreach (SourceSpan name in definition.Names) {
                string its = name.Of(Model.Document.Source).ToString();
                _styles[its] = style;
                if (TryStyle(definition.Declarations, out _))
                    _whole.Add(its);
            }
        }
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind == SyntaxKind.TreemapItem) {
                Comments(node.Span.Start);
                Node(node);
            }
            else if (node.Kind != SyntaxKind.StyleClassDefinition) {
                TryShared(node);
            }
        }
    }

    protected override void Node(SyntaxNode node) {
        TreemapItem item = node.As<TreemapItem>();
        string label = Text(Decode(item.Label)), style = "";
        if (item.HasClass && _styles.TryGetValue(item.Class.ToString(), out string? known)) {
            if (known is null || !_whole.Contains(item.Class.ToString()))
                Code.Lost($"Styles of the class {item.Class} that {nameof(MermaidStyle)} has no place for.");
            style = known ?? "";
        }
        if (item.IsLeaf) {
            Code.Call(CSharpNames.Leaf, label, CSharpText.Number(item.Value), style);
            return;
        }
        Code.Open(CSharpNames.Group, "group", label);
        Children(node);
        Code.Close(style);
    }
}
