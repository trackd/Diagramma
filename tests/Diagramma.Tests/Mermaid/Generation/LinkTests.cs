namespace Diagramma.Tests.Mermaid.Generation;

public sealed class LinkTests {
    /// <summary>URLs that must never become links, in the spellings that get past naive checks.</summary>
    public static TheoryData<string> Unsafe() => [
        "javascript:alert(1)", "JaVaScRiPt:alert(1)", " \tjavascript:alert(1)", "java\tscript:alert(1)", "java\nscript:alert(1)",
        "\u0001javascript:alert(1)", "&#106;avascript:alert(1)", "&#x6A;avascript:alert(1)", "javascript&colon;alert(1)",
        "%6Aavascript:alert(1)", "%256Aavascript:alert(1)", "jav&#x09;ascript:alert(1)", "#106;avascript:alert(1)",
        "data:text/html,<script>alert(1)</script>", "vbscript:msgbox(1)", "//evil.test/x", "\\\\evil.test\\x", "file:///etc/passwd",
        "javascript\u200B:alert(1)", "<javascript:alert(1)>",
    ];

    /// <summary>One builder of each type with a link, the URL and the tooltip in it.</summary>
    internal static IEnumerable<(string Type, MermaidBuilder Builder)> Links(string url, string? tooltip = null) {
        yield return ("flowchart", MermaidDiagram.Flowchart().Node("a").Link("a", url, tooltip, MermaidLinkTarget.Blank));
        yield return ("class", MermaidDiagram.ClassDiagram().Class("a").Link("a", url, tooltip, MermaidLinkTarget.Top));
        yield return ("state", MermaidDiagram.StateDiagram().State("a").Link("a", url, tooltip));
        yield return ("gantt", MermaidDiagram.Gantt().Task("a", new DateOnly(2026, 1, 5), TimeSpan.FromDays(1)).Link("a", url));
        yield return ("sequence", MermaidDiagram.Sequence().Participant("a").Link("a", url, tooltip ?? "Menu"));
    }

    [Fact]
    public void EachType_WritesItsOwnStatement() {
        string[] lines = [.. Links("https://x.test/a?b=1&c=2", "Read more").Select(link => link.Builder.ToMermaid().TrimEnd('\n').Split('\n')[^1])];
        Assert.Equal([
            "click a href \"https://x.test/a?b=1&c=2\" \"Read more\" _blank",
            "link a \"https://x.test/a?b=1&c=2\" \"Read more\" _top",
            "click a \"https://x.test/a?b=1&c=2\" \"Read more\"",
            "click a href \"https://x.test/a?b=1&c=2\"",
            "link a: Read more @ https://x.test/a?b=1&c=2",
        ], lines);
        Assert.All(Links("https://x.test/a?b=1&c=2", "Read more"), link => GeneratedDiagram.ParseLinks(link.Builder));
    }

    [Fact]
    public void OptionalParts_AreLeftOut() {
        Assert.EndsWith("click a href \"/docs/a\"\n", MermaidDiagram.Flowchart().Node("a").Link("a", "/docs/a").ToMermaid(), StringComparison.Ordinal);
        Assert.EndsWith("link a \"mailto:x@y.test\"\n", MermaidDiagram.ClassDiagram().Class("a").Link("a", "mailto:x@y.test").ToMermaid(), StringComparison.Ordinal);
        // Mermaid needs a tooltip on a state's link, so the URL stands in for it.
        Assert.EndsWith("click a \"/a\" \"/a\"\n", MermaidDiagram.StateDiagram().State("a").Link("a", "/a").ToMermaid(), StringComparison.Ordinal);
        foreach ((MermaidLinkTarget target, string? written) in new[] { (MermaidLinkTarget.Self, " _self"), (MermaidLinkTarget.Parent, " _parent"), (MermaidLinkTarget.Default, "") })
            Assert.EndsWith("\"/a\"" + written + "\n", MermaidDiagram.Flowchart().Node("a").Link("a", "/a", target: target).ToMermaid(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Unsafe))]
    public void UnsafeUrl_IsWrittenAsAboutBlank(string url) {
        foreach ((string? type, MermaidBuilder? builder) in Links(url)) {
            string source = builder.ToMermaid();
            Assert.Contains(type == "sequence" ? "@ about:blank\n" : "\"about:blank\"", source, StringComparison.Ordinal);
            Assert.DoesNotContain("script", source, StringComparison.OrdinalIgnoreCase);
            GeneratedDiagram.ParseLinks(builder);
            Assert.DoesNotContain("href=\"javascript", builder.ToSvg(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("https://x.test/a\"\nclick b href \"javascript:x", "https://x.test/a%22click%20b%20href%20%22javascript:x", null)]
    [InlineData("https://x.test/?q=a b", "https://x.test/?q=a%20b", null)]
    [InlineData("https://x.test/#quot;x", "https://x.test/#quot%3Bx", "https://x.test/%23quot%3Bx")]
    [InlineData("https://x.test/%%{init: {}}%%", "https://x.test/%25%%7Binit:%20%7B%7D%7D%25%", null)]
    [InlineData("https://x.test/a\\b|c^d`e", "https://x.test/a%5Cb%7Cc%5Ed%60e", null)]
    [InlineData("https://x.test/\u2028x\u0085", "https://x.test/%E2%80%A8x", null)]
    [InlineData("https://x.test/é?a=1;b=2#top", "https://x.test/é?a=1;b=2#top", "https://x.test/é?a=1%3Bb=2%23top")]
    public void SafeUrl_CannotEndTheStatement(string url, string written, string? unquoted) {
        foreach ((string? type, MermaidBuilder? builder) in Links(url, "tip")) {
            string source = builder.ToMermaid();
            Assert.Contains(type == "sequence" ? unquoted ?? written : written, source, StringComparison.Ordinal);
            Assert.Equal(Links("https://x.test", "tip").First(link => link.Type == type).Builder.ToMermaid().Count(value => value == '\n'), source.Count(value => value == '\n'));
            GeneratedDiagram.ParseLinks(builder);
        }
    }

    [Fact]
    public void SafeLink_ReachesTheSvg() => Assert.Contains("href=\"https://x.test/a?b=1&amp;c=2\"", MermaidDiagram.Flowchart().Node("a").Link("a", "https://x.test/a?b=1&c=2").ToSvg(), StringComparison.Ordinal);

    [Theory]
    [MemberData(nameof(LiteralTextTests.Texts), MemberType = typeof(LiteralTextTests))]
    public void Tooltips_AndMenuLabels_AddNoStatements(string text) {
        foreach (((string type, MermaidBuilder builder), (_, MermaidBuilder plain)) in Links("https://x.test", text).Zip(Links("https://x.test", "plain")))
            Assert.True(Count(builder) == Count(plain), type + "\n" + builder);

        static int Count(MermaidBuilder builder) {
            int count = 0;
            foreach (SyntaxNode _ in GeneratedDiagram.ParseLinks(builder).Root.Children())
                count++;
            return count;
        }
    }

    [Fact]
    public void Misuse_IsReported() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Node("a");
        Assert.Throws<ArgumentNullException>(() => flow.Link("a", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => flow.Link("a", "/a", target: (MermaidLinkTarget)9));
        Assert.Contains("did you mean 'a'", Assert.Throws<InvalidOperationException>(() => flow.Link("A", "/a").ToMermaid()).Message, StringComparison.Ordinal);
    }
}
