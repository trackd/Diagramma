using System.Globalization;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

/// <summary>The library reads its few patterns by hand, as Regex would be a large part of a WebAssembly module. Each reads what its regular expression reads.</summary>
public sealed class HandWrittenPatternTests {
    private const RegexOptions Links = RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

    [Fact]
    public void LinkCodes() {
        Same("&#xX;%5cC6eE724nrt09afgcolonTabsol\\A", 16,
            text => Read(text, @"&#(?:[xX]([0-9a-fA-F]{1,8})|([0-9]{1,10}));?",
                match => SvgLinks.Point(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, match.Groups[1].Success), Links),
            text => SvgLinks.Replace(text, '&', '&', SvgLinks.Numeric));
        Same("&#;colonTabsol", 14,
            text => Read(text, "&([a-zA-Z]{2,8});", match => SvgLinks.Name(match.Groups[1].Value) ?? match.Value, Links),
            text => SvgLinks.Replace(text, '&', '&', SvgLinks.Named), "&", "colon;", "Tab;", "NewLine;", "abcdefghi;", "sol");
        Same("#;0159colonTabsol", 14,
            text => Read(text, "#(?:([a-zA-Z]{2,8})|([0-9]{1,10}));", match => match.Groups[1].Success ? SvgLinks.Name(match.Groups[1].Value) ?? match.Value : SvgLinks.Point(match.Groups[2].Value, false), Links),
            text => SvgLinks.Replace(text, '#', '#', SvgLinks.Mermaid), "#", "colon;", "Tab;", "65;", "12345678901;");
        Same("\\%5cC6eE724nrt", 10,
            text => Read(text, @"(?:\\|%5[cC])(?:%(?:6[eE]|72|74)|[nrt])", "", Links),
            text => SvgLinks.Replace(text, '\\', '%', SvgLinks.EscapedSpace), "%5c", "%5C", "\\", "%6e", "%72", "%74");
    }

    [Fact]
    public void WordCodes() {
        Same("#;aé_7 ٣\u0301\u0903\u200d\u203f-", 12, text => Read(text, @"#\w+;", match => $"<{match.Value}>"), text => MermaidText.ReplaceCodes(text, code => $"<{code}>"));
        for (int character = 0; character <= char.MaxValue; character++) {
            string text = $"#{(char)character};";
            Assert.Equal((Read(text, @"#\w+;", "") != text), MermaidText.ReplaceCodes(text, _ => "") != text);
        }
    }

    [Fact]
    public void CloseBreaks() =>
        Same("</bBrR> \n\u00a0a", 12, text => Read(text, @"</br\s*/?>", "<br>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), text => GanttLayout.OpenBreaks(text), "</br", "</BR", "/>");

    [Fact]
    public void QuotedLines() {
        Same("\n \ta\u00a0", 12, text => Read(Read(text, "[ \\t]*\\n[ \\t]*", "\n"), "\\n+", match => match.Length == 1 ? " " : new string('\n', match.Length - 1)), AgentflowQuotedScalar.FoldLines);
        Same("\n \ta\u00a0", 12, text => Read(text, "\\n\\s*", "<br/>"), text => AgentflowQuotedScalar.TryDecode(text, single: false, out string value) ? value : "refused");
    }

    // The pattern is an argument, as the analyzers want each constant one generated.
    private static string Read(string text, string pattern, MatchEvaluator replace, RegexOptions options = RegexOptions.None) => Regex.Replace(text, pattern, replace, options);

    private static string Read(string text, string pattern, string replacement, RegexOptions options = RegexOptions.None) => Regex.Replace(text, pattern, replacement, options);

    private static void Same(string characters, int most, Func<string, string> pattern, Func<string, string> byHand, params string[] words) {
        var random = new Random(7);
        for (int round = 0; round < 40_000; round++) {
            string text = "";
            for (int count = random.Next(most + 1); count > 0; count--)
                text += words.Length > 0 && random.Next(3) == 0 ? words[random.Next(words.Length)] : characters[random.Next(characters.Length)];
            string expected = pattern(text), actual = byHand(text);
            if (expected != actual)
                Assert.Fail(string.Create(CultureInfo.InvariantCulture, $"\"{text}\": the pattern gives \"{expected}\", by hand it is \"{actual}\""));
        }
    }
}
