using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A state diagram as C#: the states in their composites with what starts and ends there, then the transitions and notes.</summary>
internal sealed class CSharpStates(DiagramModel model, CSharpCode code) : CSharpDiagram(model, code) {
    private readonly HashSet<SyntaxNode> _written = [];
    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);
    private readonly List<(string Id, string Text)> _more = [];

    protected override string Factory => $"{CSharpNames.StateDiagram}({Direction()})";

    protected override string Declare(List<string> names, Func<int, string> label) {
        StateDiagramBuilder builder = MermaidDiagram.StateDiagram();
        for (int i = 0; i < names.Count; i++)
            builder.State(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override (string Before, string After) IdBetween => (" as ", "");

    protected override void Write() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.StateDeclaration && node.As<StateDeclaration>() is { HasLabel: true } declared)
                Say(declared.Id.ToString(), declared.Label);
            else if (node.Kind == SyntaxKind.StateDescription)
                Say(node.As<StateDescription>().Id.ToString(), node.As<StateDescription>().Text);
        }
        States(Model.Diagram);
        foreach (SyntaxNode node in Model.Nodes)
            Statement(node);
        foreach ((string id, string text) in _more)
            Raw($"{Id(id)} : {text}", "State takes one text: Raw has the others.");
    }

    /// <summary>Mermaid draws every text a state gets, and the builder takes the first.</summary>
    private void Say(string id, ReadOnlySpan<char> text) {
        if (!_labels.TryAdd(id, Decode(text)))
            _more.Add((id, text.ToString()));
    }

    private void States(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind == SyntaxKind.StateNode && node.As<StateNode>() is { IsMarker: false, IsComposite: false } state)
                State(state);
            else if (node.Kind == SyntaxKind.StateComposite)
                Composite(node.As<StateComposite>());
        }
        // The builder writes what starts and ends where it is called, so it stands with the states it is among.
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind != SyntaxKind.StateTransition)
                continue;
            var transition = node.As<StateTransition>();
            if (transition.From.IsMarker == transition.To.IsMarker || IsMarkup(transition.Label))
                continue;
            _written.Add(node);
            StateNode state = transition.From.IsMarker ? transition.To : transition.From;
            Code.Call(transition.From.IsMarker ? CSharpNames.Start : CSharpNames.End, Text(state.Id.ToString()), Label(transition.Label));
        }
    }

    private static string? Label(ReadOnlySpan<char> label) => label.IsEmpty ? null : Text(Decode(label));

    private void State(StateNode state) {
        string id = state.Id.ToString(), label = _labels.TryGetValue(id, out string? said) ? said : Decode(state.Label);
        if (IsKnown(id))
            return;
        AddName(id);
        switch (state.Kind) {
            case StateNodeKind.Choice: Code.Call(CSharpNames.Choice, Text(id)); return;
            case StateNodeKind.Fork: Code.Call(CSharpNames.Fork, Text(id)); return;
            case StateNodeKind.Join: Code.Call(CSharpNames.Join, Text(id)); return;
        }
        if (label == id || label.Length == 0)
            Code.Plain(CSharpNames.State, CSharpNames.States, id);
        else
            Code.Call(CSharpNames.State, Text(id), Text(label));
        Tags(id, state);
    }

    private void Tags(string id, StateNode state) {
        if (state.HasLabel && IsMarkup(state.Label))
            Code.Lost($"The tags, icon or formula in the label of {id}: the builder writes them as text.");
    }

    private void Composite(StateComposite composite) {
        string id = composite.State.Id.ToString(), label = _labels.TryGetValue(id, out string? said) ? said : Decode(composite.State.Label);
        if (IsKnown(id))
            return;
        AddName(id);
        Tags(id, composite.State);
        Code.Open(CSharpNames.Composite, "inner", Text(id), label == id || label.Length == 0 ? null : Text(label));
        string direction = "";
        bool isFirst = true;
        foreach (SyntaxNode node in composite.Node.Children()) {
            if (node.Kind == SyntaxKind.StateDirection)
                direction = Of(node.As<StateDirection>().Direction);
            if (node.Kind != SyntaxKind.StateRegion)
                continue;
            foreach (SyntaxNode child in node.Children()) {
                if (child.Kind == SyntaxKind.StateDirection)
                    direction = Of(child.As<StateDirection>().Direction);
            }
            if (!isFirst)
                Code.Call(CSharpNames.Region);
            isFirst = false;
            States(node);
        }
        States(composite.Node);
        Code.Close(direction);
    }

    private void Statement(SyntaxNode node) {
        switch (node.Kind) {
            case SyntaxKind.StateTransition: {
                var transition = node.As<StateTransition>();
                Classes(node, transition);
                if (_written.Contains(node))
                    break;
                if (transition.From.IsMarker || transition.To.IsMarker || IsMarkup(transition.Label)) {
                    if (node.Parent != Model.Diagram && (transition.From.IsMarker || transition.To.IsMarker))
                        Code.Lost("A transition from a start to an end, or one with tags, inside a composite state.");
                    else
                        Raw(Rewrite(node.Span, transition.FromSpan, transition.ToSpan), "A transition from a start to an end, or with tags in its text, has no call: Raw has it.");
                    break;
                }
                Code.Call(CSharpNames.Transition, Text(transition.From.Id.ToString()), Text(transition.To.Id.ToString()), Label(transition.Label));
                break;
            }
            case SyntaxKind.StateNote: {
                var note = node.As<StateNote>();
                if (!note.IsFloating && IsKnown(note.Target.ToString()) && !IsMarkup(note.Text))
                    Code.Call(note.IsLeft ? CSharpNames.NoteLeft : CSharpNames.NoteRight, Text(note.Target.ToString()), Text(Decode(note.Text)));
                else
                    Raw(Rewrite(node.Span, note.TargetSpan), "A note needs a state and plain text: Raw has the others.");
                break;
            }
            case SyntaxKind.StateDeclaration when ClassesOf(node.As<StateDeclaration>().Id.ToString(), node) is { Length: > 0 } classes:
                Raw(classes);
                break;
            default:
                TryShared(node);
                break;
        }
    }

    /// <summary>The classes that <c>:::</c> gives the ends of a transition.</summary>
    private void Classes(SyntaxNode node, StateTransition transition) {
        foreach (SyntaxNode child in node.Children()) {
            if (child.Kind != SyntaxKind.StyleClassReference)
                continue;
            var reference = child.As<StyleClassReference>();
            StateNode state = reference.NameSpan.Start < transition.OperatorSpan.Start ? transition.From : transition.To;
            if (!state.IsMarker)
                Raw($"class {Id(state.Id.ToString())} {reference.Name}", "The builders have no call for classDef and class: Raw has them.");
        }
    }
}
