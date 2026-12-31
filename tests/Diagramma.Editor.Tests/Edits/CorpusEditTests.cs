using System.Text;
using System.Text.Json;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Xunit;

namespace Diagramma.Editor.Tests.Edits;

/// <summary>
/// Every edit that applies to every element and link of the corpus: the text elsewhere stays, no error comes in, and the model says
/// what was asked, and nothing else.
/// </summary>
public sealed class CorpusEditTests {
    private static readonly string[] Labels = ["New name", "a \"b\" (c) [d]", "x: y; #1 & <i>", "two\nlines", "end", "50% {of} |it|"];

    /// <summary>What an edit does not do, and how often in the corpus: a new one has to be looked at.</summary>
    [Theory]
    [InlineData("flowchart", "")]
    [InlineData("swimlane", "")]
    [InlineData("sequence", "55 color: A sequence diagram has no colours for its participants.\n72 direction: A sequence diagram has no direction.\n2 group: A box cannot stand in another.\n2 group: A participant that a message creates stands in no box.\n2 reverse: This message creates the participant it goes to.")]
    [InlineData("class", "13 add: A namespace needs a class: move one into a new group.\n2 color: Mermaid has no colours for a name in quotes.")]
    [InlineData("state", "10 add: Nothing goes on from an end.\n27 color: A start or an end has no colours.\n4 color: Mermaid cannot read the diagram with this change.\n1 connect: A start or an end is for the states beside it.\n10 connect: Nothing goes on from an end.\n15 connect: Nothing leads to a start.\n26 group: A start or an end stays with its links.\n15 group: Its start or end belongs to the group it is in.\n54 kind: This has no other kind.\n30 rename: This has no text.\n30 reverse: Nothing leads to a start, or goes on from an end.")]
    [InlineData("er", "2 color: Mermaid has no colours for a name in quotes.")]
    public void EveryEdit(string type, string refusals) {
        using var run = new Runner(type);
        int sources = 0;
        foreach (string source in Tricky(type)) {
            run.All("tricky", source);
            run.All("tricky, CRLF", source.ReplaceLineEndings("\r\n"));
        }
        foreach ((string name, string source) in Corpus.Of(type)) {
            sources++;
            run.All(name, source);
        }
        Assert.True(sources > 0);
        Assert.True(run.Faults.Count == 0, $"{run.Faults.Count} of {run.Count} edits:\n{string.Join("\n----\n", run.Faults.Take(8))}");
        string found = string.Join("\n", run.Refusals.Select(refusal => $"{refusal.Value} {refusal.Key}"));
        Assert.True(refusals == found, $"{found}\n{string.Join('\n', run.Refused)}");
    }

    /// <summary>What the corpus does not have: several statements on a line, and names, links and comments in unusual places.</summary>
    internal static string[] Tricky(string type) => type switch {
        "flowchart" => [
            "graph LR; A-->B; B-->C[See]; C-->A",
            "flowchart TD\n  A[One]:::hot --> B(Two) & C{Three} -->|yes| D & E; E --> F\n  %% why\n  classDef hot fill:#f00\n  A e1@--> F & B\n  e1@{ animate: true }\n  linkStyle 0,3 stroke:#00f\n",
            "flowchart TD\n  subgraph one\n    direction LR\n    A --> B; B --> C\n    subgraph two\n      D\n    end\n  end\n  subgraph \"Two words\"\n    E --> A\n  end\n  one --> two\n  A -- text --> D == more ==> E\n  D@{ shape: cloud, label: \"In the sky\" }\n  click A \"https://example.com\"\n",
        ],
        "sequence" => [
            "sequenceDiagram\n  A->>B: one; B-->>A: two\n  participant C as See; A->>+C: x\n  C-->>-A: y",
            "sequenceDiagram\n  autonumber\n  box Aqua Group one\n    participant A\n    actor B as Bob\n  end\n  participant C@{ \"type\": \"database\" }\n  loop Every day\n    A->>B: hi\n    alt yes\n      B->>C: go\n    else no\n      B--xC: stop\n    end\n  end\n  Note over A,B: both\n  create participant D\n  A->>D: new\n  destroy D\n  D-->>A: done\n",
        ],
        "class" => [
            "classDiagram\n  namespace N {\n    class A\n    class B {\n      +int x\n    }\n  }\n  namespace M {\n    class C\n  }\n  A --> B : in\n  A \"1\" o-- \"*\" C\n  B : +run()\n  <<interface>> C\n",
            "classDiagram\n  class `Two words`~T~[\"Label\"]\n  class B:::hot\n  `Two words` <|-- B\n  B ..> C : uses; it\n  note for B \"text\"\n  note \"free\"\n  classDef hot fill:#f00\n",
        ],
        "state" => [
            "stateDiagram-v2\n  [*] --> A; A --> B; B --> [*]",
            "stateDiagram-v2\n  direction LR\n  [*] --> G\n  state \"Big one\" as G {\n    direction TB\n    [*] --> A\n    A --> B : go\n    B --> [*]\n    --\n    [*] --> C\n    state H {\n      D --> E\n    }\n  }\n  A : first\n  A : second\n  state F <<choice>>\n  G --> F\n  F --> [*]\n  note right of G : big\n  note left of A\n    more\n  end note\n",
        ],
        "er" => [
            "erDiagram\n  A ||--o{ B : has\n  B }o..|| \"Two words\" : \"a b\"\n  \"Two words\" {\n    int id PK \"key\"\n  }\n  C[\"See\"] {\n    string name\n  }\n  A many to one C : x\n",
        ],
        _ => [],
    };

    private sealed record Box(string Id, string Label, string Kind, string? Group);

    private sealed record Arrow(string From, string To, string Label, string Kind);

    /// <summary>A model without places. A sequence diagram's box has its place for an id, so here it has its number.</summary>
    private sealed class State {
        public string Direction = "";
        public int Errors;
        public List<Box> Boxes = [], Groups = [];
        public List<Arrow> Links = [];

        public static State Of(SourceModel model) {
            string? Id(string? id) {
                return id is not null && id.StartsWith("box@", StringComparison.Ordinal) ? "box" + model.Groups.FindIndex(group => group.Id == id) : id;
            }

            Box Read(Element element) {
                return new(Id(element.Id)!, element.Label, element.Kind, Id(element.Group));
            }

            var state = new State {
                Direction = model.Direction,
                Boxes = model.Elements.ConvertAll(Read),
                Groups = model.Groups.ConvertAll(Read),
                Links = model.Links.ConvertAll(link => new Arrow(link.From, link.To, link.Label, link.Kind)),
            };
            foreach (Diagnostic diagnostic in model.Document.Diagnostics)
                state.Errors += diagnostic.Severity == DiagnosticSeverity.Error ? 1 : 0;
            return state;
        }

        public string Write(bool ordered) {
            StringBuilder text = new StringBuilder("direction ").Append(Direction).Append('\n');
            // Which element comes first may follow from an edit; which link comes first only from a move.
            foreach (Box box in Boxes.Concat(Groups).OrderBy(box => box.Id, StringComparer.Ordinal))
                text.Append(box).Append('\n');
            foreach (Arrow link in ordered ? Links : [.. Links.OrderBy(link => link.ToString(), StringComparer.Ordinal)])
                text.Append(link).Append('\n');
            return text.ToString();
        }
    }

    private sealed class Runner(string type) : IDisposable {
        private readonly EditorEngine _engine = new();
        public readonly List<string> Faults = [];
        public readonly SortedDictionary<string, int> Refusals = new(StringComparer.Ordinal);
        public readonly List<string> Refused = [];
        public int Count;
        private string _name = "", _source = "";
        private SourceModel _model = null!;
        private int _turn;

        public void Dispose() => _engine.Dispose();

        public void All(string name, string source) {
            (_name, _source) = (name, source);
            _model = new SourceModel(Corpus.Parse(source));
            (DiagramKind[] kinds, DiagramKind[] linkKinds) = Kinds.Of(type);
            foreach (Element element in _model.Elements) {
                string id = element.Id;
                Rename(element);
                foreach (DiagramKind kind in Some(kinds))
                    Try(new { op = "kind", id, kind = kind.Id }, element, state => Set(state.Boxes, id, box => box with { Kind = kind.Id, Label = Shown(box.Label.Length > 0 || IsMarker(id) ? box.Label : id, kind.Id) }));
                foreach (Element group in _model.Groups) {
                    if (group.Id != element.Group)
                        Try(new { op = "group", id, group = group.Id }, element, state => Set(state.Boxes, id, box => box with { Group = Name(group) }), moves: true);
                }
                if (element.Group is not null)
                    Try(new { op = "group", id, group = (string?)null }, element, state => Set(state.Boxes, id, box => box with { Group = null }), moves: true);
                Try(new { op = "color", id, fill = "#123456" }, element, _ => { }, check: Painted(id));
                Try(new { op = "delete", id }, element, state => {
                    state.Boxes.RemoveAll(box => box.Id == id);
                    state.Links.RemoveAll(link => link.From == id || link.To == id);
                });
                Element other = _model.Elements[++_turn % _model.Elements.Count];
                string kindOf = linkKinds[_turn % linkKinds.Length].Id, label = Labels[_turn % Labels.Length];
                Try(new { op = "connect", from = id, to = other.Id, kind = kindOf, label }, null, state => state.Links.Add(new(id, other.Id, label, kindOf)), moves: true);
                Try(new { op = "add", label = "Brand new", from = id }, null, state => {
                    state.Boxes.Add(new("?", "Brand new", kinds[0].Id, IsMarker(id) ? element.Group : null));
                    state.Links.Add(new(id, "?", "", linkKinds[0].Id));
                }, moves: true);
            }
            foreach (Element group in _model.Groups) {
                Rename(group);
                Try(new { op = "delete", id = group.Id }, group, state => {
                    string id = Name(group)!;
                    string? around = state.Groups.Find(known => known.Id == id)!.Group;
                    state.Groups.RemoveAll(known => known.Id == id);
                    foreach (List<Box> boxes in (List<Box>[])[state.Boxes, state.Groups]) {
                        for (int i = 0; i < boxes.Count; i++)
                            boxes[i] = boxes[i].Group == id ? boxes[i] with { Group = around } : boxes[i];
                    }
                    // Where a state starts and ends goes with it.
                    state.Links.RemoveAll(link => link.From == id || link.To == id || Of(link.From) == id || Of(link.To) == id);
                    static string Of(string marker) {
                        return marker.StartsWith("[*]", StringComparison.Ordinal) && marker.Contains('@', StringComparison.Ordinal) ? marker[(marker.IndexOf('@', StringComparison.Ordinal) + 1)..].Split('#')[0] : "";
                    }
                }, moves: true);
                if (group.Group is not null)
                    Try(new { op = "group", id = group.Id, group = (string?)null }, group, state => Set(state.Groups, group.Id, box => box with { Group = null }), moves: true);
                foreach (Element other in _model.Groups) {
                    if (other.Id != group.Group && !(other.Span.Start >= group.Span.Start && other.Span.End <= group.Span.End))
                        Try(new { op = "group", id = group.Id, group = other.Id }, group, state => Set(state.Groups, Name(group)!, box => box with { Group = other.Id }), moves: true);
                }
                Try(new { op = "add", label = "Brand new", group = group.Id }, null, state => state.Boxes.Add(new("?", "Brand new", kinds[0].Id, Name(group))));
            }
            foreach (Link link in _model.Links) {
                int index = link.Index;
                foreach (string label in (string[])[Labels[++_turn % Labels.Length], ""])
                    Try(new { op = "linkLabel", index, label }, link, state => state.Links[index] = state.Links[index] with { Label = label });
                foreach (DiagramKind kind in Some(linkKinds))
                    Try(new { op = "linkKind", index, kind = kind.Id }, link, state => state.Links[index] = state.Links[index] with { Kind = kind.Id });
                Try(new { op = "reverse", index }, link, state => state.Links[index] = state.Links[index] with { From = link.To, To = link.From }, moves: true);
                Try(new { op = "deleteLink", index }, link, state => state.Links.RemoveAt(index));
            }
            foreach (DiagramKind kind in kinds)
                Try(new { op = "add", label = Labels[++_turn % Labels.Length], kind = kind.Id }, null, state => state.Boxes.Add(new("?", Shown(Labels[_turn % Labels.Length], kind.Id), kind.Id, null)));
            Try(new { op = "add", label = "Brand new", kind = "group" }, null, state => state.Groups.Add(new("?", "Brand new", "group", null)));
            foreach (string direction in (string[])["TB", "LR", "RL", "BT"])
                Try(new { op = "direction", direction }, null, state => state.Direction = direction);
            foreach (string value in (string[])["redux-dark", ""])
                Try(new { op = "config", key = "theme", value }, null, _ => { }, check: changed => new ConfigEdit(Corpus.Parse(changed)).Read("theme") == value ? null : "the theme is not what was asked");
        }

        private static bool IsMarker(string id) => id.StartsWith("[*]", StringComparison.Ordinal);

        // These have no text in a state diagram.
        private string Shown(string label, string kind) => type == "state" && kind is "choice" or "fork" or "join" ? "" : label;

        private string? Name(Element group) => State.Of(_model).Groups[_model.Groups.FindIndex(known => known.Id == group.Id)].Id;

        /// <summary>Two of the kinds, others for each element.</summary>
        private DiagramKind[] Some(DiagramKind[] kinds) => kinds.Length < 3 ? kinds : [kinds[++_turn % kinds.Length], kinds[(_turn + (kinds.Length / 2)) % kinds.Length]];

        private void Rename(Element element) {
            string label = Labels[++_turn % Labels.Length], id = IdOf(element);
            Try(new { op = "rename", id = element.Id, label }, element, state => {
                Set(element.Kind == "group" ? state.Groups : state.Boxes, id, box => box with { Label = label });
                // `subgraph "two words"` has no id but its title.
                if (type is "flowchart" or "swimlane" && element.Kind == "group" && id.Contains(' ', StringComparison.Ordinal)) {
                    string title = LabelText.Inside(label);
                    Set(state.Groups, id, box => box with { Id = title });
                    state.Boxes = state.Boxes.ConvertAll(box => box.Group == id ? box with { Group = title } : box);
                }
            });
        }

        private string IdOf(Element element) => element.Kind == "group" ? Name(element)! : element.Id;

        private static void Set(List<Box> boxes, string id, Func<Box, Box> change) {
            int at = boxes.FindIndex(box => box.Id == id);
            boxes[at] = change(boxes[at]);
        }

        private static Func<string, string?> Painted(string id) => changed => {
            foreach (SyntaxNode node in new SourceModel(Corpus.Parse(changed)).Nodes) {
                if (node.Kind == SyntaxKind.StyleStatement && node.As<StyleStatement>() is var style && style.TargetsSpan.Of(changed).Trim("\"`").SequenceEqual(id) && node.Text.Contains("fill:#123456", StringComparison.Ordinal))
                    return null;
            }
            return "no style line has the colour";
        };

        private void Try(object edit, object? target, Action<State> asked, bool moves = false, Func<string, string?>? check = null) {
            Count++;
            string json = JsonSerializer.Serialize(edit);
            using var answer = JsonDocument.Parse(_engine.Edit(_source, json));
            if (answer.RootElement.TryGetProperty("error", out JsonElement error)) {
                string key = $"{edit.GetType().GetProperty("op")!.GetValue(edit)}: {error.GetString()}";
                Refusals[key] = Refusals.GetValueOrDefault(key) + 1;
                if (error.GetString() is "This change cannot be made here." or "Mermaid cannot read the diagram with this change." || Refusals[key] == 1)
                    Refused.Add($"{_name} {json} {error.GetString()}");
                return;
            }
            string changed = answer.RootElement.GetProperty("source").GetString()!;
            State expected = State.Of(_model), after = State.Of(new SourceModel(Corpus.Parse(changed)));
            int errors = expected.Errors;
            asked(expected);
            // The new one has an id of its own, and a start or an end is there as long as it has a link.
            if (after.Boxes.Concat(after.Groups).FirstOrDefault(box => !_model.TryFind(box.Id, out _) && !box.Id.StartsWith("[*]", StringComparison.Ordinal) && !box.Id.StartsWith("box", StringComparison.Ordinal)) is { } added) {
                expected.Boxes = expected.Boxes.ConvertAll(box => box.Id == "?" ? box with { Id = added.Id } : box);
                expected.Groups = expected.Groups.ConvertAll(box => box.Id == "?" ? box with { Id = added.Id } : box);
                expected.Links = expected.Links.ConvertAll(link => link.To == "?" ? link with { To = added.Id } : link);
            }
            expected.Boxes.RemoveAll(box => box.Id.StartsWith("[*]", StringComparison.Ordinal) && !expected.Links.Exists(link => link.From == box.Id || link.To == box.Id));
            // A namespace cannot be empty, so it goes with its last class.
            if (type == "class")
                expected.Groups.RemoveAll(box => !expected.Boxes.Exists(inside => inside.Group == box.Id) && !expected.Groups.Exists(inside => inside.Group == box.Id));
            // A box is in the first group that names it, so without its own it may go to another that has a link to it.
            if (type is "flowchart" or "swimlane" && target is Element { Kind: "group" } && moves)
                expected.Boxes = expected.Boxes.ConvertAll(box => after.Boxes.Find(now => now.Id == box.Id) is { } now && _model.Links.Exists(link => (link.From == box.Id || link.To == box.Id) && _model.Groups.Exists(group => group.Id == now.Group && group.Span.Start <= link.Span.Start && link.Span.End <= group.Span.End)) ? box with { Group = now.Group } : box);
            // The boxes behind one that went have other numbers.
            if (type == "sequence" && after.Groups.Count == expected.Groups.Count) {
                for (int i = 0; i < expected.Groups.Count; i++) {
                    (string old, string now) = (expected.Groups[i].Id, after.Groups[i].Id);
                    if (old == "?")
                        continue;
                    expected.Groups[i] = expected.Groups[i] with { Id = now };
                    expected.Boxes = expected.Boxes.ConvertAll(box => box.Group == old ? box with { Group = now } : box);
                }
            }
            if (type == "sequence" && expected.Groups.FindIndex(box => box.Id == "?") is var at and >= 0)
                expected.Groups[at] = expected.Groups[at] with { Id = after.Groups[^1].Id };
            string? fault = after.Errors > errors ? "new errors" : null;
            string wanted = expected.Write(!moves), got = after.Write(!moves);
            if (fault is null && wanted != got)
                fault = "model: " + Difference(wanted, got);
            fault ??= check?.Invoke(changed) ?? Lost(target, changed, moves);
            if (fault is not null)
                Faults.Add($"{_name} {json}\n{fault}\n{Difference(_source, changed)}");
        }

        /// <summary>A line that goes or changes has to be about what the edit is of; the others stay, in their order.</summary>
        private string? Lost(object? target, string changed, bool moves) {
            string[] after = changed.Split('\n');
            var places = new List<SourceSpan>();
            string id = "";
            if (target is Element element) {
                places.Add(element.Span);
                id = element.Kind == "group" && type == "sequence" ? "" : element.Id.StartsWith("[*]", StringComparison.Ordinal) ? "[*]" : element.Id;
                foreach (Link link in _model.Links) {
                    if (link.From == element.Id || link.To == element.Id || (element.Kind == "group" && type == "state" && (link.From + "#").Contains($"@{element.Id}#", StringComparison.Ordinal) | (link.To + "#").Contains($"@{element.Id}#", StringComparison.Ordinal)))
                        places.Add(link.Span);
                }
            }
            else if (target is Link link) {
                places.Add(link.Span);
            }
            // What is written of an element in braces is its own.
            foreach (SyntaxNode node in _model.Nodes) {
                if (id.Length > 0 && node.Kind is SyntaxKind.ClassDeclaration or SyntaxKind.EntityDeclaration or SyntaxKind.StateNote && node.Text[..(node.Text.IndexOfAny('{', '\n') + 1)].Contains(id, StringComparison.Ordinal))
                    places.Add(node.Span);
            }
            bool group = target is Element { Kind: "group" };
            int start = 0, next = 0;
            foreach (string line in _source.Split('\n')) {
                int end = start + line.Length;
                bool own = (id.Length > 0 && line.Contains(id, StringComparison.Ordinal)) || line.TrimStart().StartsWith("linkStyle", StringComparison.Ordinal)
                    || (type == "sequence" && line.TrimStart() is ['c', 'r', 'e', ..] or ['d', 'e', 's', ..]) || line.Contains("e1@{", StringComparison.Ordinal) || (target is Element { Kind: not "group" } && line.Contains("namespace ", StringComparison.Ordinal)) || (type == "class" && !moves && target is Element && line.Trim() == "}")
                    || places.Exists(place => place.Start < end && start < place.End);
                start = end + 1;
                if (own && !group)
                    continue;
                string kept = line.Trim();
                if (places.Count > 1 && places.FindIndex(1, place => place.Start < end && end - line.Length < place.End) > 0)
                    continue;
                if (target is null && (kept.StartsWith("direction ", StringComparison.Ordinal) || kept.Contains("theme", StringComparison.Ordinal) || (end > _model.Diagram.Span.Start && end - line.Length <= _model.Diagram.Span.Start)))
                    continue;
                if (kept.Length == 0 || (own && (kept is "end" or "}" or "--" || kept.StartsWith("direction", StringComparison.Ordinal) || (places[0].Start >= end - line.Length && places[0].Start <= end) || line.Contains(id, StringComparison.Ordinal))))
                    continue;
                int found = moves || group ? Array.FindIndex(after, other => other.Trim() == kept) : Array.IndexOf(after, line, next);
                if (found < 0 && !(target is null && Array.TrueForAll(line.Split(';'), part => changed.Contains(part.Trim(), StringComparison.Ordinal))))
                    return $"lost: {line}";
                if (found >= 0 && !moves && !group)
                    next = found + 1;
            }
            return null;
        }

        private static string Difference(string old, string changed) {
            var gone = new List<string>(old.Split('\n'));
            var come = new List<string>();
            foreach (string line in changed.Split('\n')) {
                if (!gone.Remove(line))
                    come.Add(line);
            }
            return string.Join('\n', gone.Take(14).Select(line => "- " + line).Concat(come.Take(14).Select(line => "+ " + line)));
        }
    }
}
