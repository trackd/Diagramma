using Diagramma.Mermaid;
using Xunit;

namespace Diagramma.Editor.Tests.Edits;

public sealed class MergeSettingsTests {
    [Theory]
    [InlineData("flowchart LR\nA --> B", "---\nconfig: {\"theme\": \"dark\", \"flowchart\": {\"curve\": \"step\", \"padding\": 20}}\n---\nflowchart LR\nA --> B")]
    [InlineData("---\ntitle: T\n---\nflowchart LR", "---\ntitle: T\nconfig: {\"theme\": \"dark\", \"flowchart\": {\"curve\": \"step\", \"padding\": 20}}\n---\nflowchart LR")]
    // What the diagram says itself stays.
    [InlineData("---\nconfig:\n  theme: forest\n  flowchart:\n    curve: linear\n  layout: elk\ntitle: T\n---\nflowchart LR",
        "---\nconfig: {\"theme\": \"forest\", \"flowchart\": {\"curve\": \"linear\", \"padding\": 20}, \"layout\": \"elk\"}\ntitle: T\n---\nflowchart LR")]
    [InlineData("---\nconfig: { theme: neo }\n---\nflowchart LR", "---\nconfig: {\"theme\": \"neo\", \"flowchart\": {\"curve\": \"step\", \"padding\": 20}}\n---\nflowchart LR")]
    public void Settings_GoUnderThoseOfTheDiagram(string source, string expected) =>
        Assert.Equal(expected, Apply(source, """{ "theme": "dark", "flowchart": { "curve": "step", "padding": 20 }, "look": null }"""));

    [Fact]
    public void Lists_KeepTheirItems() =>
        Assert.StartsWith("---\nconfig: {\"radar\": {\"names\": [\"a, b\",\"c\"]}}\n", Apply("pie", """{ "radar": { "names": [ "a, b", "c" ] } }"""), StringComparison.Ordinal);

    [Fact]
    public void ADirective_WinsOverThem() {
        string source = Apply("%%{init: {'theme': 'forest'}}%%\nflowchart LR\nA --> B", """{ "theme": "dark" }""");
        var plain = new PixelLayoutOptions { IncludeSource = false };
        Assert.Equal(MermaidDiagram.ToSvg("---\nconfig:\n  theme: forest\n---\nflowchart LR\nA --> B", layout: plain), MermaidDiagram.ToSvg(source, layout: plain));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("")]
    public void WhatIsNoObject_IsRefused(string json) {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply("flowchart LR", DiagramEdit.MergeSettings(json));
        Assert.False(result.IsApplied);
        Assert.Equal("flowchart LR", result.Source);
    }

    private static string Apply(string source, string json) {
        using var editor = new DiagramEditor();
        EditResult result = editor.Apply(source, DiagramEdit.MergeSettings(json));
        Assert.Null(result.Error);
        return result.Source;
    }
}
