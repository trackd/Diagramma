using System.Globalization;
using System.Text.Json.Nodes;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlConformanceTests {
    private static readonly JsonArray s_braceRecovery = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "missing-brace-recovery-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_anonymousSections = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "anonymous-section-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_unclosedBlocks = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "unclosed-block-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_argumentRecovery = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "argument-line-recovery-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_mixedRecovery = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "mixed-lexer-recovery-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_assignedCreations = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "assigned-creation-policy.json")))!["cases"]!.AsArray();
    private static readonly JsonArray s_referenceTitles = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "reference-title-policy.json")))!["cases"]!.AsArray();
    private static readonly Dictionary<string, JsonNode> s_referenceRecovery = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "reference-recovery-policy.json")))!["cases"]!.AsArray().ToDictionary(
        entry => entry!["id"]!.GetValue<string>(), entry => entry!, StringComparer.Ordinal);
    private static readonly JsonArray s_currentGrammar = JsonNode.Parse(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory, "Fixtures", "ZenUml", "mermaid13-grammar-policy.json")))!["cases"]!.AsArray();
    private static readonly Dictionary<string, JsonNode> s_grammarById = s_currentGrammar.Concat(s_anonymousSections).Concat(s_unclosedBlocks).Concat(s_argumentRecovery).Concat(s_mixedRecovery).Concat(s_assignedCreations).Concat(s_referenceTitles).ToDictionary(
        entry => entry!["id"]!.GetValue<string>(), entry => entry!, StringComparer.Ordinal);

    [Fact]
    public void ReviewedArgumentRecovery_KeepsExactHistoricalInputsAndUniqueCaseIds() {
        JsonArray historical = Corpus(applyGrammarReviews: false);
        Assert.Equal(s_argumentRecovery.Count, s_argumentRecovery.Select(entry => entry!["id"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count());
        foreach (JsonNode? reviewed in s_argumentRecovery) {
            JsonNode? original = Assert.Single(historical, entry => entry!["id"]!.GetValue<string>() == reviewed!["id"]!.GetValue<string>());
            Assert.Equal(original!["source"]!.GetValue<string>(), reviewed!["source"]!.GetValue<string>());
        }
    }

    [Fact]
    public void ReviewedUnclosedBlocks_KeepExactHistoricalInputsAndUniqueCaseIds() {
        JsonArray historical = Corpus(applyGrammarReviews: false);
        Assert.Equal(s_unclosedBlocks.Count, s_unclosedBlocks.Select(entry => entry!["id"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count());
        foreach (JsonNode? reviewed in s_unclosedBlocks) {
            JsonNode? original = Assert.Single(historical, entry => entry!["id"]!.GetValue<string>() == reviewed!["id"]!.GetValue<string>());
            Assert.Equal(original!["source"]!.GetValue<string>(), reviewed!["source"]!.GetValue<string>());
        }
    }

    [Fact]
    public void ReviewedAnonymousSections_KeepExactHistoricalInputsAndUniqueCaseIds() {
        JsonArray historical = Corpus(applyGrammarReviews: false);
        Assert.Equal(s_anonymousSections.Count, s_anonymousSections.Select(entry => entry!["id"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count());
        foreach (JsonNode? reviewed in s_anonymousSections) {
            JsonNode? original = Assert.Single(historical, entry => entry!["id"]!.GetValue<string>() == reviewed!["id"]!.GetValue<string>());
            Assert.Equal(original!["source"]!.GetValue<string>(), reviewed!["source"]!.GetValue<string>());
        }
    }

    [Fact]
    public void ReviewedBraceRecovery_KeepsExactHistoricalInputsAndUniqueCaseIds() {
        JsonArray historical = Corpus();
        Assert.Equal(s_braceRecovery.Count, s_braceRecovery.Select(entry => entry!["id"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count());
        foreach (JsonNode? reviewed in s_braceRecovery) {
            JsonNode? original = Assert.Single(historical, entry => entry!["id"]!.GetValue<string>() == reviewed!["id"]!.GetValue<string>());
            Assert.Equal(original!["source"]!.GetValue<string>(), reviewed!["source"]!.GetValue<string>());
        }
    }

    internal static JsonArray Corpus(bool applyGrammarReviews = true) {
        var result = new JsonArray();
        foreach (string file in new[] { "reference.json", "extended.json", "edge.json", "more.json", "lexical.json", "intersections.json", "ownership.json", "declarations.json", "methods.json", "fragment-recovery.json", "headers.json", "separators.json", "quoted-keywords.json", "argument-comments.json", "argument-delimiters.json", "typed-assignment-trivia.json", "argument-string-lines.json", "argument-percent-comments.json", "stereotype-lines.json", "line-text.json", "divider-text.json", "text-expressions.json", "assignment-line-boundaries.json", "explicit-reply-recovery.json", "reference-participant-recovery.json", "reference-participant-comments.json", "recovery-parentheses.json", "incomplete-strings.json", "lexical-modes.json", "recovery-comment-discard.json", "reply-comments.json", "comment-boundaries.json", "note-trivia-and-recovery.json", "empty-dividers.json", "directive-candidates.json", "shortcode-prefix.json", "shortcode-positions.json", "assigned-creations.json", "reference-title-first.json", "reference-ambiguity.json", "implied-async.json" }) {
            foreach (JsonNode? entry in JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ZenUml", file)))!["cases"]!.AsArray()) {
                JsonNode copy = entry!.DeepClone();
                if (applyGrammarReviews && (s_referenceRecovery.TryGetValue(entry["id"]!.GetValue<string>(), out JsonNode? reviewed)
                    || s_grammarById.TryGetValue(entry["id"]!.GetValue<string>(), out reviewed))) {
                    if (entry["source"]!.GetValue<string>() != reviewed["source"]!.GetValue<string>())
                        throw new InvalidOperationException("Reviewed grammar source differs from its historical input.");
                    copy["model"] = reviewed["model"]!.DeepClone();
                    copy["hasErrors"] = reviewed["hasErrors"]!.DeepClone();
                    if (reviewed["creationOwners"] is JsonArray owners)
                        copy["creationOwners"] = owners.DeepClone();
                }
                result.Add(copy);
            }
        }

        return result;
    }

    internal static bool HasExpectedErrors(JsonNode entry) => entry["hasErrors"]?.GetValue<bool>()
        ?? entry["diagnostics"]!.AsArray().Any(diagnostic => diagnostic!["severity"]!.GetValue<string>() == "error");

    public static TheoryData<string> Cases() {
        var result = new TheoryData<string>();
        foreach (JsonNode? entry in Corpus())
            result.Add(entry!["id"]!.GetValue<string>());
        return result;
    }

    public static TheoryData<string> MalformedCases() {
        var result = new TheoryData<string>();
        foreach (JsonNode? entry in Corpus()) {
            if (HasExpectedErrors(entry!))
                result.Add(entry!["id"]!.GetValue<string>());
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(MalformedCases))]
    public void NativeMalformedCases_PreserveRecoveryModel(string id) {
        JsonNode entry = Corpus().Single(entry => entry!["id"]!.GetValue<string>() == id)!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry["source"]!.GetValue<string>(), ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        // Current native parsing retains the following call. Keep our strict missing-brace
        // diagnostic and discarded incomplete frame, with source-matched reviewed models.
        JsonNode? reviewed = s_referenceRecovery.GetValueOrDefault(id) ?? s_grammarById.GetValueOrDefault(id)
            ?? s_braceRecovery.SingleOrDefault(item => item!["id"]!.GetValue<string>() == id);
        if (reviewed is not null)
            Assert.Equal(entry["source"]!.GetValue<string>(), reviewed["source"]!.GetValue<string>());
        JsonNode expected = (reviewed?["model"] ?? entry["model"])!.DeepClone();
        CleanExpected(expected);
        JsonNode actual = Model(document);
        Assert.True(JsonNode.DeepEquals(expected, actual), id + "\nExpected: " + expected + "\nActual: " + actual);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void NativeCorpus_PreservesMeaningRecoveryAndOriginalSpans(string id) {
        JsonNode entry = Corpus().Single(entry => entry!["id"]!.GetValue<string>() == id)!;
        string source = entry["source"]!.GetValue<string>();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        bool expectedErrors = HasExpectedErrors(entry);
        Assert.Equal(expectedErrors, document.HasErrors);
        for (int row = 0; row < document.NodeCount; row++) {
            SourceSpan span = document.Row(row).Span;
            Assert.InRange(span.Start, 0, source.Length);
            Assert.InRange(span.End, span.Start, source.Length);
            Assert.True(document.Text(span).SequenceEqual(source.AsSpan(span.Start, span.Length)));
        }
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create or ZenUmlStatementKind.Async or ZenUmlStatementKind.Return) {
                ref ZenUmlStatementData data = ref statement.Node.Data<ZenUmlStatementData>();
                Assert.InRange(data.From, -1, document.NodeCount - 1);
                Assert.InRange(data.To, -1, document.NodeCount - 1);
                if (data.From >= 0)
                    Assert.Equal(SyntaxKind.ZenUmlParticipant, document.Row(data.From).Kind);
                if (data.To >= 0)
                    Assert.Equal(SyntaxKind.ZenUmlParticipant, document.Row(data.To).Kind);
            }
        }

        Assert.All(document.Diagnostics.ToArray(), diagnostic => {
            Assert.InRange(diagnostic.Span.Start, 0, source.Length);
            Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length);
        });
        if (expectedErrors)
            return;
        JsonNode expected = entry["model"]!.DeepClone();
        CleanExpected(expected);
        JsonNode actual = Model(document);
        Assert.True(JsonNode.DeepEquals(expected, actual), id + "\nExpected: " + expected + "\nActual: " + actual);
    }

    private static void CleanExpected(JsonNode node) {
        if (node is JsonObject obj) {
            obj.Remove("warnings");
            if (obj.ContainsKey("createdBy"))
                obj["createdBy"] = true;
            foreach (KeyValuePair<string, JsonNode?> child in obj.ToArray()) {
                if (child.Value is not null)
                    CleanExpected(child.Value);
            }
        }
        else if (node is JsonArray array) {
            foreach (JsonNode? item in array) {
                if (item is not null)
                    CleanExpected(item);
            }
        }
    }

    internal static JsonObject Model(MermaidDocument document) {
        ZenUmlDiagram diagram = default;
        foreach (ZenUmlDiagram item in document.Root.Children<ZenUmlDiagram>())
            diagram = item;
        var participantList = new List<ZenUmlParticipant>();
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                participantList.Add(participant);
        }

        ZenUmlParticipant[] participants = participantList.ToArray();
        var groupList = new List<ZenUmlGroup>();
        foreach (ZenUmlGroup group in diagram.Groups)
            groupList.Add(group);
        ZenUmlGroup[] groups = groupList.ToArray();
        string Name(ZenUmlParticipant participant) {
            return participant.Node.IsDefault ? "_STARTER_" : participant.GetNameText();
        }

        string GroupId(int row) {
            return "g:" + (Array.FindIndex(groups, group => group.Node.Index == row) + 1).ToString(CultureInfo.InvariantCulture);
        }

        JsonObject Member(ZenUmlParticipant participant) {
            var result = new JsonObject { ["id"] = Name(participant), ["label"] = participant.GetLabelText(), ["kind"] = participant.Kind.ToString().ToLowerInvariant(), ["explicit"] = participant.IsExplicit };
            if (!participant.ShortcodeSpan.IsEmpty)
                result["emoji"] = participant.Shortcode.ToString();
            if (participant.IsStarter)
                result["isStarter"] = true;
            Put(result, "annotator", participant.AnnotatorSpan);
            Put(result, "stereotype", participant.StereotypeSpan);
            Put(result, "color", participant.ColorSpan);
            if (participant.Width is float width)
                result["width"] = width;
            if (!participant.Group.Node.IsDefault)
                result["groupId"] = GroupId(participant.Group.Node.Index);
            if (!participant.Creation.Node.IsDefault)
                result["createdBy"] = true;
            return result;
        }
        void Put(JsonObject obj, string key, SourceSpan span) {
            if (!span.IsEmpty)
                obj[key] = document.Text(span).ToString();
        }
        JsonArray Statements(SyntaxChildren<ZenUmlStatement> statements) {
            var result = new JsonArray();
            foreach (ZenUmlStatement statement in statements) {
                string kind = statement.Kind == ZenUmlStatementKind.Reference ? "ref" : statement.Kind.ToString().ToLowerInvariant();
                var item = new JsonObject { ["kind"] = kind };
                if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Async or ZenUmlStatementKind.Create or ZenUmlStatementKind.Return) {
                    item["from"] = Name(statement.From);
                    item["to"] = Name(statement.To);
                }
                Put(item, "method", statement.MethodSpan);
                if (statement.MethodSpan.Start > 0)
                    item["method"] = statement.GetMethodText();
                if (statement.ArgumentsSpan.Start > 0)
                    item["args"] = statement.Arguments.ToString();
                if (statement.AssigneeSpan.Start > 0)
                    item["assignee"] = statement.GetAssigneeText();
                if (statement.AssigneeTypeSpan.Start > 0)
                    item["assigneeType"] = statement.GetAssigneeTypeText();
                Put(item, "label", statement.LabelSpan);
                if (statement.LabelSpan.Start > 0 && statement.Kind is ZenUmlStatementKind.Reference or ZenUmlStatementKind.Fragment)
                    item["label"] = statement.GetLabelText();
                if (statement.Kind == ZenUmlStatementKind.Return)
                    item["label"] = statement.GetLabelText();
                if (statement.Kind is ZenUmlStatementKind.Async or ZenUmlStatementKind.Divider)
                    item["label"] = document.Text(statement.LabelSpan).ToString();
                if (!statement.CommentSpan.IsEmpty)
                    item["comment"] = statement.GetCommentText();
                if (statement.HasExplicitArrow)
                    item["explicitArrow"] = true;
                if (statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create)
                    item["statements"] = Statements(statement.Statements);
                if (statement.Kind == ZenUmlStatementKind.Fragment) {
                    item["fragment"] = statement.Fragment.ToString().ToLowerInvariant();
                    var sections = new JsonArray();
                    foreach (ZenUmlSection section in statement.Sections) {
                        string sectionKind = section.KeywordSpan.IsEmpty ? "section"
                            : section.Kind == ZenUmlSectionKind.ElseIf ? "else if" : document.Text(section.KeywordSpan).ToString();
                        var branch = new JsonObject { ["kind"] = sectionKind, ["statements"] = Statements(section.Statements) };
                        Put(branch, "label", section.LabelSpan);
                        if (section.LabelSpan.Start > 0)
                            branch["label"] = section.GetLabelText();
                        sections.Add(branch);
                    }
                    item["sections"] = sections;
                }
                if (statement.Kind == ZenUmlStatementKind.Reference) {
                    item["label"] = statement.GetLabelText();
                    var names = new JsonArray();
                    foreach (ZenUmlReference reference in statement.References)
                        names.Add(Name(reference.Participant));
                    item["participants"] = names;
                }
                result.Add(item);
            }
            return result;
        }
        var model = new JsonObject { ["hasImplicitStarter"] = diagram.HasImplicitStarter };
        if (!diagram.Starter.Node.IsDefault)
            model["starter"] = Name(diagram.Starter);
        if (document.TryGetTitle(out SourceSpan title))
            model["title"] = document.Text(title).ToString();
        var members = new JsonArray();
        foreach (ZenUmlParticipant participant in participants)
            members.Add(Member(participant));
        model["participants"] = members;
        var containers = new JsonArray();
        foreach (ZenUmlGroup group in groups) {
            var names = new JsonArray();
            foreach (ZenUmlParticipant participant in group.Node.Children<ZenUmlParticipant>()) {
                if (participant.IsDeclaration)
                    names.Add(Name(participant));
            }

            var item = new JsonObject { ["id"] = GroupId(group.Node.Index), ["participants"] = names };
            Put(item, "label", group.LabelSpan);
            if (group.LabelSpan.Start > 0)
                item["label"] = group.GetLabelText();
            Put(item, "color", group.ColorSpan);
            containers.Add(item);
        }
        model["groups"] = containers;
        model["statements"] = Statements(diagram.Statements);
        foreach (SyntaxNode node in document.Descendants<SyntaxNode>()) {
            if (node.Kind is SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription) {
                ref PreambleData data = ref node.Data<PreambleData>();
                model[node.Kind == SyntaxKind.AccessibleTitle ? "accTitle" : "accDescr"] = document.Text(data.Value).ToString().Trim();
            }
        }
        return model;
    }
}
