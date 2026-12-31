using Xunit;

namespace Diagramma.Editor.Tests.Suggestions;

/// <summary>What the left bar offers for the types whose elements are their statements, and their links.</summary>
public sealed class OfferTests {
    /// <summary>The first line of each type, and what has to be there before the rest can be added.</summary>
    [Theory]
    [InlineData("architecture-beta", "")]
    [InlineData("block-beta", "")]
    [InlineData("requirementDiagram", "")]
    [InlineData("C4Context", "")]
    [InlineData("usecase-beta", "")]
    [InlineData("agentflow-beta", "")]
    [InlineData("eventmodeling", "")]
    [InlineData("wardley-beta", "")]
    [InlineData("sankey-beta", "")]
    [InlineData("cynefin-beta", "complex")]
    [InlineData("gitGraph", "commit branch commit")]
    [InlineData("gantt", "")]
    [InlineData("zenuml", "")]
    [InlineData("mindmap", "root")]
    [InlineData("kanban", "column")]
    [InlineData("timeline", "period")]
    [InlineData("journey", "")]
    [InlineData("ishikawa-beta", "problem")]
    [InlineData("treeView-beta", "")]
    [InlineData("treemap-beta", "")]
    [InlineData("pie", "")]
    [InlineData("quadrantChart", "")]
    [InlineData("xychart-beta", "")]
    [InlineData("radar-beta", "")]
    [InlineData("packet-beta", "")]
    [InlineData("venn-beta", "set set")]
    [InlineData("railroad-ebnf-beta", "")]
    [InlineData("railroad-beta", "")]
    public void EveryOffer_AddsToAnEmptyDrawing(string header, string first) {
        using var editor = new DiagramEditor();
        List<string> faults = [];
        int texts = 0;
        foreach (string eol in (string[])["\n", "\r\n"]) {
            string source = header + eol;
            foreach (string kind in first.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                source = Added(source, kind) ?? source;
            DiagramModel model = editor.Read(source);
            Assert.True(model.IsEditable, header);
            Assert.NotEmpty(model.ElementKinds);
            string all = source;
            foreach (DiagramKind kind in model.ElementKinds) {
                if (first.Split(' ').Contains(kind.Id) && kind.Id is not ("column" or "set" or "period" or "commit" or "branch"))
                    continue;
                Added(source, kind.Id);
                all = kind.Id is "root" or "problem" ? all : Added(all, kind.Id) ?? all;
            }
        }
        Assert.True(faults.Count == 0, "@@ " + string.Join("\n@@ ", faults));

        string? Added(string source, string kind) {
            DiagramModel before = editor.Read(source);
            EditResult result = editor.Apply(source, DiagramEdit.Add($"New \"one\" {++texts}", kind));
            if (!result.IsApplied) {
                faults.Add($"{kind}: {result.Error}\n{source}");
                return null;
            }
            if (editor.Read(result.Source).Elements.Count <= before.Elements.Count || (!result.Source.StartsWith(source.TrimEnd(), StringComparison.Ordinal) && header != "zenuml"))
                faults.Add($"{kind} is not at the end:\n{result.Source}");
            return result.Source;
        }
    }

    /// <summary>
    /// Every pair of the corpus that can be linked is; every link takes each kind, a text, a turn and goes. What is refused has a reason: a use case
    /// includes only another one, a sankey has no way back, a chain is one statement, and requirements and events have no text on a link.
    /// </summary>
    [Theory]
    [InlineData("architecture", "")]
    [InlineData("block", "")]
    [InlineData("requirement", "18 label")]
    [InlineData("c4", "")]
    [InlineData("usecase", "6 connect --|>; 6 connect back --|>; 12 connect back extend; 12 connect back include; 12 connect extend; 12 connect include; 16 kind --|>; 16 kind extend; 16 kind include")]
    [InlineData("agentflow", "6 delete; 38 reverse")]
    [InlineData("eventmodeling", "14 label; 12 reverse")]
    [InlineData("wardley", "")]
    [InlineData("sankey", "24 connect back flow; 6 connect flow; 8 reverse")]
    [InlineData("cynefin", "")]
    [InlineData("zenuml", "8 delete; 14 reverse")]
    public void EveryLink(string type, string expected) {
        using var editor = new DiagramEditor();
        var refused = new SortedDictionary<string, int>(StringComparer.Ordinal);
        List<string> samples = [];
        int edits = 0;
        foreach ((string name, string text) in Corpus.Of(type)) {
            foreach (string source in (string[])[text, text.ReplaceLineEndings("\r\n")]) {
                DiagramModel model = editor.Read(source);
                DiagramElement[] ends = [.. model.Elements.Where(element => element.Actions.HasFlag(DiagramElementActions.Connect))];
                for (int i = 0; i + 1 < ends.Length; i++) {
                    foreach (DiagramKind kind in model.LinkKinds) {
                        Try("connect " + kind.Id, DiagramEdit.Connect(ends[i].Id, ends[i + 1].Id, kind.Id), now => now.Links.Count == model.Links.Count + 1);
                        if (type != "eventmodeling")
                            Try("connect back " + kind.Id, DiagramEdit.Connect(ends[i + 1].Id, ends[i].Id, kind.Id), now => now.Links.Count == model.Links.Count + 1);
                    }
                }
                foreach (DiagramLink link in model.Links) {
                    foreach (DiagramKind kind in model.LinkKinds)
                        Try("kind " + kind.Id, DiagramEdit.ChangeLinkKind(link.Index, kind.Id), now => now.Links[link.Index].Kind == kind.Id);
                    string label = type == "sankey" ? "42" : "New \"text\"";
                    Try("label", DiagramEdit.RenameLink(link.Index, label), now => now.Links[link.Index].Label == label);
                    Try("reverse", DiagramEdit.ReverseLink(link.Index), now => now.Links.Count == model.Links.Count);
                    Try("delete", DiagramEdit.DeleteLink(link.Index), now => now.Links.Count == model.Links.Count - 1);
                }

                void Try(string op, DiagramEdit edit, Func<DiagramModel, bool> isDone) {
                    edits++;
                    EditResult result = editor.Apply(source, edit);
                    string? fault = !result.IsApplied ? result.Error : isDone(editor.Read(result.Source)) ? null : "not as asked:\n" + result.Source;
                    if (fault is null)
                        return;
                    refused[op] = refused.GetValueOrDefault(op) + 1;
                    if (refused[op] == 1)
                        samples.Add($"{op} in {name}: {fault}");
                }
            }
        }
        Assert.True(edits > 0);
        string found = string.Join("; ", refused.Select(pair => $"{pair.Value} {pair.Key}"));
        Assert.True(expected == found, $"@@ {type} of {edits}: {found}\n{string.Join("\n", samples)}");
    }
}
