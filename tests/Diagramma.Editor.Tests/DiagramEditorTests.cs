using System.Numerics;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Xunit;

namespace Diagramma.Editor.Tests;

/// <summary>The public API as a host uses it; what each edit writes is tested through the page's calls.</summary>
public sealed class DiagramEditorTests {
    private const string Flow = "flowchart LR\n    %% kept\n    A[Start] --> B{Ready?}\n    subgraph G [Later]\n        C\n    end\n    B -->|yes| C\n";

    [Fact]
    public void Read_GivesASnapshotThatOutlivesTheEditor() {
        DiagramModel model;
        using (var editor = new DiagramEditor()) {
            model = editor.Read(Flow);
            _ = editor.Read("pie\n \"a\": 1");
        }
        Assert.Equal(DiagramType.Flowchart, model.Type);
        Assert.True(model.IsEditable);
        Assert.Equal(DiagramDirection.LeftToRight, model.Direction);
        Assert.Equal(["A", "B", "C"], model.Elements.Select(element => element.Id));
        Assert.Equal("G", model.FindElement("C")!.Group);
        Assert.Equal("Ready?", model.FindElement("B")!.LabelSpan.Of(Flow).ToString());
        Assert.Equal("Later", Assert.Single(model.Groups).Label);
        Assert.Equal(["A>B:", "B>C:yes"], model.Links.Select(link => $"{link.From}>{link.To}:{link.Label}"));
        Assert.Contains(model.ElementKinds, kind => kind.Id == model.FindElement("B")!.Kind);
        Assert.Contains(model.LinkKinds, kind => kind.Id == model.Links[0].Kind);
        Assert.Null(model.FindElement("Z"));
    }

    [Fact]
    public void Read_SaysWhatTheSourceAsksFor() {
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read("---\nconfig:\n  theme: forest\n  layout: elk\n---\nsequenceDiagram\n  A->>B: hi\n");
        Assert.Equal(("forest", null, "elk"), (model.Theme, model.Look, model.LayoutEngine));
        Assert.Null(model.Direction);
    }

    [Theory]
    [InlineData("")]
    [InlineData("no diagram")]
    public void Read_WithoutADiagram_IsEmpty(string source) {
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read(source);
        Assert.Null(model.Type);
        Assert.False(model.IsEditable);
        Assert.Empty(model.Elements);
        Assert.Equal("", editor.WriteCSharp(source).Code);
        Assert.NotEmpty(editor.WriteCSharp(source).Notes);
    }

    [Fact]
    public void TooLongASource_IsRefusedWithoutAnException() {
        using var editor = new DiagramEditor();
        string source = "flowchart LR\n A\n" + new string(' ', SecurityProfile.Strict.MaxSourceLength);
        Assert.Null(editor.Read(source).Type);
        Assert.False(editor.Apply(source, DiagramEdit.Rename("A", "x")).IsApplied);
        Assert.Equal("", editor.WriteCSharp(source).Code);
    }

    [Fact]
    public void Apply_GivesTheNewSourceAndWhatToSelect() {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(Flow, DiagramEdit.Rename("A", "Begin"));
        Assert.True(result.IsApplied);
        Assert.Null(result.Error);
        Assert.Equal(Flow.Replace("Start", "\"Begin\"", StringComparison.Ordinal), result.Source);
        Assert.Equal("Begin", result.Selection.Of(result.Source).ToString());
    }

    [Fact]
    public void Apply_ThatCannotBeMade_KeepsTheSourceAndSaysWhy() {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(Flow, DiagramEdit.Delete("Z"));
        Assert.False(result.IsApplied);
        Assert.Equal(Flow, result.Source);
        Assert.Equal("The diagram has no such element.", result.Error);
        Assert.False(editor.Apply("pie\n \"a\": 1", DiagramEdit.Connect("slice@5", "slice@5")).IsApplied);
    }

    [Fact]
    public void EveryEdit_IsMade() {
        using var editor = new DiagramEditor();
        string source = Flow;
        foreach (DiagramEdit edit in (DiagramEdit[])[
            DiagramEdit.Add("New", "cyl", "D", "G", "A"), DiagramEdit.Connect("D", "B", "-.->", "back"), DiagramEdit.Rename("D", "Store"),
            DiagramEdit.ChangeKind("D", "circle"), DiagramEdit.MoveToGroup("D", null), DiagramEdit.MoveToGroup("D", null, "Fresh"),
            DiagramEdit.SetColors("D", fill: "#ff0000", text: "white"), DiagramEdit.RenameLink(0, "go"), DiagramEdit.ChangeLinkKind(0, "==>"),
            DiagramEdit.ReverseLink(0), DiagramEdit.DeleteLink(0), DiagramEdit.Delete("A"), DiagramEdit.SetDirection(DiagramDirection.TopToBottom),
            DiagramEdit.SetSettingUnchecked("theme", "dark")]) {
            EditResult result = editor.Apply(source, edit);
            Assert.True(result.IsApplied, result.Error);
            Assert.NotEqual(source, result.Source);
            source = result.Source;
        }
        DiagramModel model = editor.Read(source);
        Assert.Contains("%% kept", source, StringComparison.Ordinal);
        Assert.Equal(("dark", DiagramDirection.TopToBottom), (model.Theme, model.Direction));
        Assert.Null(model.FindElement("A"));
        Assert.Equal("Fresh", model.FindElement(model.FindElement("D")!.Group!)!.Label);
    }

    [Fact]
    public void FindAt_ANameALabelALinkAndAGroup() {
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read(Flow);
        Assert.Equal("A", model.FindElementAt(At("A["))!.Id);
        Assert.Equal("B", model.FindElementAt(At("eady?"))!.Id);
        Assert.Equal("G", model.FindElementAt(At("Later"))!.Id);
        Assert.Null(model.FindElementAt(At("%%")));
        Assert.Equal(0, model.FindLinkAt(At("--> B"))!.Index);
        Assert.Equal(1, model.FindLinkAt(At("yes"))!.Index);
        Assert.Null(model.FindLinkAt(-1));

        static int At(string text) {
            return Flow.IndexOf(text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Find_AtAPointOfTheDrawing() {
        const string source = "stateDiagram-v2\n    [*] --> Idle\n    Idle --> [*]\n";
        using MermaidParserContext reader = new();
        using MermaidDocument document = reader.ParseReused(source);
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions());
        var model = DiagramModel.From(document);
        var found = new List<string>();
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind == ScenePartKind.Edge)
                continue;
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            found.Add(model.FindElement(scene, scene.HitTest((min + max) / 2))!.Id);
            Assert.Null(model.FindLink(scene, i));
        }
        found.Sort(StringComparer.Ordinal);
        Assert.Equal(["Idle", "[*]end", "[*]start"], found);
        Assert.Null(model.FindElement(scene, -1));
        Assert.Null(model.FindLink(scene, scene.Parts.Count));
    }

    [Fact]
    public void FindLink_LinksOfOneStatement_AreToldApart() {
        const string source = "flowchart LR\n    a & b --> c\n    c --> d --> e\n";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions())!;
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read(source);
        var found = new List<int>();
        for (int i = 0; i < scene.Parts.Count; i++) {
            if (scene.Parts[i].Kind == ScenePartKind.Edge)
                found.Add(model.FindLink(scene, i)!.Index);
        }
        found.Sort();
        Assert.Equal([0, 1, 2, 3], found);
    }

    [Fact]
    public void WriteCSharp_GivesAProgram() {
        using var editor = new DiagramEditor();
        CSharpProgram program = editor.WriteCSharp(Flow);
        Assert.Contains("Flowchart", program.Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Editor_AfterDispose_Throws() {
        var editor = new DiagramEditor();
        editor.Dispose();
        Assert.Throws<ObjectDisposedException>(() => editor.Read(Flow));
        Assert.Throws<ObjectDisposedException>(() => editor.Apply(Flow, DiagramEdit.Delete("A")));
        Assert.Throws<ObjectDisposedException>(() => editor.GetFixes(Flow));
        Assert.Throws<ObjectDisposedException>(() => editor.Complete(Flow, 0));
        Assert.Throws<ObjectDisposedException>(() => editor.FindId(Flow, 0));
        Assert.Throws<ObjectDisposedException>(() => editor.GetSettings(Flow));
        Assert.Throws<ObjectDisposedException>(() => editor.WriteCSharp(Flow));
        Assert.Throws<ObjectDisposedException>(() => editor.MergeSettings(Flow, []));
    }

    [Fact]
    public void Limit_IsThatOfTheProfile() {
        string source = Flow + "\n%% " + new string('x', SecurityProfile.Strict.MaxSourceLength);
        using var strict = new DiagramEditor();
        DiagramModel refused = strict.Read(source);
        Assert.Empty(refused.Elements);
        Assert.Equal("The source is longer than the 50000 characters that this editor takes.", refused.Error);
        using var standard = new DiagramEditor(SecurityProfile.Standard);
        DiagramModel read = standard.Read(source);
        Assert.Null(read.Error);
        Assert.NotEmpty(read.Elements);
        Assert.True(standard.Apply(source, DiagramEdit.Delete("A")).IsApplied);
    }

    [Fact]
    public void Edit_ChecksItsArguments() {
        Assert.Equal("label", Assert.Throws<ArgumentNullException>(() => DiagramEdit.Rename("A", null!)).ParamName);
        Assert.Equal("values", Assert.Throws<ArgumentNullException>(() => DiagramEdit.SetValues("A", null!)).ParamName);
        Assert.Equal("direction", Assert.Throws<ArgumentOutOfRangeException>(() => DiagramEdit.SetDirection((DiagramDirection)99)).ParamName);
        using var editor = new DiagramEditor();
        Assert.Equal("The settings are not JSON: see line 2.", editor.Apply(Flow, DiagramEdit.MergeSettings("{\n{{")).Error);
    }
}
