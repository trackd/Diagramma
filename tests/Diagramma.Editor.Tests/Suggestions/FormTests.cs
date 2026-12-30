using Xunit;

namespace Diagramma.Editor.Tests.Suggestions;

/// <summary>What an element is changes where it stands: its shape, icon, macro, keyword or tag.</summary>
public sealed class FormTests {
    /// <summary>Every element of the corpus becomes everything that it can be, and back; and how many are refused.</summary>
    [Theory]
    [InlineData("agentflow", "10 step: Mermaid cannot read this here.")]
    [InlineData("architecture", "")]
    [InlineData("block", "")]
    [InlineData("c4", "272 element: This has a technology, which only a container or a component has: take it out first.")]
    [InlineData("eventmodeling", "")]
    [InlineData("gantt", "")]
    [InlineData("git", "")]
    [InlineData("mindmap", "")]
    [InlineData("requirement", "60 requirement: A requirement has no type and no document: take its lines out first.; 16 requirement: An element has no risk, text or method: take its lines out first.")]
    [InlineData("xychart", "")]
    public void EveryForm(string type, string refusals) {
        using var editor = new DiagramEditor();
        var refused = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<string> faults = [], samples = [];
        int edits = 0;
        foreach ((string name, string text) in Corpus.Of(type)) {
            foreach (string source in (string[])[text, text.ReplaceLineEndings("\r\n")]) {
                foreach (DiagramElement element in editor.Read(source).Elements.Where(element => element.Actions.HasFlag(DiagramElementActions.ChangeKind)).Take(30)) {
                    Assert.True(element.Forms.Count > 1 && element.Form is not null);
                    foreach (DiagramKind form in element.Forms.Where(form => form.Id != element.Form)) {
                        edits++;
                        EditResult result = editor.Apply(source, DiagramEdit.ChangeKind(element.Id, form.Id));
                        if (!result.IsApplied) {
                            string key = $"{element.Kind}: {result.Error}";
                            refused[key] = refused.GetValueOrDefault(key) + 1;
                            samples.Add($"{name} {element.Id} {element.Form} to {form.Id}: {result.Error} <{source.AsSpan(element.Span.Start, Math.Min(90, element.Span.Length))}>");
                            continue;
                        }
                        if (editor.Read(result.Source).Elements.Any(other => other.Label == element.Label && other.Form == form.Id) is false)
                            faults.Add($"{name} {element.Id} to {form.Id}\n{result.Source}");
                        // One place changes: all lines but its own stay.
                        string[] was = source.Split('\n'), now = result.Source.Split('\n');
                        if (type == "agentflow" && now.Length == was.Length + 1 && was.All(now.Contains))
                            continue;
                        if (was.Length != now.Length || was.Where((line, i) => line != now[i]).Count() > 1)
                            faults.Add($"{name} {element.Id} to {form.Id}: other lines\n{result.Source}");
                    }
                }
            }
        }
        Assert.True(edits > 0);
        Assert.True(faults.Count == 0, $"{faults.Count} of {edits}\n" + string.Join("\n", faults.Take(3)));
        string missed = string.Join("; ", refused.Select(entry => $"{entry.Value} {entry.Key}"));
        Assert.True(missed == refusals, $"@@[InlineData(\"{type}\", \"{missed}\")] of {edits}\n" + string.Join("\n", samples.Where((_, i) => i % 11 == 0).Take(5)));
    }

    [Theory]
    [InlineData("block-beta\n  a[\"A\"] b\n", "A", "cyl", "block-beta\n  a[(\"A\")] b\n")]
    [InlineData("block-beta\n  a[/\"A\"\\]:2 b\n", "A", "circle", "block-beta\n  a((\"A\")):2 b\n")]
    [InlineData("block-beta\n  a b\n  a --> b\n", "b", "diam", "block-beta\n  a b{\"b\"}\n  a --> b\n")]
    [InlineData("architecture-beta\n  service s(server)[S]\n", "S", "disk", "architecture-beta\n  service s(disk)[S]\n")]
    [InlineData("architecture-beta\n  service s(logos:aws)[S]\n", "S", "cloud", "architecture-beta\n  service s(cloud)[S]\n")]
    [InlineData("architecture-beta\n  group g[G]\n  service s(server)[S] in g\n", "G", "cloud", "architecture-beta\n  group g(cloud)[G]\n  service s(server)[S] in g\n")]
    [InlineData("requirementDiagram\n  requirement a {\n    id: 1\n  }\n", "a", "designConstraint", "requirementDiagram\n  designConstraint a {\n    id: 1\n  }\n")]
    [InlineData("requirementDiagram\n  requirement a {\n  }\n", "a", "element", "requirementDiagram\n  element a {\n  }\n")]
    [InlineData("C4Context\n  System(s, \"S\", \"Does it\")\n", "S", "ContainerDb", "C4Context\n  ContainerDb(s, \"S\", \"\", \"Does it\")\n")]
    [InlineData("C4Context\n  Container(s, \"S\", \"\", \"Does it\")\n", "S", "Person", "C4Context\n  Person(s, \"S\", \"Does it\")\n")]
    [InlineData("C4Context\n  Container(s, \"S\", \"Go\", \"Does it\")\n", "S", "Component_Ext", "C4Context\n  Component_Ext(s, \"S\", \"Go\", \"Does it\")\n")]
    [InlineData("C4Context\n  Boundary(b, \"B\") {\n    System(s, \"S\")\n  }\n", "B", "System_Boundary", "C4Context\n  System_Boundary(b, \"B\") {\n    System(s, \"S\")\n  }\n")]
    [InlineData("agentflow-beta\n  a[\"A\"]@{ shape: input } --> b[\"B\"]\n", "A", "decision", "agentflow-beta\n  a[\"A\"]@{ shape: decision } --> b[\"B\"]\n")]
    [InlineData("agentflow-beta\n  a[\"A\"] --> b[\"B\"]\n", "B", "tool", "agentflow-beta\n  a[\"A\"] --> b[\"B\"]@{ shape: tool }\n")]
    [InlineData("agentflow-beta\n  a@{ label: \"A } shape: x\", shape: \"input\" }\n", "A } shape: x", "tool", "agentflow-beta\n  a@{ label: \"A } shape: x\", shape: tool }\n")]
    [InlineData("agentflow-beta\n  a@{ label: \"A\" }\n", "A", "tool", "agentflow-beta\n  a@{ shape: tool, label: \"A\" }\n")]
    [InlineData("eventmodeling\n  tf 01 ui Cart\n  tf 02 command Add\n", "Add", "evt", "eventmodeling\n  tf 01 ui Cart\n  tf 02 event Add\n")]
    [InlineData("mindmap\n  root((R))\n    a[One two]\n", "One two", "cloud", "mindmap\n  root((R))\n    a)One two(\n")]
    [InlineData("mindmap\n  root((R))\n    One two\n", "One two", "hex", "mindmap\n  root((R))\n    onetwo1{{One two}}\n")]
    [InlineData("mindmap\n  root((R))\n    a[\"One two\"]\n", "One two", "text", "mindmap\n  root((R))\n    One two\n")]
    [InlineData("xychart-beta\n  bar \"S\" [1, 2]\n", "S", "line", "xychart-beta\n  line \"S\" [1, 2]\n")]
    [InlineData("gantt\n  A :2026-01-01, 1d\n", "A", "milestone", "gantt\n  A :milestone, 2026-01-01, 1d\n")]
    [InlineData("gantt\n  A : crit, done, a1, 2026-01-01, 1d\n", "A", "active", "gantt\n  A : active, a1, 2026-01-01, 1d\n")]
    [InlineData("gantt\n  A :done, a1, 2026-01-01, 1d\n", "A", "task", "gantt\n  A :a1, 2026-01-01, 1d\n")]
    [InlineData("gitGraph\n  commit id: \"a\"\n", "a", "HIGHLIGHT", "gitGraph\n  commit id: \"a\" type: HIGHLIGHT\n")]
    [InlineData("gitGraph\n  commit id: \"a\" type: REVERSE tag: \"v1\"\n", "a", "NORMAL", "gitGraph\n  commit id: \"a\" tag: \"v1\"\n")]
    public void OneForm(string source, string label, string form, string expected) {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(source, DiagramEdit.ChangeKind(editor.Read(source).Elements.First(element => element.Label == label).Id, form));
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Source);
    }

    [Theory]
    [InlineData("C4Context\n  Container(s, \"S\", \"Go\", \"Does it\")\n", "S", "System", "This has a technology, which only a container or a component has: take it out first.")]
    [InlineData("C4Context\n  Boundary(b, \"B\", \"company\") {\n    System(s, \"S\")\n  }\n", "B", "System_Boundary", "What is written behind its name would mean something else there.")]
    [InlineData("requirementDiagram\n  requirement a {\n    risk: high\n  }\n", "a", "element", "An element has no risk, text or method: take its lines out first.")]
    [InlineData("requirementDiagram\n  requirement a {\n  }\n", "a", "square", "This cannot become that.")]
    [InlineData("kanban\n  a[A]\n", "A", "rect", "This cannot become that.")]
    public void WhatCannotBe_IsSaid(string source, string label, string form, string reason) {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(source, DiagramEdit.ChangeKind(editor.Read(source).Elements.First(element => element.Label == label).Id, form));
        Assert.Equal((false, reason), (result.IsApplied, result.Error));
    }
}
