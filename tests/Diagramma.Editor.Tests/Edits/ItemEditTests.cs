using Diagramma.Mermaid.Syntax;
using Xunit;

namespace Diagramma.Editor.Tests.Edits;

/// <summary>The types whose elements are their statements: every edit that each says it takes, over every element of the corpus.</summary>
[Collection(TimedTests.Name)]
public sealed class ItemEditTests {
    private static readonly string[] Labels = ["New name", "a \"b\" (c) [d]", "x: y; #1 & <i>", "50% {of} |it|", "end"];

    /// <summary>What each type has, by kind of statement: r(ename), d(elete), a(dd after), m(ove); and how many edits of the corpus are refused.</summary>
    [Theory]
    [InlineData("agentflow", "flow:rda link:r step:rm", "2 delete flow")]
    [InlineData("architecture", "group:rdam junction:dam link:rdm service:rdam", "")]
    [InlineData("block", "block:rdam link:rd space:dam", "")]
    [InlineData("c4", "boundary:rdam element:rdam link:rdm", "6 delete element")]
    [InlineData("cynefin", "domain:da item:rdam link:rdm", "")]
    [InlineData("eventmodeling", "frame:rda", "")]
    [InlineData("gantt", "section:rdam task:rdam", "")]
    [InlineData("git", "branch:rda checkout:a cherry-pick:da commit:rdam merge:da", "4 delete branch; 20 delete commit")]
    [InlineData("ishikawa", "cause:rdam", "")]
    [InlineData("journey", "section:rdam task:rdam", "")]
    [InlineData("json", "member:rdam value:rdam", "4 add member Brand new; 46 delete member; 4 delete value; 22 move member; 2 move value; 4 rename member 50% {of} |it|; 4 rename member a \"b\" (c) [d]; 4 rename member x: y; #1 & <i>")]
    [InlineData("kanban", "card:rdam column:rdam", "")]
    [InlineData("mindmap", "topic:rdam", "")]
    [InlineData("packet", "field:rdam", "")]
    [InlineData("pie", "slice:rdam", "")]
    [InlineData("quadrant", "axis:rd point:rdam quadrant:rd", "")]
    [InlineData("radar", "axis:r curve:rdam value:r", "")]
    [InlineData("railroad", "rule:rdam symbol:r", "")]
    [InlineData("requirement", "link:dm requirement:rdam", "")]
    [InlineData("sankey", "link:rdm node:rda", "")]
    [InlineData("timeline", "event:rdam period:rdam section:rdam", "")]
    [InlineData("treemap", "part:rdam", "")]
    [InlineData("treeview", "entry:rdam", "")]
    [InlineData("usecase", "boundary:rda element:rdam link:rdm", "")]
    [InlineData("venn", "name:r set:rdam text:rd union:rdam", "")]
    [InlineData("wardley", "component:rdam evolve:d link:rdm", "")]
    [InlineData("xychart", "axis:r category:r series:rdam value:r", "10 delete series")]
    [InlineData("zenuml", "message:rdm participant:rdam", "8 delete participant")]
    public void EveryEdit(string type, string operations, string refusals) {
        using var editor = new DiagramEditor();
        var can = new SortedDictionary<string, DiagramElementActions>(StringComparer.Ordinal);
        var refused = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<string> faults = [], samples = [];
        int edits = 0;
        foreach ((string name, string text) in Corpus.Of(type)) {
            foreach (string source in (string[])[text, text.ReplaceLineEndings("\r\n")]) {
                DiagramModel model = editor.Read(source);
                Assert.False(model.HasLinks);
                foreach (DiagramElement element in model.Elements) {
                    can[element.Kind] = can.GetValueOrDefault(element.Kind) | element.Actions;
                    if (element.Actions.HasFlag(DiagramElementActions.Rename)) {
                        // A value takes a number, and says so.
                        foreach (string label in ItemEdit.IsNumber(type, element.Kind) ? ["42", "7.5"] : Labels)
                            Try("rename", DiagramEdit.Rename(element.Id, label), label);
                    }
                    if (element.Actions.HasFlag(DiagramElementActions.AddAfter))
                        Try("add", DiagramEdit.AddAfter(element.Id, "Brand new"), "Brand new");
                    if (element.Actions.HasFlag(DiagramElementActions.Delete))
                        Try("delete", DiagramEdit.Delete(element.Id), null);
                    if (element.Actions.HasFlag(DiagramElementActions.MoveUp) && Try("move", DiagramEdit.MoveUp(element.Id), null) is { } moved) {
                        // The one that was before it is now behind it, and back again nothing has changed.
                        DiagramElement? now = editor.Read(moved.Source).Elements.FirstOrDefault(other => other.Kind == element.Kind && other.Span.Start == moved.Selection.Start);
                        if (now is not null && editor.Apply(moved.Source, DiagramEdit.MoveDown(now.Id)) is { IsApplied: true } back && back.Source != source && !source.Contains("%%", StringComparison.Ordinal))
                            faults.Add($"{name} {element.Id} moved up and down:\n{back.Source}");
                    }

                    EditResult? Try(string op, DiagramEdit edit, string? label) {
                        edits++;
                        EditResult result = editor.Apply(source, edit);
                        if (!result.IsApplied) {
                            string key = $"{op} {element.Kind}{(label is null ? "" : " " + label)}";
                            refused[key] = refused.GetValueOrDefault(key) + 1;
                            samples.Add($"{key} in {name}: {result.Error} {source.AsSpan(element.Span.Start, Math.Min(60, element.Span.Length))}");
                            return null;
                        }
                        if (result.Source == source && element.Label != label && op != "move")
                            faults.Add($"{name} {op} {element.Id}: nothing changed");
                        if (result.Source.ReplaceLineEndings("\n") != result.Source && !source.Contains('\r', StringComparison.Ordinal))
                            faults.Add($"{name} {op} {element.Id}: other line ends");
                        foreach (string line in source.Split('\n')) {
                            if (line.AsSpan().TrimStart().StartsWith("%%", StringComparison.Ordinal) && op != "delete" && !result.Source.Contains(line.Trim(), StringComparison.Ordinal))
                                faults.Add($"{name} {op} {element.Id}: a comment went");
                        }
                        return result;
                    }
                }
            }
        }
        Assert.True(edits > 0);
        Assert.True(faults.Count == 0, $"{faults.Count} of {edits}\n" + string.Join("\n", faults.Take(6)));
        string found = string.Join(" ", can.Select(kind => $"{kind.Key}:{Letters(kind.Value)}")), missed = string.Join("; ", refused.Select(entry => $"{entry.Value} {entry.Key}"));
        Assert.True((found, missed) == (operations, refusals), $"@@[InlineData(\"{type}\", \"{found}\", \"{missed.Replace("\"", "\\\"", StringComparison.Ordinal)}\")]\n{edits} edits\n" + string.Join("\n", samples.Where((_, i) => i % 7 == 0).Take(9)));
    }

    public static TheoryData<string, string, string> Many() => new() {
        { "architecture", "architecture-beta\n", "service s{0}(server)[Service {0}]\n" },
        { "architecture edges", "architecture-beta\nservice a(server)[A]\n", "service s{0}(server)[S]\ns{0}:R -- L:a\n" },
        { "c4", "C4Context\n", "System(s{0}, \"System {0}\")\nRel(s0, s{0}, \"uses\")\n" },
        { "eventmodeling", "eventmodeling\ntf 1 ui A\n", "tf {1} cmd A{0} ->> 1\n" },
        { "git", "gitGraph\n", "commit id: \"c{0}\"\n" },
        { "git branches", "gitGraph\ncommit\n", "branch b{0}\ncommit\ncheckout main\n" },
        { "json", "json\n[0", ",{0}\n" },
        { "json line", "json\n[0", ",{0}" },
        { "yaml", "yaml\n", "k{0}: v\n" },
        { "mindmap", "mindmap\n  root\n", "    New{0}\n" },
        { "packet", "packet\n", "+1: \"New{0}\"\n" },
        { "packet places", "packet\n", "{0}: \"New\"\n" },
        { "pie", "pie\n", "\"s{0}\": 1\n" },
        { "radar", "radar-beta\naxis a, b, c\n", "curve c{0}[\"c\"]{{1, 2, 3}}\n" },
        { "railroad", "railroad-ebnf-beta\n", "r{0} = r0 ;\n" },
        { "requirement", "requirementDiagram\nelement e {{\n}}\n", "element e{0} {{\n}}\ne - copies -> e{0}\n" },
        { "sankey", "sankey-beta\n", "a,b{0},1\n" },
        { "timeline", "timeline\n", "2000 : e{0} : f\n" },
        { "timeline line", "timeline\n2000", " : e{0}" },
        { "treeview", "treeView-beta\n", "New{0}\n" },
        { "usecase", "usecase-beta\n", "a --> b{0}\n" },
        { "usecase actors", "usecase-beta\nactor x", ", a{0}" },
        { "venn", "venn-beta\nset A\n", "set B{0}\nunion A,B{0}\n" },
        { "wardley", "wardley-beta\n", "component c{0} [0.5, 0.5]\nc0 -> c{0}\n" },
        { "zenuml", "zenuml\n", "A->B{0}.m()\n" },
        { "zenuml declared", "zenuml\n", "P{0}\n" },
    };

    /// <summary>As long as a source may be, and then fifty thousand statements: the time grows with the text, not with its square.</summary>
    [Theory]
    [MemberData(nameof(Many))]
    public void ManyStatements_AreEditedInTime(string name, string start, string line) {
        ArgumentNullException.ThrowIfNull(name);
        var slow = new List<string>();
        foreach (int count in (int[])[2_000, 50_000]) {
            var text = new System.Text.StringBuilder(start.Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal));
            for (int i = 0; i < count; i++)
                text.Append(System.Globalization.CultureInfo.InvariantCulture, $"{string.Format(System.Globalization.CultureInfo.InvariantCulture, line, i, i + 2)}");
            string source = text.Append(name.StartsWith("json", StringComparison.Ordinal) ? "]" : "").ToString();
            int elements = new SourceModel(Corpus.Parse(source)).Elements.Count;
            Assert.True(elements > Math.Min(count / 2, 900), $"{name} {elements}");
            foreach (string op in (string[])["rename", "addAfter", "delete", "moveUp"]) {
                foreach (int at in count == 2_000 ? (int[])[0, elements / 2, elements - 1] : [0]) {
                    double ms = Run(source, op, at);
                    double limit = count == 2_000 ? 300 : 3_000;
                    // Once more, for a machine that was busy.
                    if (ms > limit && Run(source, op, at) is var again && again > limit)
                        slow.Add($"{name} {source.Length} {op} {at} of {elements}: {again:F0} ms");
                }
            }
        }
        Assert.True(slow.Count == 0, string.Join('\n', slow));

        static double Run(string source, string op, int at) {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            var model = new SourceModel(Corpus.Parse(source));
            try {
                ItemEdit.Run(model, new(op) { Id = model.Elements[at].Id, Label = "New" }, Corpus.Parse, document => document.Diagnostics.Length);
            }
            catch (EditException) {
            }
            return System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        }
    }

    private static readonly string[] Odd = ["\ud800", "a\0b", "\"", "\"\"\"", "`", "'", "\\", "%%", "%%{init: {", "---\n", "\u2028", "\r", ";", "#", "#quot;", "<br", "</svg><script>", "@{", ":::", "|", "{", "}", "[*]", "😀", "a\nb", " "];

    /// <summary>Text that is syntax somewhere: it is written so that it reads as it was typed, or refused, and nothing throws.</summary>
    /// <summary>What stands between two of a kind stays where it is, and a step that a link names first has no place of its own.</summary>
    [Theory]
    [InlineData("usecase-beta\n  systemBoundary a[\"A\"]\n    u(\"U\")\n  end\n  X --> u\n  systemBoundary b[\"B\"]\n    v(\"V\")\n  end\n", "A",
        "usecase-beta\n  systemBoundary b[\"B\"]\n    v(\"V\")\n  end\n  X --> u\n  systemBoundary a[\"A\"]\n    u(\"U\")\n  end\n")]
    [InlineData("agentflow-beta\n  flow a[\"A\"]\n    s[\"S\"]\n  end\n  s --> t\n  %% kept\n  flow b[\"B\"]\n    u[\"U\"]\n  end\n", "A",
        "agentflow-beta\n  %% kept\n  flow b[\"B\"]\n    u[\"U\"]\n  end\n  s --> t\n  flow a[\"A\"]\n    s[\"S\"]\n  end\n")]
    [InlineData("agentflow-beta\n  s[\"A ] b\"]@{ shape: task }\n  connector c\n  s --> x\n  t([\"B\"]):::k\n", "A ] b", "agentflow-beta\n  connector c\n  s[\"A ] b\"]@{ shape: task }\n  s --> x\n  t([\"B\"]):::k\n")]
    [InlineData("agentflow-beta\n  s[\"A\"] --> t[\"B\"]\n  u[\"C\"]\n", "A", null)]
    public void MoveDown_ChangesPlacesWithTheNextOfItsKind(string source, string label, string? expected) {
        using var editor = new DiagramEditor();
        DiagramElement element = editor.Read(source).Elements.First(element => element.Label == label);
        Assert.Equal(expected is not null, element.Actions.HasFlag(DiagramElementActions.MoveDown));
        if (expected is null)
            return;
        EditResult result = editor.Apply(source, DiagramEdit.MoveDown(element.Id));
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Source);
    }

    [Theory]
    [InlineData("block-beta\n  block:g:2\n    a\n  end\n  g --> b\n", "g", "block-beta\n  block:g[\"New (1)\"]:2\n    a\n  end\n  g --> b\n")]
    [InlineData("block-beta\n  block:g[\"Old\"]\n    a\n  end\n", "Old", "block-beta\n  block:g[\"New (1)\"]\n    a\n  end\n")]
    public void Rename_NamesAGroupOfBlocks(string source, string label, string expected) {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(source, DiagramEdit.Rename(editor.Read(source).Elements.First(element => element.Label == label).Id, "New (1)"));
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Source);
    }

    [Fact]
    public void OddText_ReadsBackOrIsRefused() {
        using var editor = new DiagramEditor();
        foreach (string type in Corpus.All.Select(entry => entry.Type).Distinct()) {
            (_, string source) = Corpus.Of(type).First();
            DiagramModel model = editor.Read(source);
            if (model.HasLinks || model.Elements.Count == 0)
                continue;
            int middle = source.IndexOf('\n', source.Length / 2);
            foreach (string odd in Odd) {
                foreach (DiagramElement element in model.Elements.Take(12)) {
                    foreach (DiagramEdit edit in (DiagramEdit[])[DiagramEdit.Rename(element.Id, odd), DiagramEdit.AddAfter(element.Id, odd)]) {
                        EditResult result = editor.Apply(source, edit);
                        Assert.True(result.IsApplied ? result.Error is null : result.Source == source && result.Error!.Length > 0, type);
                    }
                }
                foreach (string whole in (string[])[odd + source, source + odd, middle < 0 ? odd : source.Insert(middle, odd)]) {
                    foreach (DiagramElement element in editor.Read(whole).Elements.Take(12)) {
                        foreach (DiagramEdit edit in (DiagramEdit[])[DiagramEdit.Rename(element.Id, "New"), DiagramEdit.AddAfter(element.Id, "New"), DiagramEdit.Delete(element.Id), DiagramEdit.MoveUp(element.Id), DiagramEdit.MoveDown(element.Id)])
                            Assert.NotEqual("This change cannot be made here.", editor.Apply(whole, edit).Error);
                    }
                }
            }
        }
    }

    private static string Letters(DiagramElementActions actions) =>
        (actions.HasFlag(DiagramElementActions.Rename) ? "r" : "") + (actions.HasFlag(DiagramElementActions.Delete) ? "d" : "") + (actions.HasFlag(DiagramElementActions.AddAfter) ? "a" : "")
        + ((actions & (DiagramElementActions.MoveUp | DiagramElementActions.MoveDown)) != 0 ? "m" : "");
}
