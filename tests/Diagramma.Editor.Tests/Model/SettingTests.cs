using System.Globalization;
using Diagramma.Mermaid;
using Xunit;

namespace Diagramma.Editor.Tests.Model;

public sealed class SettingTests {
    private static readonly DiagramEditor s_editor = new();

    private static string Set(string source, string key, string? value) {
        EditResult result = s_editor.Apply(source, DiagramEdit.ChangeSetting(key, value));
        Assert.Equal("", result.Error ?? "");
        return result.Source;
    }

    public static TheoryData<string> Types => [.. Corpus.All.Select(static example => example.Type).Where(static type => type.Length > 0).Distinct()];

    /// <summary>Every setting of every type: it is written, read back, and one empty value brings the source back as it was.</summary>
    [Theory]
    [MemberData(nameof(Types))]
    public void EachSetting_IsWrittenReadAndTakenOut(string type) {
        string source = Corpus.Of(type).Select(static example => example.Source).FirstOrDefault(static source => !source.StartsWith("---", StringComparison.Ordinal) && !source.Contains("%%{", StringComparison.Ordinal))
            ?? "";
        if (source.Length == 0)
            return;
        IReadOnlyList<DiagramSetting> settings = s_editor.GetSettings(source);
        Assert.NotEmpty(settings);
        foreach (DiagramSetting written in settings) {
            MermaidSetting setting = written.Setting;
            Assert.Equal("", written.Value);
            string value = setting.Type switch {
                MermaidSettingType.Boolean => "true",
                MermaidSettingType.Choice => setting.Values[0],
                MermaidSettingType.Number => (double.IsFinite(setting.Minimum) ? setting.Minimum : 10).ToString(CultureInfo.InvariantCulture),
                _ => setting.Key.EndsWith("Weight", StringComparison.Ordinal) ? "700" : setting.Key.EndsWith("Size", StringComparison.Ordinal) ? "20" : "red",
            };
            EditResult result = s_editor.Apply(source, DiagramEdit.ChangeSetting(setting.Key, value));
            if (result.Error is not null && setting.Type is MermaidSettingType.Text or MermaidSettingType.Any)
                continue; // a form of its own, such as that of a date
            Assert.True(result.Error is null, $"{setting.Key}: {value}: {result.Error}");
            Assert.EndsWith(source, result.Source, StringComparison.Ordinal);
            Assert.Equal(value, s_editor.GetSettings(result.Source).Single(other => other.Setting.Key == setting.Key).Value);
            Assert.Equal(source, Set(result.Source, setting.Key, ""));
        }
    }

    [Theory]
    [InlineData("flowchart.nodeSpacing", "wide", "number")]
    [InlineData("flowchart.nodeSpacing", "-3", "0 or more")]
    [InlineData("flowchart.useMaxWidth", "yes", "true or false")]
    [InlineData("flowchart.curve", "wavy", "one of")]
    [InlineData("theme", "pink", "one of")]
    [InlineData("gantt.barGap", "3", "no such setting")]
    [InlineData("look", "handDrawn", "no such setting")]
    [InlineData("flowchart.nodeSpacing", "1\n2", "")]
    public void AWrongValue_ChangesNothingAndSaysWhatIsRight(string key, string value, string message) {
        const string source = "flowchart LR\nA --> B";
        EditResult result = s_editor.Apply(source, DiagramEdit.ChangeSetting(key, value));
        Assert.Contains(message, result.Error, StringComparison.Ordinal);
        Assert.Equal(source, result.Source);
    }

    [Fact]
    public void ASetting_ChangesWhereItStands() {
        const string source = "---\ntitle: T\nconfig:\n  # wide\n  flowchart:\n    nodeSpacing: 90 # px\n---\nflowchart LR\nA --> B";
        Assert.Equal(source.Replace("90", "120", StringComparison.Ordinal), Set(source, "flowchart.nodeSpacing", "120"));
        Assert.Equal(source.Replace("90 # px\n", "90 # px\n    curve: step\n", StringComparison.Ordinal), Set(source, "flowchart.curve", "step"));
        const string directive = "%%{init: {'theme': 'forest'}}%%\nflowchart LR\nA --> B";
        Assert.Equal("forest", s_editor.GetSettings(directive).Single(static setting => setting.Setting.Key == "theme").Value);
        Assert.Equal(directive.Replace("'forest'", "\"dark\"", StringComparison.Ordinal), Set(directive, "theme", "dark"));
    }

    [Fact]
    public void NoDiagram_HasNoSettings() {
        Assert.Empty(s_editor.GetSettings(""));
        Assert.Empty(s_editor.GetSettings("hello"));
        Assert.Empty(s_editor.GetSettings(new string('a', 60_000)));
    }
}
