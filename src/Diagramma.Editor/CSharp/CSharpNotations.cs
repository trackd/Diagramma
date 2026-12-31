using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Json;
using Diagramma.Mermaid.Diagrams.Railroad;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>An event model as C#: its steps in order, which name the steps they come from.</summary>
internal sealed class CSharpEventModel(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.EventModeling}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        EventModelingDiagram diagram = Model.Diagram.As<EventModelingDiagram>();
        var frames = new List<EventModelingFrame>();
        foreach (EventModelingFrame frame in diagram.Frames)
            frames.Add(frame);
        string?[] names = Names(frames);
        for (int i = 0; i < frames.Count; i++) {
            EventModelingFrame frame = frames[i];
            Comments(frame.Node.Span.Start);
            if (frame.IsReset)
                Code.Call(CSharpNames.NewFlow);
            var from = new List<string>();
            foreach (EventModelingSource source in frame.Sources) {
                if (Find(frames, source.GetIdText(), i) is var at and >= 0)
                    from.Add(names[at] ?? frames[at].GetNameText());
                else
                    Code.Lost($"The arrow from {source.GetIdText()} to {frame.GetIdText()}: a step can only come from an earlier one.");
            }
            string arrow = from.Count switch { 0 => "", 1 => Text(from[0]), _ => $"[{string.Join(", ", from.ConvertAll(CSharpText.Literal))}]" };
            string data = Data(diagram, frame);
            Code.Call(CSharpNames.Step(frame.Kind), Text(frame.GetNameText()), data.Length == 0 ? null : Code.Source(data),
                Named(CSharpNames.NameArgument, names[i] is { } name ? Text(name) : ""), Named(CSharpNames.FromArgument, arrow));
        }
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind is SyntaxKind.EventModelingEntity or SyntaxKind.EventModelingNote or SyntaxKind.EventModelingScenario)
                Raw(node.Text, "The builder has no call for entity, note and gwt, which Mermaid does not draw: Raw has them.");
            else if (node.Kind is not (SyntaxKind.EventModelingFrame or SyntaxKind.EventModelingDataBlock))
                TryShared(node);
        }
    }

    /// <summary>The names for steps that a later one comes from when another step of the same name stands between them.</summary>
    private static string?[] Names(List<EventModelingFrame> frames) {
        string?[] names = new string?[frames.Count];
        for (int i = 0; i < frames.Count; i++) {
            foreach (EventModelingSource source in frames[i].Sources) {
                int at = Find(frames, source.GetIdText(), i);
                if (at < 0 || names[at] is not null)
                    continue;
                string name = frames[at].GetNameText();
                if (frames.FindLastIndex(i - 1, i, frame => frame.GetNameText() == name) != at)
                    names[at] = string.Create(CultureInfo.InvariantCulture, $"{name} {frames.GetRange(0, at + 1).FindAll(frame => frame.GetNameText() == name).Count}");
            }
        }
        return names;
    }

    private static int Find(List<EventModelingFrame> frames, string id, int before) => before == 0 ? -1 : frames.FindLastIndex(before - 1, before, frame => frame.GetIdText() == id);

    private static string Data(EventModelingDiagram diagram, EventModelingFrame frame) {
        foreach (EventModelingData data in frame.InlineData)
            return data.GetValueText();
        if (frame.HasDataReference) {
            foreach (EventModelingDataBlock block in diagram.DataBlocks) {
                if (block.GetNameText() != frame.GetDataReferenceText())
                    continue;
                foreach (EventModelingData data in block.Node.Children<EventModelingData>())
                    return data.GetValueText();
            }
        }
        return "";
    }
}

/// <summary>A railroad diagram in any of its notations as C#: its rules, each with its parts.</summary>
internal sealed class CSharpRailroad(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory => $"{CSharpNames.Railroad}()";

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind != SyntaxKind.RailroadRule) {
                TryShared(node);
                continue;
            }
            RailroadRule rule = node.As<RailroadRule>();
            Comments(node.Span.Start);
            Code.Open(CSharpNames.Rule, "rule", Text(Name(rule.Name.ToString())));
            Parts(rule.Alternatives);
            Code.Close();
        }
    }

    /// <summary>The rule's name as the builder can write it.</summary>
    private string Name(string written) {
        var text = new StringBuilder(written.Length);
        foreach (char c in written)
            text.Append(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '_');
        if (text.Length == 0 || !(char.IsAsciiLetter(text[0]) || text[0] == '_'))
            text.Insert(0, '_');
        string name = text.ToString();
        if (name is "nonterminal" or "zeroOrMore" or "oneOrMore" or "sequence" or "optional" or "terminal" or "special" or "choice")
            name += "_";
        string free = name;
        for (int i = 2; IsKnown(free); i++)
            free = string.Create(CultureInfo.InvariantCulture, $"{name}_{i}");
        if (free != written)
            Code.Lost($"The rule {written} has the name {free}: the builder writes a notation in which names are identifiers, each once.");
        AddName(free);
        return free;
    }

    private void Parts(SyntaxChildren<RailroadAlternative> alternatives) {
        var all = new List<List<RailroadElement>>();
        foreach (RailroadAlternative alternative in alternatives) {
            var elements = new List<RailroadElement>();
            foreach (RailroadElement element in alternative.Elements)
                elements.Add(element);
            all.Add(elements);
        }
        if (all.Count == 1) {
            all[0].ForEach(Element);
            return;
        }
        Code.Open(CSharpNames.Choice, "any");
        foreach (List<RailroadElement> elements in all) {
            bool isSequence = elements.Count > 1 || elements is [{ Kind: RailroadElementKind.Group, Minimum: 1, Maximum: 1 }] || elements is [{ IsException: true }];
            if (isSequence)
                Code.Open(CSharpNames.PartSequence, "row");
            elements.ForEach(Element);
            if (isSequence)
                Code.Close();
        }
        Code.Close();
    }

    private void Element(RailroadElement element) {
        if (element.IsException)
            Code.Plain(CSharpNames.Terminal, CSharpNames.Terminals, "-");
        if (element.Lookahead != RailroadLookahead.None) {
            Code.Call(CSharpNames.Special, Text(Lookahead(element)));
            return;
        }
        (int least, int? most) = (element.Minimum, element.Maximum);
        bool repeats = (least, most) is not (1, 1);
        if (repeats) {
            if (least > 1 || most > 1)
                Code.Lost($"How often: {least} to {most?.ToString(CultureInfo.InvariantCulture) ?? "any"} times. The builder has only once or more and any number of times.");
            Code.Open(least > 0 ? CSharpNames.OneOrMore : most == 1 ? CSharpNames.Optional : CSharpNames.ZeroOrMore, least > 0 ? "more" : most == 1 ? "maybe" : "some");
        }
        switch (element.Kind) {
            case RailroadElementKind.Group:
                Parts(element.Alternatives);
                break;
            case RailroadElementKind.Terminal:
                Code.Plain(CSharpNames.Terminal, CSharpNames.Terminals, Shown(element));
                break;
            case RailroadElementKind.NonTerminal:
                Code.Plain(CSharpNames.Rule, CSharpNames.Rules, Shown(element));
                break;
            default:
                Code.Call(CSharpNames.Special, Text(Shown(element)));
                break;
        }
        if (repeats)
            Code.Close();
    }

    /// <summary>What only looks at the input is drawn as a description of it.</summary>
    private static string Lookahead(RailroadElement element) {
        string marks = "";
        while (true) {
            marks += element.Lookahead switch { RailroadLookahead.Positive => "&", RailroadLookahead.Negative => "!", _ => "" };
            if ((element.Minimum, element.Maximum) is not (1, 1))
                return marks + "(...)";
            if (element.Kind != RailroadElementKind.Group)
                return element.Kind == RailroadElementKind.Terminal ? $"{marks}\"{Shown(element)}\"" : marks + Shown(element);
            var inner = new List<RailroadElement>();
            foreach (RailroadAlternative alternative in element.Alternatives) {
                foreach (RailroadElement part in alternative.Elements)
                    inner.Add(part);
            }
            if (inner.Count != 1)
                return marks + "(...)";
            element = inner[0];
        }
    }

    private static string Shown(RailroadElement element) {
        ReadOnlySpan<char> text = element.Text;
        var read = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (c == '\\' && element.TextForm != TextForm.Plain && i + 1 < text.Length)
                c = text[++i] switch { 'n' or 'r' or 't' => ' ', char other => other };
            read.Append(c is '\n' or '\r' or '\t' ? ' ' : c);
        }
        string shown = read.ToString();
        if (element.Kind == RailroadElementKind.Special)
            return Decode(shown);
        return shown.Contains('#', StringComparison.Ordinal) && !shown.Contains('<', StringComparison.Ordinal) ? Decode(shown) : shown;
    }
}

/// <summary>A diagram of JSON as C#: the JSON itself, and what is closed or coloured in it.</summary>
internal sealed class CSharpJson(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    protected override string Factory {
        get {
            string json = Model.Diagram.As<JsonDiagram>().TryGetRoot(out JsonDatum root) ? root.Node.Text.ToString() : "null";
            string direction = Model.Diagram.As<JsonDiagram>().Direction is var towards && towards != DiagramDirection.LeftToRight ? ", " + Of(towards) : "";
            return $"{CSharpNames.Json}({Code.Source(json)}{direction})";
        }
    }

    protected override string Declare(List<string> names, Func<int, string> label) => "";

    protected override void Write() {
        foreach (SyntaxNode node in Model.Diagram.Children()) {
            if (node.Kind != SyntaxKind.JsonStatement) {
                TryShared(node);
                continue;
            }
            JsonStatement statement = node.As<JsonStatement>();
            string arguments = statement.Arguments.ToString();
            Comments(node.Span.Start);
            switch (statement.Kind) {
                case JsonStatementKind.Direction:
                    break;
                case JsonStatementKind.View when arguments.LastIndexOf("@{", StringComparison.Ordinal) is var end and > 0 && arguments.AsSpan(end).Contains("collapsed", StringComparison.Ordinal):
                    Code.Plain(CSharpNames.Collapse, CSharpNames.Collapse, arguments[..end].Trim());
                    break;
                case JsonStatementKind.Style when TryStyle(node.Children(), out string? style) && Path(statement) is { Length: > 0 } path:
                    Code.Call(CSharpNames.Style, style, Text(path));
                    break;
                default:
                    Raw(node.Text, statement.Kind == JsonStatementKind.View ? "The builder has no call to open what the settings close: Raw has it."
                        : "The builder has no call for classDef, class and some styles: Raw has them.");
                    break;
            }
        }
    }

    private static string Path(JsonStatement statement) {
        foreach (StyleDeclaration declaration in statement.Declarations)
            return statement.Node.Document.Source[statement.ArgumentsSpan.Start..declaration.Node.Span.Start].Trim();
        return "";
    }
}
