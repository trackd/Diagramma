using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A block diagram as C#: the blocks in their grids, the edges, then colours.</summary>
internal sealed class CSharpBlocks(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly HashSet<string> _taken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<BlockComposite>> _groups = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BlockMention> _shown = new(StringComparer.Ordinal);

    protected override string Factory => Columns([Model.Diagram]) is var columns and > 0 ? string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.Block}({CSharpNames.ColumnsArgument}: {columns})") : $"{CSharpNames.Block}()";

    protected override string Declare(List<string> names, Func<int, string> label) {
        BlockBuilder builder = MermaidDiagram.Block();
        for (int i = 0; i < names.Count; i++)
            builder.Block(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        // A block has the shape and the label that it is given last, wherever that is.
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind is SyntaxKind.BlockNode or SyntaxKind.BlockMention) {
                var mention = node.As<BlockMention>();
                _taken.Add(mention.Id.ToString());
                if (mention.HasLabel || mention.Arrow is not null)
                    _shown[mention.Id.ToString()] = mention;
            }
            else if (node.Kind == SyntaxKind.BlockComposite && node.As<BlockComposite>() is { IdSpan.IsEmpty: false } group) {
                string id = group.Id.ToString();
                _taken.Add(id);
                if (!_groups.TryGetValue(id, out List<BlockComposite>? parts))
                    _groups[id] = parts = [];
                parts.Add(group);
            }
        }
        Items(Model.Diagram);
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.BlockEdge)
                Edge(node.As<BlockEdge>());
        }
        foreach (SyntaxNode node in Model.Nodes)
            TryShared(node);
    }

    private void Items(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            switch (node.Kind) {
                case SyntaxKind.BlockSpace when node.As<BlockSpace>().Columns is var columns and > 0:
                    Comments(node.Span.Start);
                    Code.Call(CSharpNames.Space, columns == 1 ? null : columns.ToString(CultureInfo.InvariantCulture));
                    break;
                case SyntaxKind.BlockComposite:
                    var group = node.As<BlockComposite>();
                    if (group.IdSpan.IsEmpty)
                        Group(Free("group"), [group]);
                    else if (!IsKnown(group.Id.ToString()))
                        Group(group.Id.ToString(), _groups[group.Id.ToString()]);
                    break;
                case SyntaxKind.BlockNode:
                    string id = node.As<BlockNode>().Id.ToString();
                    Comments(node.Span.Start);
                    if (IsKnown(id))
                        break;
                    if (_groups.TryGetValue(id, out List<BlockComposite>? parts))
                        Group(id, parts);
                    else
                        Block(id, node.As<BlockMention>().Columns);
                    break;
            }
        }
    }

    /// <summary>A name that nothing in the source has.</summary>
    private string Free(string name) {
        string free = name;
        for (int i = 2; !_taken.Add(free); i++)
            free = string.Create(CultureInfo.InvariantCulture, $"{name} {i}");
        return free;
    }

    private void Group(string name, List<BlockComposite> parts) {
        Comments(parts[0].Node.Span.Start);
        AddName(name);
        string label = "";
        bool any = false;
        foreach (BlockComposite part in parts) {
            if (!part.LabelSpan.IsEmpty)
                label = Label(part.Label, part.LabelForm);
            foreach (SyntaxNode node in part.Node.Children())
                any |= node.Kind is SyntaxKind.BlockComposite || (node.Kind is SyntaxKind.BlockNode && !IsKnown(node.As<BlockNode>().Id.ToString()));
        }
        int columns = Columns(parts.ConvertAll(part => part.Node));
        if (columns == 0 && !any)
            columns = 1; // a group with nothing in it needs something
        Code.Open(CSharpNames.Group, "group", Text(name), label);
        foreach (BlockComposite part in parts)
            Items(part.Node);
        string span = Span(parts[0].Columns), grid = columns == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.ColumnsArgument}: {columns}");
        Code.Close(span.Length > 0 && grid.Length > 0 ? $"{span}, {grid}" : span + grid);
    }

    private void Block(string id, int columns) {
        AddName(id);
        string span = Span(columns);
        if (!_shown.TryGetValue(id, out BlockMention mention)) {
            if (span.Length == 0)
                Code.Plain(CSharpNames.Block, CSharpNames.Blocks, id);
            else
                Code.Call(CSharpNames.Block, Text(id), span);
            return;
        }
        if (mention.Arrow is { } arrow) {
            ReadOnlySpan<char> written = mention.ArrowLabel;
            string shown = Quoted(written, id);
            Code.Call(CSharpNames.BlockArrow, Text(id), shown, shown.Length == 0 ? Named(CSharpNames.DirectionArgument, Of(arrow)) : Of(arrow), span);
            if (IsMarkup(written))
                Tags(id, "<[", written.Trim('"'), $"]>({mention.ArrowDirections})");
            return;
        }
        string label = Label(mention.Label, mention.LabelForm);
        if (label == Text(id) || mention.LabelSpan.IsEmpty)
            label = "";
        string shape = mention.Shape is { } given and not BlockShape.Rectangle ? Of(given) : "";
        Code.Call(CSharpNames.Block, Text(id), label, label.Length == 0 ? Named(CSharpNames.ShapeArgument, shape) : shape, span);
        if (!IsMarkdown(mention.LabelForm) && IsMarkup(mention.Label)) {
            ReadOnlySpan<char> source = Model.Document.Source.AsSpan(mention.IdSpan.End..mention.Node.Span.End);
            int open = source.IndexOf('"'), close = source.LastIndexOf('"');
            Tags(id, source[..open], mention.Label, source[(close + 1)..]);
        }
    }

    private void Tags(string id, ReadOnlySpan<char> open, ReadOnlySpan<char> label, ReadOnlySpan<char> close) =>
        Raw($"{Id(id)}{open}\"{label}\"{close}", "A builder writes a label as text: Raw has those with tags, icons and formulas.");

    /// <summary>A label with its quotes as an argument; empty when it is <paramref name="id"/>.</summary>
    private static string Quoted(ReadOnlySpan<char> written, string id) {
        string label = written is ['"', '`', .. var markdown, '`', '"'] ? Label(markdown, TextForm.Markdown) : Label(written.Trim('"'), TextForm.Plain);
        return label == Text(id) || label == "\"\"" ? "" : label;
    }

    private void Edge(BlockEdge edge) {
        string label = edge.HasLabel ? Quoted(edge.Label, "") : "";
        if (label == "\" \"")
            label = ""; // the builder writes one where Mermaid needs it
        string arrow = Arrow(new() { Line = edge.Line, Start = edge.FromEnd, End = edge.ToEnd }, null);
        Code.Call(CSharpNames.Edge, Text(edge.From.ToString()), Text(edge.To.ToString()), label, label.Length == 0 ? Named(CSharpNames.ArrowArgument, arrow) : arrow);
    }

    private static string Span(int columns) => columns == 1 ? "" : string.Create(CultureInfo.InvariantCulture, $"{CSharpNames.SpanArgument}: {columns}");

    /// <summary>The columns of a grid: the last ones that are said, or 0.</summary>
    private static int Columns(List<SyntaxNode> grids) {
        int columns = 0;
        foreach (SyntaxNode grid in grids) {
            foreach (SyntaxNode node in grid.Children()) {
                if (node.Kind == SyntaxKind.BlockColumns)
                    columns = Math.Min(node.As<BlockColumns>().Count, 1000);
            }
        }
        return columns;
    }
}
