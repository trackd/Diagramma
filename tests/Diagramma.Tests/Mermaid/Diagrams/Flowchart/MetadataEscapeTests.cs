using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Imaging;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// The double-quoted keys and values of <c>@{ … }</c> are YAML: their escapes are decoded, and one YAML does not have refuses the diagram.
/// Every position and text below is Mermaid 13.0.0's.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class MetadataEscapeTests {
    [Theory]
    [InlineData("A@{ label: \"x\\qy\" }", 24, 25)]
    [InlineData("A@{ label: \"x\\\ty\" }", 24, 25)]
    [InlineData("A@{ label: \"x\\'y\" }", 24, 25)]
    [InlineData("A@{ label: \"x\\x4\" }", 24, 25)]
    [InlineData("A@{ label: \"x\\U00110000\" }", 24, 25)]
    [InlineData("A@{ shape: \"re\\qct\" }", 24, 25)]
    [InlineData("A@{ shape: nope, label: \"a\\qb\" }", 37, 38)]
    [InlineData("A@{ icon: \"fa:b\\qell\" }", 23, 24)]
    [InlineData("A@{ foo: \"a\\qb\" }", 22, 23)]
    [InlineData("A@{ \"la\\qbel\": \"x\" }", 17, 18)]
    [InlineData("A e1@--> B\ne1@{ curve: \"li\\qnear\" }", 36, 37)]
    [InlineData("A@{\n label: \"a\\qb\"\n}", 25, 26)]
    // Where Mermaid does not read the data in place, it names all of it.
    [InlineData("A@{ label: \"x\\\ny\" }", 14, 32)]
    [InlineData("A@{\n label: \"x\n\\qy\"\n}", 14, 34)]
    [InlineData("A@{ label: \"a\\qb # c\" }", 14, 36)]
    public void EscapeYamlDoesNotHave_IsRefused(string statement, int start, int end) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart TD\n" + statement);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.InvalidAttributes, new SourceSpan(start, end - start)), (error.Code, error.Span));
        Assert.Null(MermaidDiagram.ArrangeText(document));
    }

    /// <summary>One decoding serves every type whose metadata is YAML, in text and in SVG.</summary>
    [Theory]
    [InlineData("swimlane-beta\nsubgraph s\nA@{ label: \"\\x41b\\\\c\" }\nend", "Ab\\c")]
    [InlineData("agentflow\nA@{ label: \"\\x41b\\\\c\" }", "Ab\\c")]
    [InlineData("kanban\n  a[A]\n    b[B]@{ label: \"\\x41b\\\\c\" }", "Ab\\c")]
    [InlineData("kanban\n  a[A]\n    b[B]@{ assigned: \"kn\\x73v\" }", "knsv")]
    [InlineData("kanban\n  a[A]\n    b[B]@{ ticket: \"M\\x43-1\" }", "MC-1")]
    public void Escapes_AreDecodedInEveryType(string source, string text) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document);
        Assert.NotNull(scene);
        Assert.True(document.Diagnostics.IsEmpty);
        Assert.Contains(text, scene.ToText(), StringComparison.Ordinal);
        Assert.Contains($">{text}<", SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("label: \"\\x41\\u00e9\\U0000005a b\"", "AéZ b")]
    [InlineData("label: \"a\\tb\"", "a b")]
    [InlineData("label: \"a\\\\b\\/c\"", "a\\b/c")]
    [InlineData("label: \"a\\nb\"", "a|b")]
    [InlineData("\"l\\x61bel\": \"zz\"", "zz")]
    [InlineData("shape: \"r\\x65ct\", label: \"b\"", "b")]
    [InlineData("shape: rect, label: 'x\\qy'", "x\\qy")]
    public void Escapes_AreDecoded(string data, string lines) {
        string source = $"flowchart TD\nA@{{ {data} }}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document);
        Assert.NotNull(scene);
        Assert.True(document.Diagnostics.IsEmpty);
        Assert.Equal(lines, string.Join('|', scene.ToText().Split('\n')[1..^1].Select(static row => row.Trim(' ', '│'))));
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions());
        foreach (string line in lines.Split('|'))
            Assert.Contains($">{line}<", svg, StringComparison.Ordinal);
    }

    /// <summary>A control character that an escape stands for reaches neither the terminal nor the SVG.</summary>
    [Theory]
    [InlineData("flowchart TD\nA")]
    [InlineData("swimlane-beta\nsubgraph s\nA\nend\nA")]
    [InlineData("agentflow\nA")]
    [InlineData("kanban\n  a[A]\n    b[B]")]
    public void DecodedControls_AreNotDrawn(string start) {
        string source = start + "@{ label: \"a\\x07\\e[31m\\x9b\\0b\" }";
        using var context = new MermaidParserContext();
        TextScene? scene = MermaidDiagram.ArrangeText(context.Parse(source));
        Assert.NotNull(scene);
        Assert.Contains("[31m", scene.ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain(scene.ToText(), static cell => char.IsControl(cell) && cell != '\n');
        Assert.DoesNotContain(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions()), static cell => char.IsControl(cell) && cell is not ('\n' or '\r' or '\t'));
    }

    /// <summary>Half of a surrogate pair, from an escape or as written, is U+FFFD in the text drawing: a strict encoding throws on it.</summary>
    [Theory]
    [InlineData("flowchart TD\nA@{ label: \"a\\ud800b\\udc00\" }", "a\ufffdb\ufffd")]
    [InlineData("kanban\n  a[A]\n    b[B]@{ label: \"\\ud83d\\ude00 \\ude00\" }", "\U0001F600 \ufffd")]
    [InlineData("flowchart TD\nA[x§y]", "x\ufffdy")]
    public void HalfASurrogatePair_IsReplacedInText(string source, string text) {
        using var context = new MermaidParserContext();
        // An attribute is stored as UTF-8, which has no half pair.
        TextScene? scene = MermaidDiagram.ArrangeText(context.Parse(source.Replace('§', '\ud800')));
        Assert.NotNull(scene);
        Assert.Contains(text, scene.ToText(), StringComparison.Ordinal);
        Assert.NotEmpty(new System.Text.UTF8Encoding(false, throwOnInvalidBytes: true).GetBytes(scene.ToText()));
    }
}
