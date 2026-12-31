using System.Text.Json.Nodes;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlEmptyDividerTests {
    [Theory]
    [InlineData("==")]
    [InlineData("== ==")]
    [InlineData("====")]
    [InlineData("==  ")]
    public void EmptyDivider_KeepsItsEmptyLabelOriginalRangeAndFollowingInteraction(string authored) {
        string source = "zenuml\nApi\nStore\n" + authored + "\nApi->Store: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int dividers = 0, calls = 0;
        SourceSpan dividerSpan = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Divider) {
                dividers++;
                dividerSpan = statement.Node.Span;
                Assert.Equal(string.Empty, statement.GetLabelText());
                Assert.Equal(authored, statement.Node.Text.ToString());
                Assert.Equal(0, statement.LabelSpan.Length);
                Assert.InRange(statement.LabelSpan.Start, statement.Node.Span.Start + 2, statement.Node.Span.End);
            }
            else {
                calls++;
                Assert.Equal(ZenUmlStatementKind.Async, statement.Kind);
                Assert.Equal("Api", statement.From.GetNameText());
                Assert.Equal("Store", statement.To.GetNameText());
                Assert.Equal("Api->Store: Read", statement.Node.Text.ToString());
            }
        }
        Assert.Equal(1, dividers);
        Assert.Equal(1, calls);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Contains(scene.Parts, part => part.SourceSpan == dividerSpan);
        JsonObject model = ZenUmlConformanceTests.Model(document);
        Assert.Equal(string.Empty, model["statements"]![0]!["label"]!.GetValue<string>());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlEmptyDividerAllocationTests {
    [Fact]
    public void EmptyDivider_ReparsesAndReadsItsEmptyValueWithoutAllocating() {
        const string source = "zenuml\nApi\nStore\n== ==\nApi->Store: Read";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        ZenUmlStatement divider = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Divider)
                divider = statement;
        }

        string value = "not empty";
        Assert.Equal(0, Allocations.Measure(() => value = divider.GetLabelText(), warmup: 256));
        Assert.Equal(string.Empty, value);
    }
}
