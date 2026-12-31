using System.Text.Json.Nodes;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlCreationOwnershipTests {
    public static TheoryData<string> Cases() {
        var result = new TheoryData<string>();
        foreach (JsonNode? entry in ZenUmlConformanceTests.Corpus()) {
            if (entry!["creationOwners"] is JsonArray)
                result.Add(entry["id"]!.GetValue<string>());
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void CreatedParticipant_RetainsTheNativeCreationStatementAndOriginalSpan(string id) {
        JsonNode entry = ZenUmlConformanceTests.Corpus().Single(entry => entry!["id"]!.GetValue<string>() == id)!;
        string source = entry["source"]!.GetValue<string>();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        JsonArray expected = entry["creationOwners"]!.AsArray();
        int count = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (!participant.IsCanonical || participant.Creation.Node.IsDefault)
                continue;
            count++;
            string name = participant.GetNameText();
            JsonNode owner = expected.Single(item => item!["participant"]!.GetValue<string>() == name)!;
            ZenUmlStatement statement = participant.Creation;
            Assert.Equal(ZenUmlStatementKind.Create, statement.Kind);
            Assert.Equal(owner["from"]!.GetValue<string>(), statement.From.Node.IsDefault ? "_STARTER_" : statement.From.GetNameText());
            Assert.Equal(owner["to"]!.GetValue<string>(), statement.To.GetNameText());
            Assert.Equal(participant.Node.Index, statement.To.Canonical.Node.Index);
            Assert.Equal(SourceSpan.FromBounds(owner["start"]!.GetValue<int>(), owner["end"]!.GetValue<int>()), statement.Node.Span);
        }
        Assert.Equal(expected.Count, count);
        Assert.True(count > 0);
    }
}
