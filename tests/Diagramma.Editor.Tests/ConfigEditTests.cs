using System.Text.Json;
using Xunit;

namespace Diagramma.Editor.Tests;

public sealed class ConfigEditTests {
    private const string Rich = "---\ntitle: Hi # name\nconfig:\n  # colours\n  theme: dark # night\n  flowchart:\n    curve: step\n  look: neo\n---\nflowchart LR\nA";

    [Theory]
    // A block of its own.
    [InlineData("pie\n\"a\" : 1", "theme", "dark", "---\nconfig:\n  theme: «dark»\n---\npie\n\"a\" : 1")]
    [InlineData("pie\r\n\"a\" : 1", "theme", "dark", "---\r\nconfig:\r\n  theme: «dark»\r\n---\r\npie\r\n\"a\" : 1")]
    [InlineData("pie", "flowchart.curve", "step", "---\nconfig:\n  flowchart:\n    curve: «step»\n---\npie")]
    [InlineData("pie", "title", "a: b", "---\ntitle: «\"a: b\"»\n---\npie")]
    [InlineData("pie", "themeVariables.primaryColor", "#ff0000", "---\nconfig:\n  themeVariables:\n    primaryColor: «\"#ff0000\"»\n---\npie")]
    // A block that is there.
    [InlineData("---\ntitle: x\n---\npie", "theme", "dark", "---\ntitle: x\nconfig:\n  theme: «dark»\n---\npie")]
    [InlineData("---\n---\npie", "theme", "dark", "---\nconfig:\n  theme: «dark»\n---\npie")]
    [InlineData("---\nconfig:\n---\npie", "theme", "dark", "---\nconfig:\n  theme: «dark»\n---\npie")]
    [InlineData("---\nconfig:\n    look: neo\n---\npie", "theme", "dark", "---\nconfig:\n    look: neo\n    theme: «dark»\n---\npie")]
    [InlineData("---\nconfig: {look: neo}\n---\npie", "theme", "dark", "---\nconfig: {look: neo, theme: «dark»}\n---\npie")]
    [InlineData("---\nconfig: {}\n---\npie", "flowchart.curve", "step", "---\nconfig: {flowchart: {curve: «step»}}\n---\npie")]
    [InlineData("---\nconfig: {theme: 'base', flowchart: {curve: basis}}\n---\npie", "flowchart.curve", "step", "---\nconfig: {theme: 'base', flowchart: {curve: «step»}}\n---\npie")]
    // A directive wins over the front matter, so it is what changes.
    [InlineData("%%{init: {'theme': 'base'}}%%\npie", "theme", "dark", "%%{init: {'theme': «\"dark\"»}}%%\npie")]
    [InlineData("%%{init: {'theme': 'base'}}%%\npie", "look", "neo", "---\nconfig:\n  look: «neo»\n---\n%%{init: {'theme': 'base'}}%%\npie")]
    public void Sets(string source, string key, string value, string expected) {
        Assert.Equal(expected, Set(source, key, value));
        string changed = expected.Replace("«", "", StringComparison.Ordinal).Replace("»", "", StringComparison.Ordinal);
        // The same value again changes nothing, and taking it out gives a source without it.
        Assert.Equal(expected, Set(changed, key, value));
        if (key is "theme")
            Assert.Equal(value, Page.Model(changed).Text("theme"));
    }

    [Theory]
    [InlineData("theme", "base", "theme: dark", "theme: «base»")]
    [InlineData("flowchart.curve", "linear", "curve: step", "curve: «linear»")]
    [InlineData("flowchart.nodeSpacing", "40", "curve: step\n", "curve: step\n    nodeSpacing: «40»\n")]
    [InlineData("layout", "elk", "look: neo\n", "look: neo\n  layout: «elk»\n")]
    [InlineData("title", "Bye", "Hi", "«Bye»")]
    public void Set_KeepsEverythingElse(string key, string value, string old, string replaced) =>
        Assert.Equal(Rich.Replace(old, replaced, StringComparison.Ordinal), Set(Rich, key, value));

    [Theory]
    [InlineData("theme", "  theme: dark # night\n")]
    [InlineData("flowchart.curve", "  flowchart:\n    curve: step\n")]
    [InlineData("flowchart", "  flowchart:\n    curve: step\n")]
    [InlineData("look", "  look: neo\n")]
    [InlineData("title", "title: Hi # name\n")]
    [InlineData("layout", "")]
    public void Remove_KeepsEverythingElse(string key, string gone) =>
        Assert.Equal(gone.Length == 0 ? Rich : Rich.Replace(gone, "", StringComparison.Ordinal), Set(Rich, key, null));

    [Theory]
    [InlineData("---\nconfig:\n  theme: dark\n---\npie", "theme", "pie")]
    [InlineData("---\r\nconfig:\r\n  flowchart:\r\n    curve: step\r\n---\r\npie", "flowchart.curve", "pie")]
    [InlineData("---\nconfig: {theme: dark}\n---\npie", "theme", "pie")]
    [InlineData("---\nconfig: {theme: dark, look: neo}\n---\npie", "theme", "---\nconfig: {look: neo}\n---\npie")]
    [InlineData("---\nconfig: {theme: dark, look: neo}\n---\npie", "look", "---\nconfig: {theme: dark}\n---\npie")]
    [InlineData("---\ntitle: x\nconfig:\n  theme: dark\n---\npie", "theme", "---\ntitle: x\n---\npie")]
    [InlineData("---\n# mine\nconfig:\n  theme: dark\n---\npie", "theme", "---\n# mine\n---\npie")]
    [InlineData("%%{init: {'theme': 'base'}}%%\npie", "theme", "pie")]
    [InlineData("%%{init: {'theme': 'base', 'look': 'neo'}}%%\npie", "theme", "%%{init: {'look': 'neo'}}%%\npie")]
    [InlineData("---\nconfig:\n  theme: dark\n---\n%%{init: {'theme': 'base'}}%%\npie", "theme", "pie")]
    public void Remove_TakesWhatIsLeftEmpty(string source, string key, string expected) => Assert.Equal(expected, Set(source, key, null));

    [Theory]
    [InlineData("pie", "a b", "x")]
    [InlineData("pie", "", "x")]
    [InlineData("pie", "theme", "x\ny")]
    [InlineData("---\ntitle: x\npie", "theme", "dark")]
    [InlineData("---\nconfig:\n  flowchart:\n    curve: step\n---\npie", "flowchart", "x")]
    [InlineData("---\nconfig:\n  theme: dark\n---\npie", "theme.x", "x")]
    public void Refuses(string source, string key, string value) => Assert.StartsWith("error: ", Set(source, key, value), StringComparison.Ordinal);

    private static string Set(string source, string key, string? value) => Page.Edit(source, JsonSerializer.Serialize(new { op = "config", key, value }));
}
