using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Xunit;

namespace Diagramma.Editor.Tests.Suggestions;

public sealed class CompletionTests {
    /// <summary>The suggestions at the <c>¦</c> of a source.</summary>
    private static (CompletionList Found, string[] Texts) At(string marked) {
        marked = marked.ReplaceLineEndings("\n");
        int at = marked.IndexOf('¦', StringComparison.Ordinal);
        using var editor = new DiagramEditor();
        CompletionList found = editor.Complete(marked.Remove(at, 1), at);
        return (found, [.. found.Items.Select(item => item.Text)]);
    }

    [Theory]
    [InlineData("fl¦", "flowchart", "flowchart-elk")]
    [InlineData("SEQ¦", "sequenceDiagram")]
    [InlineData("%% a comment\n\nga¦", "gantt")]
    [InlineData("---\ntitle: x\n---\npi¦", "pie")]
    [InlineData("flowchart ¦\nA --> B", "TB", "TD", "BT", "LR", "RL")]
    [InlineData("flowchart L¦\nA --> B", "LR")]
    [InlineData("flowchart LR\nsubg¦", "subgraph")]
    [InlineData("flowchart LR\nsubgraph x\n  direction ¦\nend", "TB", "TD", "BT", "LR", "RL")]
    [InlineData("flowchart LR\nShop --> Cart\nCart --> Sh¦", "Shop")]
    [InlineData("flowchart LR\nShop[The shop] --> Cart\nCart & S¦", "Shop")]
    [InlineData("flowchart LR\nShop --> Cart\nCart -->|to| S¦", "Shop")]
    [InlineData("flowchart LR\nShop --> Cart\nstyle S¦", "Shop")]
    [InlineData("flowchart LR\nShop --> Cart\nCart -.¦", "-.->", "-.-")]
    [InlineData("flowchart LR\nShop\nShop:::¦\nclassDef hot fill:red", "hot")]
    [InlineData("flowchart LR\nA@{ shape: hourg¦ }", "hourglass")]
    [InlineData("flowchart LR\nA@{ sh¦ }", "shape")]
    [InlineData("flowchart LR\nA[fa:fa-boo¦]", "fa-book", "fa-book-open")]
    [InlineData("sequenceDiagram\nparticipant Anna\nAnna->>A¦", "Anna")]
    [InlineData("sequenceDiagram\nparticipant Anna\nactivate A¦", "Anna")]
    [InlineData("sequenceDiagram\nAnna->¦", "->>")]
    [InlineData("sequenceDiagram\nAnna->>Bo: hi\nBo->>+¦", "Anna", "Bo")]
    [InlineData("erDiagram\nCUSTOMER }¦", "}o--o{", "}|--|{", "}o--||", "}o..o{")]
    [InlineData("stateDiagram-v2\n[*] --> Idle\nIdle --> I¦", "Idle")]
    [InlineData("requirementDiagram\nrequirement a {\nrisk: ¦\n}", "low", "medium", "high")]
    [InlineData("C4Context\nPerson(anna, \"Anna\")\nSystem(shop, \"Shop\")\nRel(anna, s¦", "shop")]
    [InlineData("architecture-beta\nservice db(d¦", "database", "disk")]
    [InlineData("mindmap\n  root\n    ::icon(fa fa-ro¦", "fa-rocket")]
    [InlineData("pie s¦\n\"a\": 1", "showData")]
    [InlineData("gitGraph\ncommit\nbranch dev\ncheckout d¦", "dev")]
    [InlineData("---\nco¦\n---\nflowchart LR\nA", "config")]
    [InlineData("---\nconfig:\n  flowchart:\n    nodeS¦\n---\nflowchart LR\nA", "nodeSpacing")]
    [InlineData("---\nconfig:\n  flowchart:\n    curve: ste¦\n---\nflowchart LR\nA", "step", "stepAfter", "stepBefore")]
    [InlineData("---\nconfig:\n  look: classic\n  theme: for¦\n---\nflowchart LR\nA", "forest")]
    [InlineData("---\nconfig:\n  theme: for¦", "forest")]
    [InlineData("---\nconfig: { flowchart: { nodeSp¦ } }\n---\nflowchart LR\nA", "nodeSpacing")]
    [InlineData("%%{init: {\"theme\": \"for¦\"}}%%\nflowchart LR\nA", "forest")]
    [InlineData("%%{init: {\"flowchart\": {\"nodeSp¦\"}}}%%\nflowchart LR\nA", "nodeSpacing")]
    public void Complete_OffersWhatMayStandThere(string marked, params string[] expected) => Assert.Equal(expected, At(marked).Texts);

    [Theory]
    [InlineData("flowchart LR\nA[Sho¦] --> B\nShop")]
    [InlineData("flowchart LR\nA[\"end su¦\"]")]
    [InlineData("flowchart LR\nShop --> B\n%% S¦")]
    [InlineData("flowchart LR\nShop --> B\nA -->|S¦")]
    [InlineData("sequenceDiagram\nAnna->>Bo: A¦")]
    [InlineData("stateDiagram-v2\nIdle --> Busy: I¦")]
    [InlineData("journey\ntitle My s¦")]
    [InlineData("classDiagram\nclass Shop\nShop : +S¦")]
    [InlineData("---\ntitle: fl¦\n---\nflowchart LR\nA")]
    [InlineData("flowchart LR\nsubgraph¦")]
    [InlineData("json-beta\n{\"a\": t¦")]
    public void Complete_InTextOrWhenDone_IsSilent(string marked) => Assert.Empty(At(marked).Texts);

    [Fact]
    public void Complete_ReplacesTheWordAndSaysWhatItIs() {
        (CompletionList found, _) = At("flowchart LR\nShop[Our shop] --> B\nB --> sh¦");
        Assert.Equal((CompletionKind.Element, "Shop", "Our shop"), (found.Items[0].Kind, found.Items[0].Text, found.Items[0].Name));
        Assert.Equal(2, found.Span.Length);
        Assert.False(found.IsChoice);
        Assert.True(At("flowchart ¦").Found.IsChoice);
        Assert.Equal("nodeSpacing: ", At("---\nconfig:\n  flowchart:\n    nodeS¦\n---\nflowchart LR\nA").Found.Items[0].Insert);
        Assert.Equal("\"theme\": ", At("%%{init: {th¦}}%%\nflowchart LR\nA").Found.Items[0].Insert);
    }

    /// <summary>What is offered comes from the parsers, so each value of a setting is read without a remark.</summary>
    [Fact]
    public void Complete_EveryValueOfASettingIsRead() {
        var wrong = new List<string>();
        using var reader = new MermaidParserContext();
        foreach (MermaidSetting setting in MermaidNames.GetSettings(DiagramType.Flowchart)) {
            foreach (string value in setting.Values) {
                MermaidDocument read = reader.Parse($"---\nconfig:\n  {string.Join(": { ", setting.Key.Split('.'))}: {value}{new string('}', setting.Key.Count('.'))}\n---\nflowchart LR\nA --> B\n");
                _ = MermaidDiagram.TryArrange(read, out _);
                foreach (Diagnostic diagnostic in read.Diagnostics)
                    wrong.Add($"{setting.Key}: {value}: {diagnostic.Message}");
            }
        }
        Assert.Equal("", string.Join('\n', wrong));
    }

    [Fact]
    public void Complete_WordsBeforeAnIdAreKeywords() {
        var known = new HashSet<string>(Enum.GetValues<DiagramType>().SelectMany(MermaidNames.GetKeywords), StringComparer.Ordinal);
        foreach (string word in Completer.BeforeIds)
            Assert.True(known.Contains(word), word);
    }

    [Theory]
    [InlineData("flowchart LR\nA¦[A and A] --> B\nB -->|A| A\nstyle A fill:red\nclick A \"https://a.test/A\"\n%% A\nA1 --> A", "Shop", "flowchart LR\nShop[A and A] --> B\nB -->|A| Shop\nstyle Shop fill:red\nclick Shop \"https://a.test/A\"\n%% A\nA1 --> Shop")]
    [InlineData("sequenceDiagram\nparticipant A as A or B\nA->>B: to A\nNote over A¦,B: A\nloop A\nB-xA: x\nend\nactivate A", "Anna", "sequenceDiagram\nparticipant Anna as A or B\nAnna->>B: to A\nNote over Anna,B: A\nloop A\nB-xAnna: x\nend\nactivate Anna")]
    [InlineData("classDiagram\nclass Duck¦ {\n  +Duck mate\n}\nAnimal <|-- Duck : Duck\nDuck : +int age", "Goose", "classDiagram\nclass Goose {\n  +Duck mate\n}\nAnimal <|-- Goose : Duck\nGoose : +int age")]
    [InlineData("stateDiagram-v2\n[*] --> Idle\nIdle¦ --> Busy: Idle\nstate Busy {\n  a --> b\n}\nIdle: Is Idle", "Off", "stateDiagram-v2\n[*] --> Off\nOff --> Busy: Idle\nstate Busy {\n  a --> b\n}\nOff: Is Idle")]
    [InlineData("erDiagram\nCAR¦ ||--o{ WHEEL : CAR\nCAR {\n  string CAR\n}", "VAN", "erDiagram\nVAN ||--o{ WHEEL : CAR\nVAN {\n  string CAR\n}")]
    [InlineData("flowchart LR\nsubgraph g¦ [g]\nA\nend\ng --> B", "h", "flowchart LR\nsubgraph h [g]\nA\nend\nh --> B")]
    [InlineData("architecture-beta\nservice db¦(database)[db]\nservice web(server)[Web]\ndb:R --> L:web", "store", "architecture-beta\nservice store(database)[db]\nservice web(server)[Web]\nstore:R --> L:web")]
    [InlineData("C4Context\nPerson(anna¦, \"anna\")\nSystem(shop, \"Shop\")\nRel(anna, shop, \"anna\")", "bo", "C4Context\nPerson(bo, \"anna\")\nSystem(shop, \"Shop\")\nRel(bo, shop, \"anna\")")]
    public void RenameId_ChangesEveryUseAndNoText(string marked, string id, string expected) {
        int at = marked.IndexOf('¦', StringComparison.Ordinal);
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(marked.Remove(at, 1), DiagramEdit.RenameId(at, id));
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Source);
    }

    [Theory]
    [InlineData("flowchart LR\nA¦ --> B", "B")]
    [InlineData("flowchart LR\nA¦ --> B", "two words")]
    [InlineData("flowchart LR\nA¦ --> B", "")]
    [InlineData("flowchart LR\nA¦ --> B", "end")]
    [InlineData("flowchart L¦R\nA --> B", "C")]
    public void RenameId_ThatWouldChangeTheDiagram_IsRefused(string marked, string id) {
        int at = marked.IndexOf('¦', StringComparison.Ordinal);
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(marked.Remove(at, 1), DiagramEdit.RenameId(at, id));
        Assert.NotNull(result.Error);
        Assert.Equal(marked.Remove(at, 1), result.Source);
    }
}
