using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>What a statement is changes in its place, as the table of <see cref="Suggestions.Forms"/> has it: only the bracket, the word or the tag that says it.</summary>
internal sealed partial class ItemEdit {
    private static (string Source, SourceSpan Select) Formed(SourceModel model, EditRequest request, Func<string, MermaidDocument> read, Func<MermaidDocument, int> errors) {
        List<Element> before = model.Elements;
        int at = before.FindIndex(element => element.Id == request.Id);
        if (at < 0)
            throw new EditException("The diagram has no such element.");
        Element element = before[at];
        string form = request.Kind ?? "";
        if (element.Forms is null || !Suggestions.Forms.Has(element.Forms, form))
            throw new EditException("This cannot become that.");
        if (element.Form == form)
            return (model.Document.Source, element.LabelSpan.IsEmpty ? element.Span : element.LabelSpan);
        int faults = errors(model.Document), links = model.Links.Count;
        Way[] ways = model.Type is "mindmap" or "agentflow" ? [Reformed(model, element, form, second: false), Reformed(model, element, form, second: true)] : [Reformed(model, element, form, second: false)];
        foreach (Way way in ways) {
            MermaidDocument document = read(way.Source);
            if (errors(document) > faults)
                continue;
            var after = new SourceModel(document);
            if (after.Type != model.Type || after.Links.Count != links || after.Elements.Count != before.Count || !IsSame(before, after.Elements))
                continue;
            bool isRead = true;
            for (int i = 0; isRead && i < before.Count; i++)
                isRead = after.Elements[i].Form == (i == at ? form : before[i].Form) && after.Elements[i].Values?.Count == before[i].Values?.Count;
            if (isRead)
                return (way.Source, after.Elements[at].LabelSpan.IsEmpty ? after.Elements[at].Span : after.Elements[at].LabelSpan);
        }
        throw new EditException(model.Type == "mindmap" && form == "text" ? "Without its shape Mermaid would read this text as something else." : "Mermaid cannot read this here.");
    }

    // The second way puts a topic in quotes, and the shape of a step on a line of its own.
    private static Way Reformed(SourceModel model, in Element element, string form, bool second) {
        var change = new ItemEdit(model);
        SyntaxNode node = element.Node;
        SourceSpan id = element.Item.Id;
        switch (node.Kind) {
            case SyntaxKind.ArchitectureService:
                change.Icon(id, node.As<ArchitectureService>().HasIcon ? node.As<ArchitectureService>().IconSpan : default, form);
                break;
            case SyntaxKind.ArchitectureGroup:
                change.Icon(id, node.As<ArchitectureGroup>().HasIcon ? node.As<ArchitectureGroup>().IconSpan : default, form);
                break;
            case SyntaxKind.BlockNode when node.As<BlockNode>().FirstMention is var block: {
                (string open, string close) = Suggestions.Forms.Brackets("block", form);
                if (block.HasLabel)
                    change.Bracket(id.End, block.LabelSpan, open, close);
                else
                    change.Insert(id.End, $"{open}\"{block.Id}\"{close}");
                break;
            }
            case SyntaxKind.MindmapNode: {
                MindmapNode topic = node.As<MindmapNode>();
                (string open, string close) = Suggestions.Forms.Brackets("mindmap", form);
                if (topic.Shape == MindmapNodeShape.Default) {
                    // It had no id, and an id has no spaces.
                    SourceSpan bare = topic.LabelSpan.IsEmpty ? topic.IdSpan : topic.LabelSpan;
                    string text = bare.Of(change.Source).ToString();
                    change.Replace(bare, $"{change.FreshId(text)}{open}{(second ? $"\"{text}\"" : text)}{close}");
                }
                else if (form == "text") {
                    change.Replace(change.WithBrackets(topic.IdSpan.IsEmpty ? node.Span.Start : topic.IdSpan.Start, topic.IdSpan.IsEmpty ? node.Span.Start : topic.IdSpan.End, topic.LabelSpan), topic.Label.ToString());
                }
                else {
                    change.Bracket(topic.IdSpan.IsEmpty ? node.Span.Start : topic.IdSpan.End, topic.LabelSpan, open, close);
                }

                break;
            }
            case SyntaxKind.RequirementDefinition: {
                RequirementDefinition definition = node.As<RequirementDefinition>();
                if (definition.IsElement != (form == "element")) {
                    foreach (RequirementField _ in definition.Fields)
                        throw new EditException(definition.IsElement ? "A requirement has no type and no document: take its lines out first." : "An element has no risk, text or method: take its lines out first.");
                }
                change.Replace(definition.KeywordSpan, form);
                break;
            }
            case SyntaxKind.C4Element:
                change.Technology(node, HasTechnology(node.As<C4Element>().Macro), HasTechnology(form));
                change.Replace(node.As<C4Element>().MacroSpan, form);
                break;
            case SyntaxKind.C4Boundary:
                // The third place is the type of a boundary, and tags of the others.
                if (node.As<C4Boundary>().Kind < C4BoundaryKind.DeploymentNode && !change.Raw(node, 2).IsEmpty)
                    throw new EditException("What is written behind its name would mean something else there.");
                change.Replace(node.As<C4Boundary>().MacroSpan, form);
                break;
            case SyntaxKind.FlowchartNode:
                change.Step(element, form, second);
                break;
            case SyntaxKind.EventModelingFrame: {
                SourceSpan keyword = node.As<EventModelingFrame>().KindKeywordSpan;
                // Spelled out where it was.
                change.Replace(keyword, keyword.Length <= 3 ? form : form switch { "cmd" => "command", "evt" => "event", "rmo" => "readmodel", "pcr" => "processor", _ => form });
                break;
            }
            case SyntaxKind.CartesianSeries:
                change.Replace(new SourceSpan(node.Span.Start, element.Form!.Length), form);
                break;
            case SyntaxKind.GanttTask:
                change.Tag(element, form);
                break;
            case SyntaxKind.GitCommit:
                change.CommitType(node.Span, form);
                break;
        }
        return change.Done();
    }

    private void Icon(SourceSpan id, SourceSpan icon, string form) {
        int open = icon.IsEmpty ? -1 : Source.IndexOf('(', id.End, icon.Start - id.End), close = open < 0 ? -1 : Source.IndexOf(')', icon.End);
        if (close < 0)
            Insert(IsQuoted(id) ? id.End + 1 : id.End, $"({form})");
        else
            Replace(open + 1, close, form);
    }

    /// <summary>The brackets behind <paramref name="from"/> and around a label, whose quotes stay as they are.</summary>
    private void Bracket(int from, SourceSpan label, string open, string close) {
        (SourceSpan first, SourceSpan last) = Around(from, label);
        Replace(first, open);
        Replace(last, close);
    }

    private SourceSpan WithBrackets(int start, int from, SourceSpan label) => SourceSpan.FromBounds(start, Around(from, label).Last.End);

    private (SourceSpan First, SourceSpan Last) Around(int from, SourceSpan label) {
        ReadOnlySpan<char> before = Source.AsSpan(from, label.Start - from);
        int start = from + before.Length - before.TrimStart().Length, end = from + before.TrimEnd("\"'` \t").Length, close = label.End;
        while (close < Source.Length && Source[close] is '"' or '\'' or '`' or ' ' or '\t')
            close++;
        return (SourceSpan.FromBounds(start, Math.Max(start, end)), new(close, Math.Min(Math.Max(0, end - start), Source.Length - close)));
    }

    private static bool HasTechnology(ReadOnlySpan<char> macro) => macro.StartsWith("Container") || macro.StartsWith("Component");

    /// <summary>A container and a component have a technology before their text, a person and a system have none.</summary>
    private void Technology(SyntaxNode call, bool had, bool has) {
        if (had == has || Raw(call, 2) is not { IsEmpty: false } third)
            return;
        int end = Raw(call, 1).End;
        if (has)
            Insert(end, ", \"\"");
        else if (third.Of(Source).Trim("\"' ").IsEmpty)
            Replace(end, third.End, "");
        else
            throw new EditException("This has a technology, which only a container or a component has: take it out first.");
    }

    // An argument with its quotes; empty for one that is not there.
    private SourceSpan Raw(SyntaxNode call, int index) {
        foreach (SyntaxNode child in call.Children()) {
            if (child.Kind != SyntaxKind.C4Argument || !child.As<C4Argument>().NameSpan.IsEmpty || index-- != 0)
                continue;
            SourceSpan value = child.As<C4Argument>().ValueSpan;
            return IsQuoted(value) && value.End < Source.Length && Source[value.End] == Source[value.Start - 1] ? SourceSpan.FromBounds(value.Start - 1, value.End + 1) : value;
        }
        return default;
    }

    private void Step(in Element element, string form, bool below) {
        if (below) {
            // A class or the name of a link may stand where the shape would.
            Insert(LineStop(element.Span.End), $"{Eol}{IndentAt(element.Span.Start)}{element.Item.Id.Of(Source)}@{{ shape: {form} }}");
            return;
        }
        int at = element.Item.Id.End;
        if (Source.AsSpan(at) is not ['@', '{', ..] && !element.LabelSpan.IsEmpty && element.LabelSpan.Start >= at)
            at = Around(at, element.LabelSpan).Last.End;
        if (Source.AsSpan(at) is not ['@', '{', ..]) {
            Insert(at, $"@{{ shape: {form} }}");
            return;
        }
        char quote = '\0';
        for (int i = at + 2; i < Source.Length && (quote != '\0' || Source[i] != '}'); i++) {
            if (Source[i] is '"' or '\'')
                quote = quote == '\0' ? Source[i] : quote == Source[i] ? '\0' : quote;
            if (quote != '\0' || !Source.AsSpan(i).StartsWith("shape:"))
                continue;
            ReadOnlySpan<char> value = Source.AsSpan(i + 6).TrimStart(' ');
            int start = Source.Length - value.Length;
            Replace(new SourceSpan(start, value[..Math.Max(0, value.IndexOfAny(",}\r\n"))].TrimEnd().Length), form);
            return;
        }
        // On a line of its own where the others are.
        int line = at + 2;
        while (line < Source.Length && Source[line] is ' ' or '\t' or '\r')
            line++;
        if (line < Source.Length && Source[line] == '\n') {
            int next = line + 1;
            while (next < Source.Length && Source[next] is ' ' or '\t')
                next++;
            Insert(line + 1, $"{Source.AsSpan(line + 1, next - line - 1)}shape: {form}{Eol}");
        }
        else {
            Insert(at + 2, $" shape: {form},");
        }
    }

    // The tags lead what is behind the colon, in any order.
    private void Tag(in Element element, string form) {
        SourceSpan span = element.Node.Span;
        int colon = Source.IndexOf(':', element.LabelSpan.End, span.End - element.LabelSpan.End);
        if (colon < 0)
            throw new EditException("Mermaid cannot read this here.");
        int from = colon + 1, to = from;
        while (from < span.End && Source[from] is ' ' or '\t')
            from++;
        to = from;
        for (int at = from; at < span.End;) {
            ReadOnlySpan<char> field = Source.AsSpan(at, span.End - at);
            int comma = field.IndexOf(',');
            if ((comma < 0 ? field : field[..comma]).Trim() is not ("vert" or "milestone" or "crit" or "done" or "active"))
                break;
            at = comma < 0 ? span.End : at + comma + 1;
            while (at < span.End && Source[at] is ' ' or '\t')
                at++;
            to = at;
        }
        Replace(from, to, form == "task" ? "" : to == span.End ? form : $"{form}, ");
    }

    private void CommitType(SourceSpan commit, string form) {
        ReadOnlySpan<char> text = commit.Of(Source);
        bool inside = false;
        for (int i = 0; i < text.Length; i++) {
            if (text[i] == '"')
                inside = !inside;
            if (inside || !text[i..].StartsWith("type:"))
                continue;
            ReadOnlySpan<char> value = text[(i + 5)..].TrimStart();
            int start = text.Length - value.Length, length = 0;
            while (length < value.Length && char.IsAsciiLetter(value[length]))
                length++;
            if (form != "NORMAL")
                Replace(new SourceSpan(commit.Start + start, length), form);
            else
                Replace(commit.Start + text[..i].TrimEnd().Length, commit.Start + start + length, "");
            return;
        }
        Insert(Trimmed(commit), " type: " + form);
    }
}
