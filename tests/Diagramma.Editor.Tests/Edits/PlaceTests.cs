using Xunit;

namespace Diagramma.Editor.Tests.Edits;

/// <summary>A statement goes into another one, with what is in it.</summary>
public sealed class PlaceTests {
    /// <summary>Which kinds of each type go into which, over every element of the corpus and up to eight places for each; and how many are refused: in C4 the last one in a boundary stays.</summary>
    [Theory]
    [InlineData("architecture", "group>group| service>group|", "")]
    [InlineData("c4", "boundary>boundary| element>boundary|", "24 element in boundary; 10 element in diagram")]
    [InlineData("cynefin", "item>domain", "")]
    [InlineData("gantt", "task>section", "")]
    [InlineData("ishikawa", "cause>cause", "")]
    [InlineData("agentflow", "step>flow|", "")]
    [InlineData("journey", "task>section", "")]
    [InlineData("kanban", "card>column", "")]
    [InlineData("mindmap", "topic>topic", "")]
    [InlineData("timeline", "event>period period>section", "")]
    [InlineData("treemap", "part>part|", "")]
    [InlineData("treeview", "entry>entry|", "")]
    [InlineData("usecase", "element>boundary|", "")]
    public void EveryPlace(string type, string kinds, string refusals) {
        using var editor = new DiagramEditor();
        var can = new SortedSet<string>(StringComparer.Ordinal);
        var refused = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<string> faults = [], samples = [];
        int edits = 0;
        foreach ((string name, string text) in Corpus.Of(type)) {
            foreach (string source in (string[])[text, text.ReplaceLineEndings("\r\n")]) {
                DiagramModel model = editor.Read(source);
                var byId = model.Elements.ToDictionary(element => element.Id);
                foreach (DiagramElement element in model.Elements.Where(element => element.Actions.HasFlag(DiagramElementActions.MoveInto)).Take(40)) {
                    can.Add($"{element.Kind}>{string.Join('|', element.Homes)}");
                    IEnumerable<DiagramElement?> homes = model.Elements.Where(other => other.Actions.HasFlag(DiagramElementActions.AddInside) && element.Homes.Contains(other.Kind) && !IsIn(other, element));
                    if (element.Homes.Contains(""))
                        homes = homes.Prepend(null);
                    foreach (DiagramElement? home in homes.Take(8)) {
                        List<DiagramElement> inside = [.. model.Elements.Where(other => other.Group == home?.Id && other.Id != element.Id && other.Kind == element.Kind)];
                        foreach (DiagramElement? next in type == "architecture" ? (DiagramElement?[])[null] : [null, .. inside.Take(1), .. inside.Skip(1).TakeLast(1)]) {
                            edits++;
                            EditResult result = editor.Apply(source, DiagramEdit.MoveInto(element.Id, home?.Id, next?.Id));
                            if (!result.IsApplied) {
                                string key = $"{element.Kind} in {home?.Kind ?? "diagram"}";
                                refused[key] = refused.GetValueOrDefault(key) + 1;
                                samples.Add($"{key} {name}: {result.Error} {element.Id} <{source.AsSpan(element.Span.Start, Math.Min(50, element.Span.Length))}> into {home?.Id} before {next?.Id}\n{source}");
                                continue;
                            }
                            DiagramModel after = editor.Read(result.Source);
                            DiagramElement? now = after.Elements.FirstOrDefault(other => other.Kind == element.Kind && result.Selection.Start >= other.Span.Start && other.Label == element.Label && (other.LabelSpan.Start == result.Selection.Start || other.Span.Start == result.Selection.Start));
                            if (now is null || after.Elements.FirstOrDefault(other => other.Id == now.Group)?.Label != home?.Label)
                                faults.Add($"{name} {element.Id} into {home?.Id}: not there\n{result.Source}");
                            if (result.Source.ReplaceLineEndings("\n") != result.Source && !source.Contains('\r', StringComparison.Ordinal))
                                faults.Add($"{name} {element.Id}: other line ends");
                            // Nothing but white space comes or goes.
                            if (type != "architecture" && Letters(result.Source) != Letters(source))
                                faults.Add($"{name} {element.Id} into {home?.Id}: other letters\n{result.Source}");
                        }
                    }
                }

                bool IsIn(DiagramElement? other, DiagramElement element) {
                    for (; other is not null; other = other.Group is null ? null : byId[other.Group]) {
                        if (other.Id == element.Id)
                            return true;
                    }
                    return false;
                }
            }
        }
        Assert.True(edits > 0);
        Assert.True(faults.Count == 0, $"{faults.Count} of {edits}\n" + string.Join("\n", faults.Take(4)));
        string found = string.Join(" ", can), missed = string.Join("; ", refused.Select(entry => $"{entry.Value} {entry.Key}"));
        Assert.True((found, missed) == (kinds, refusals), $"@@[InlineData(\"{type}\", \"{found}\", \"{missed}\")]\n{edits} edits\n" + string.Join("\n", samples.Where((_, i) => i % 7 == 0).Take(4)));

        static string Letters(string source) {
            return string.Concat(source.Where(letter => !char.IsWhiteSpace(letter)).Order());
        }
    }

    [Theory]
    [InlineData("kanban\n  todo[Todo]\n    %% kept\n    a[One]@{ assigned: me }\n    b[Two]\n  done[Done]\n", "One", "Done", null, "kanban\n  todo[Todo]\n    b[Two]\n  done[Done]\n    %% kept\n    a[One]@{ assigned: me }\n")]
    [InlineData("kanban\n  todo[Todo]\n    a[One]\n    b[Two]\n  done[Done]\n    c[Three]", "Three", "Todo", "Two", "kanban\n  todo[Todo]\n    a[One]\n    c[Three]\n    b[Two]\n  done[Done]")]
    [InlineData("kanban\n  todo[Todo]\n    a[One]\n    b[Two]\n    c[Three]\n", "Three", "Todo", "One", "kanban\n  todo[Todo]\n    c[Three]\n    a[One]\n    b[Two]\n")]
    [InlineData("mindmap\n  root((R))\n    A\n      ::icon(fa fa-x)\n      A1\n        deep\n    B\n", "A1", "B", null, "mindmap\n  root((R))\n    A\n      ::icon(fa fa-x)\n    B\n      A1\n        deep\n")]
    [InlineData("mindmap\n  root((R))\n    A\n      A1\n    B\n", "A1", "R", "A", "mindmap\n  root((R))\n    A1\n    A\n    B\n")]
    [InlineData("treeView-beta\n  a\n    b.txt\n  c\n", "c", "a", "b.txt", "treeView-beta\n  a\n    c\n    b.txt\n")]
    [InlineData("treeView-beta\n  a/\n    b.txt\n  c/\n", "b.txt", null, null, "treeView-beta\n  a/\n  c/\n  b.txt\n")]
    [InlineData("treemap-beta\n\"S\"\n    \"L\": 6\n    \"M\": 7\n\"T\"\n    \"U\": 5\n", "L", "T", null, "treemap-beta\n\"S\"\n    \"M\": 7\n\"T\"\n    \"U\": 5\n    \"L\": 6\n")]
    [InlineData("ishikawa-beta\n  Bad\n    M1\n      x\n    M2\n", "x", "M2", null, "ishikawa-beta\n  Bad\n    M1\n    M2\n      x\n")]
    [InlineData("timeline\n  2002 : A : B\n  2003 : C\n", "B", "2003", null, "timeline\n  2002 : A\n  2003 : C : B\n")]
    [InlineData("timeline\n  2002 : A : B\n  2003 : C\n", "B", "2002", "A", "timeline\n  2002 : B : A\n  2003 : C\n")]
    [InlineData("timeline\n  section S1\n    2002 : A\n         : B\n    2003 : C\n  section S2\n    2004 : D\n", "2002", "S2", null, "timeline\n  section S1\n    2003 : C\n  section S2\n    2004 : D\n    2002 : A\n         : B\n")]
    [InlineData("journey\n  section S1\n    W: 2: Me\n    X: 3: Me\n  section S2\n", "W", "S2", null, "journey\n  section S1\n    X: 3: Me\n  section S2\n    W: 2: Me\n")]
    [InlineData("gantt\n  section A\n    x :2026-01-01, 1d\n    y :2026-01-04, 1d\n  section B\n    z :1d\n", "x", "B", "z", "gantt\n  section A\n    y :2026-01-04, 1d\n  section B\n    x :2026-01-01, 1d\n    z :1d\n")]
    [InlineData("C4Context\n  Boundary(b, \"B\") {\n    System(s, \"S\")\n  }\n  System(t, \"T\")\n", "T", "B", null, "C4Context\n  Boundary(b, \"B\") {\n    System(s, \"S\")\n    System(t, \"T\")\n  }\n")]
    [InlineData("architecture-beta\n  group g(cloud)[G]\n  group h(cloud)[H]\n  service a(server)[A] in g\n  service b(server)[B]\n", "A", "H", null, "architecture-beta\n  group g(cloud)[G]\n  group h(cloud)[H]\n  service a(server)[A] in h\n  service b(server)[B]\n")]
    [InlineData("block-beta\n  columns 2\n  a[\"A\"] b[\"B\"]\n  block:g:2\n    c[\"C\"]\n  end\n", "A", "g", null, "block-beta\n  columns 2\n  b[\"B\"]\n  block:g:2\n    c[\"C\"]\n    a[\"A\"]\n  end\n")]
    [InlineData("usecase-beta\n  u(\"U\")\n  systemBoundary b[\"B\"]\n    v(\"V\")\n  end\n", "U", "B", "V", "usecase-beta\n  systemBoundary b[\"B\"]\n    u(\"U\")\n    v(\"V\")\n  end\n")]
    [InlineData("architecture-beta\n  group g(cloud)[G]\n  service a(server)[A] in g\n", "A", null, null, "architecture-beta\n  group g(cloud)[G]\n  service a(server)[A]\n")]
    [InlineData("agentflow-beta\n  flow a[\"A\"]\n    s[\"One\"]@{ shape: task }\n    t[\"Two\"]\n    s --> t\n  end\n  flow b[\"B\"]\n    u[\"Three\"]\n  end\n  t --> u\n", "One", "B", null, "agentflow-beta\n  flow a[\"A\"]\n    t[\"Two\"]\n  end\n  flow b[\"B\"]\n    u[\"Three\"]\n    s[\"One\"]@{ shape: task }\n  end\n  t --> u\n  s --> t\n")]
    [InlineData("agentflow-beta\n  flow a[\"A\"]\n    s[\"One\"]@{ shape: task }\n    t[\"Two\"]\n    s --> t\n  end\n  flow b[\"B\"]\n    u[\"Three\"]\n  end\n  t --> u\n", "Three", "A", "Two", "agentflow-beta\n  flow a[\"A\"]\n    s[\"One\"]@{ shape: task }\n    u[\"Three\"]\n    t[\"Two\"]\n    s --> t\n  end\n  flow b[\"B\"]\n  end\n  t --> u\n")]
    [InlineData("agentflow-beta\n  flow a[\"A\"]\n    s[\"One\"]\n    t[\"Two\"]\n  end\n  s --> t", "One", null, null, "agentflow-beta\n  flow a[\"A\"]\n    t[\"Two\"]\n  end\n  s[\"One\"]\n  s --> t")]
    public void OnePlace(string source, string label, string? parent, string? before, string expected) {
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read(source);
        string? Id(string? of) {
            return of is null ? null : model.Elements.First(element => element.Label == of).Id;
        }

        EditResult result = editor.Apply(source, DiagramEdit.MoveInto(Id(label)!, Id(parent), Id(before)));
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Source);
    }

    [Fact]
    public void WhatCannotBe_IsSaid() {
        const string Source = "mindmap\n  root((R))\n    A\n      A1\n    B\n";
        using var editor = new DiagramEditor();
        IReadOnlyList<DiagramElement> all = editor.Read(Source).Elements;
        Assert.Equal("This cannot go into itself.", editor.Apply(Source, DiagramEdit.MoveInto(all[1].Id, all[2].Id)).Error);
        Assert.Equal("This has to stand in another.", editor.Apply(Source, DiagramEdit.MoveInto(all[1].Id, null)).Error);
        Assert.Equal("What it goes before stands somewhere else.", editor.Apply(Source, DiagramEdit.MoveInto(all[2].Id, all[3].Id, all[1].Id)).Error);
        Assert.Equal("The diagram has no such element.", editor.Apply(Source, DiagramEdit.MoveInto("topic@999", all[0].Id)).Error);
        Assert.DoesNotContain(DiagramElementActions.MoveInto, all.Take(1).Select(element => element.Actions & DiagramElementActions.MoveInto));
    }
}
