using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlParserTests {
    [Fact]
    public void HeaderWithoutSeparator_RejectsTheSameLineStatementAtItsOriginalToken() {
        const string source = "zenuml Api.read()\r\nStore.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("Api", document.Text(diagnostic.Span).ToString());
        Assert.Equal(source.IndexOf("Api", StringComparison.Ordinal), diagnostic.Span.Start);
        int messages = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            messages++;
            Assert.Equal("Store", statement.To.Name.ToString());
            Assert.Equal("Store.read()", document.Text(statement.Node.Span).ToString());
        }
        Assert.Equal(1, messages);
    }

    [Fact]
    public void ReturnSemicolon_EndsTheOriginalLabelAndKeepsTheNextCallInItsOwner() {
        const string source = "zenuml\nApi.read(){return value; Store.load()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int returns = 0;
        int nested = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Return) {
                returns++;
                Assert.Equal("value", document.Text(statement.LabelSpan).ToString());
                Assert.Equal(source.IndexOf("value", StringComparison.Ordinal), statement.LabelSpan.Start);
                Assert.Equal("return value", document.Text(statement.Node.Span).ToString());
            }
            else if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal("Api", statement.From.Name.ToString());
                Assert.Equal(SyntaxKind.ZenUmlStatement, statement.Node.Parent.Kind);
                Assert.Equal("Store.load()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, returns);
        Assert.Equal(1, nested);
    }
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void KeywordMethodsAndMultiwordFrames_RetainTheirOriginalSourceRanges(string newline) {
        string source = "zenuml" + newline + "loop Read   3   orders {Api.return()}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int frames = 0;
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Fragment) {
                frames++;
                Assert.Equal("Read   3   orders", document.Text(statement.LabelSpan).ToString());
                Assert.Equal(source.IndexOf("Read", StringComparison.Ordinal), statement.LabelSpan.Start);
                Assert.Equal("loop Read   3   orders {Api.return()}", document.Text(statement.Node.Span).ToString());
            }
            else if (statement.Kind == ZenUmlStatementKind.Sync) {
                calls++;
                Assert.Equal("return", document.Text(statement.MethodSpan).ToString());
                Assert.Equal(source.IndexOf("return", StringComparison.Ordinal), statement.MethodSpan.Start);
                Assert.Equal("Api.return()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, frames);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void BranchWithoutBody_KeepsTheFrameAndFollowingCallsWithOriginalSources() {
        const string source = "zenuml\nClient.read(){if(ready){group Data {Api as \"Read service\"}\nApi.return()}else\nStore.read()}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int groups = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            groups++;
            Assert.Equal("Data", group.GetLabelText());
            Assert.Equal("group Data {Api as \"Read service\"}", document.Text(group.Node.Span).ToString());
            Assert.Equal(SyntaxKind.ZenUmlSection, group.Node.Parent.Kind);
        }
        Assert.Equal(1, groups);
        var calls = new List<string>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Fragment) {
                calls.Add("alt");
                var sections = new List<ZenUmlSection>();
                foreach (ZenUmlSection section in statement.Sections)
                    sections.Add(section);
                Assert.Equal(2, sections.Count);
                Assert.Equal("else", sections[1].Node.Text.ToString());
                foreach (ZenUmlStatement _ in sections[1].Statements)
                    Assert.Fail("The branch without a body must be empty.");
                continue;
            }
            Assert.Equal(ZenUmlStatementKind.Sync, statement.Kind);
            calls.Add(statement.To.Name.ToString());
            if (statement.To.GetNameText() == "Store") {
                Assert.Equal("Client", statement.From.GetNameText());
                Assert.Equal("Store.read()", statement.Node.Text.ToString());
            }
        }
        Assert.Equal(new[] { "Client", "alt", "Api", "Store", "End" }, calls);
        int declarations = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsDeclaration) {
                declarations++;
                Assert.Equal("Read service", participant.GetLabelText());
                Assert.Equal("Api as \"Read service\"", document.Text(participant.Node.Span).ToString());
            }
        }

        Assert.Equal(1, declarations);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ZenUmlIncompleteSection, warning.Code);
        Assert.Equal(new SourceSpan(source.IndexOf("else", StringComparison.Ordinal), 4), warning.Span);
    }
    [Theory]
    [InlineData("call")]
    [InlineData("group")]
    [InlineData("fragment")]
    public void UnclosedBody_RetainsTheCompleteOriginalOwnerRange(string id) {
        string body = id switch {
            "call" => "Api.read(){Store.load()",
            "group" => "group Storage {Api",
            _ => "if(ready){Api.read()",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ZenUmlUnclosedBlock, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal("{", document.Text(warning.Span).ToString());
        int owners = 0;
        foreach (ZenUmlDiagram node in document.Root.Children<ZenUmlDiagram>()) {
            foreach (SyntaxNode child in node.Node.Children<SyntaxNode>()) {
                if (child.Kind is SyntaxKind.ZenUmlStatement or SyntaxKind.ZenUmlGroup) {
                    owners++;
                    Assert.Equal(body, document.Text(child.Span).ToString());
                }
            }
        }

        Assert.Equal(1, owners);
    }

    [Fact]
    public void ReopenedParticipant_RetainsEachEffectiveFieldAtItsAuthoredSource() {
        const string first = "@Database <<data>> Api as \"Data API\" #red 120";
        const string source = "zenuml\n" + first + "\nApi #blue\nApi\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int identities = 0, declarations = 0, mentions = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsDeclaration)
                declarations++;
            else
                mentions++;
            if (!participant.IsCanonical)
                continue;
            identities++;
            Assert.Equal(ZenUmlParticipantKind.Database, participant.Kind);
            Assert.Equal("Data API", participant.GetLabelText());
            Assert.Equal("Data API", document.Text(participant.LabelSpan).ToString());
            Assert.Equal("Database", document.Text(participant.AnnotatorSpan).ToString());
            Assert.Equal("data", document.Text(participant.StereotypeSpan).ToString());
            Assert.Equal("#blue", document.Text(participant.ColorSpan).ToString());
            Assert.Equal(120, participant.Width);
            Assert.Equal("120", document.Text(participant.WidthSpan).ToString());
            Assert.False(participant.IsStarter);
        }
        Assert.Equal(1, identities);
        Assert.Equal(3, declarations);
        Assert.True(mentions > 0);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart header = Assert.Single(scene.Parts, part => part.Id == "Api");
        Assert.Equal(first, document.Text(header.SourceSpan!.Value).ToString());
    }

    [Fact]
    public void StarterStatus_SurvivesVisualKindsWithoutReactivatingAnOldStarter() {
        const string source = "zenuml\n@Actor @Starter Client\n@Starter Other\nClient\nApi.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int clients = 0, diagrams = 0, calls = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical && participant.GetNameText() == "Client") {
                clients++;
                Assert.Equal(ZenUmlParticipantKind.Actor, participant.Kind);
                Assert.True(participant.IsStarter);
                Assert.Equal(source.IndexOf("Starter", StringComparison.Ordinal), participant.StarterSpan.Start);
            }
        }

        foreach (ZenUmlDiagram diagram in document.Descendants<ZenUmlDiagram>()) {
            diagrams++;
            Assert.Equal("Other", diagram.Starter.GetNameText());
            Assert.False(diagram.HasImplicitStarter);
        }
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.Equal("Other", statement.From.GetNameText());
        }
        Assert.Equal(1, clients);
        Assert.Equal(1, diagrams);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void ParticipantGroupInsideCall_RetainsItsOriginalSyntaxParent() {
        const string body = "Api.read(){group Storage {Store}\nStore.load()}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
            count++;
            Assert.Equal(SyntaxKind.ZenUmlStatement, group.Node.Parent.Kind);
            Assert.Equal(ZenUmlStatementKind.Sync, group.Node.Parent.As<ZenUmlStatement>().Kind);
            Assert.Equal(body, document.Text(group.Node.Parent.Span).ToString());
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("async")]
    [InlineData("sync")]
    [InlineData("create")]
    [InlineData("empty-method")]
    [InlineData("escaped-method")]
    public void QuotedFinalToken_IsFullyOwnedByItsStatementSpan(string id) {
        string body = id switch {
            "async" => "Client->\"Api\"",
            "sync" => "Api.\"read\"",
            "create" => "new \"Api\"",
            "empty-method" => "Api.\"\"",
            _ => "Api.\"read\\\"value\"",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            count++;
            Assert.Equal(body, document.Text(statement.Node.Span).ToString());
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("escaped")]
    [InlineData("doubled")]
    public void QuotedAssignment_KeepsRawTargetSpanAndDecodedValue(string id) {
        (string? token, string? expected) = id switch {
            "empty" => ("\"\"", string.Empty),
            "escaped" => ("\"read\\nresult\"", "read\nresult"),
            _ => ("\"read\"\"result\"", "read\"result"),
        };
        string source = "zenuml\n" + token + " = Api.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int count = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            count++;
            Assert.True(statement.AssigneeSpan.Start > 0);
            Assert.Equal(token[1..^1], document.Text(statement.AssigneeSpan).ToString());
            Assert.Equal(expected, statement.GetAssigneeText());
            Assert.Equal(source[7..], document.Text(statement.Node.Span).ToString());
        }
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("\"Client Å\"", "Client Å")]
    [InlineData("\"\"", "")]
    public void QuotedIdentity_KeepsTheFullTokenAndSeparateRawValueSpan(string token, string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + token + "->Api: Read\nref(\"Read\"," + token + ")", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.GetNameText() == value) {
                Assert.Equal(token, document.Text(participant.Node.Span).ToString());
                Assert.Equal(value, document.Text(participant.NameSpan).ToString());
            }
        }

        foreach (ZenUmlReference reference in document.Descendants<ZenUmlReference>())
            Assert.Equal(token, document.Text(reference.Node.Span).ToString());
    }
    [Fact]
    public void ParticipantSafetyLimit_ReportsOriginalNameAndContextCanBeReused() {
        string source = "zenuml\n" + string.Join('\n', Enumerable.Range(0, 4097).Select(index => "P" + index));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ZenUmlParticipantLimit, diagnostic.Code);
        Assert.Equal("P4096", document.Text(diagnostic.Span).ToString());
        int participants = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical)
                participants++;
        }

        Assert.Equal(4096, participants);
        Assert.False(context.ParseReused("zenuml\nClient->Api: Read", ZenUmlParser.Instance).HasErrors);
    }

    [Fact]
    public void NestingSafetyLimit_SkipsDeepBodyAndRecoversFollowingTopLevelMessage() {
        string source = "zenuml\n" + string.Concat(Enumerable.Repeat("Api.run(){", 258)) + "Store.read()" + new string('}', 258) + "\nClient->Api: Recover";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ZenUmlNestingLimit);
        var messages = new List<ZenUmlStatement>();
        foreach (ZenUmlStatement message in document.Descendants<ZenUmlStatement>())
            messages.Add(message);
        Assert.Equal("Recover", document.Text(messages[^1].LabelSpan).ToString());
        Assert.Equal("Client", messages[^1].From.Name.ToString());
    }

    [Fact]
    public void TokenMutations_KeepAllRangesInsideTheOriginalSource() {
        const string ordinary = "zenuml\n@Actor Client\nApi.run(id){ if(ready){Store.read()} else {return retry} }\nClient->Api: Done";
        const string tokens = "\"'{}()<>:=/#\\\r\n\t;@😀";
        var random = new Random(19013);
        using var context = new MermaidParserContext();
        for (int iteration = 0; iteration < 4096; iteration++) {
            int position = random.Next(7, ordinary.Length);
            string source = ordinary[..position] + tokens[random.Next(tokens.Length)] + ordinary[(position + 1)..];
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            for (int row = 0; row < document.NodeCount; row++) {
                SourceSpan span = document.Row(row).Span;
                Assert.InRange(span.Start, 0, source.Length);
                Assert.InRange(span.End, span.Start, source.Length);
            }
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                Assert.InRange(diagnostic.Span.Start, 0, source.Length);
                Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, source.Length);
            }
        }
    }
    [Theory]
    [InlineData("zenuml", true)]
    [InlineData("zenuml\t", true)]
    [InlineData("zenuml-extra", false)]
    [InlineData("zenuml2", false)]
    [InlineData("ZENuml", false)]
    public void Header_RequiresTheExactCaseSensitiveKeyword(string source, bool expected) => Assert.Equal(expected, ZenUmlParser.Instance.CanParse(source));

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void CallsAndReturn_KeepOriginalMemberArgumentsAndEndpoints(string newline) {
        string source = "zenuml" + newline + "Api.run(id, \"a(b)\") {" + newline + "Store.read()" + newline + "return result" + newline + "}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var statements = new List<ZenUmlStatement>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            statements.Add(statement);
        Assert.Equal(3, statements.Count);
        Assert.Equal("run", document.Text(statements[0].MethodSpan).ToString());
        Assert.Equal("id, \"a(b)\"", document.Text(statements[0].ArgumentsSpan).ToString());
        Assert.True(statements[0].From.Node.IsDefault);
        Assert.Equal("Api", statements[1].From.Name.ToString());
        Assert.Equal("Store", statements[1].To.Name.ToString());
        Assert.Equal("Api", statements[2].From.Name.ToString());
        Assert.True(statements[2].To.Node.IsDefault);
        Assert.Equal(statements[0].Node.Index, statements[1].Node.Parent.Index);
    }

    [Fact]
    public void ReusedContext_DropsPriorIdentitiesStarterAndDiagnostics() {
        using var context = new MermaidParserContext();
        context.ParseReused("zenuml\n@Starter Old\n}", ZenUmlParser.Instance);
        MermaidDocument document = context.ParseReused("zenuml\nClient->Api: Read", ZenUmlParser.Instance);
        Assert.Empty(document.Diagnostics.ToArray());
        int members = 0;
        foreach (ZenUmlParticipant participant in document.Descendants<ZenUmlParticipant>()) {
            if (participant.IsCanonical) {
                members++;
                Assert.NotEqual("Old", participant.Name.ToString());
            }
        }

        Assert.Equal(2, members);
        foreach (ZenUmlDiagram diagram in document.Descendants<ZenUmlDiagram>()) {
            Assert.True(diagram.Starter.Node.IsDefault);
            Assert.False(diagram.HasImplicitStarter);
        }
    }

    [Fact]
    public void MissingTarget_ReportsAtOriginalTokenAndRetainsFollowingMessage() {
        const string source = "zenuml\nClient->: Bad\nClient->Api: Recover";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(":", document.Text(diagnostic.Span).ToString());
        var messages = new List<ZenUmlStatement>();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            messages.Add(statement);
        Assert.Equal("Recover", document.Text(Assert.Single(messages).LabelSpan).ToString());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlAllocationTests {
    [Theory]
    [InlineData("zenuml\nloop \"Read\\norders\" {Api.read()}", "loop", "loop [Read\norders]")]
    [InlineData("zenuml\nif(  original request  ){Api.read()}", "alt", "alt [original request]")]
    [InlineData("zenuml\nloop \"Read\"\"orders\" {Api.read()}", "loop", "loop [Read\"orders]")]
    public void GuardCaption_MaterializesOnlyItsRetainedResultString(string source, string keyword, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        SourceSpan guard = default;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Fragment)
                guard = statement.LabelSpan;
        }

        Assert.False(guard.IsEmpty);
        string value = string.Empty;
        long oneString = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
        long actual = Allocations.Measure(() => value = ZenUmlText.GuardLabel(document, keyword, guard), warmup: 256);
        Assert.Equal(oneString, actual);
        Assert.Equal(expected, value);
    }

    [Fact]
    public void GuardCaptionWithoutLabel_ReusesItsExistingKeyword() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nif{Api.read()}", ZenUmlParser.Instance);
        const string keyword = "alt";
        string value = string.Empty;
        Assert.Equal(0, Allocations.Measure(() => value = ZenUmlText.GuardLabel(document, keyword, default), warmup: 256));
        Assert.Same(keyword, value);
    }

    [Fact]
    public void WarmedCompoundGroupParsingAndPartReads_DoNotAllocateJoinedLabels() {
        const string source = "zenuml\ngroup \"Data\\nlayer\" #red and services {Api as \"Read service\"}\nApi.read()";
        using var context = new MermaidParserContext();
        Assert.False(context.ParseReused(source, ZenUmlParser.Instance).HasErrors);
        int length = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            foreach (ZenUmlGroup group in document.Descendants<ZenUmlGroup>()) {
                foreach (ZenUmlGroupLabelPart part in group.LabelParts)
                    length += part.TextSpan.Length;
            }
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(length > 0);
    }

    [Fact]
    public void CompoundGroupLabel_MaterializesOnlyItsRetainedResultString() {
        const string expected = "Data\nlayer and services";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\ngroup \"Data\\nlayer\" #red and services {Api}", ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlGroup group = default;
        int count = 0;
        foreach (ZenUmlGroup item in document.Descendants<ZenUmlGroup>()) {
            count++;
            group = item;
        }
        Assert.Equal(1, count);
        string value = string.Empty;
        long oneString = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
        long actual = Allocations.Measure(() => value = group.GetLabelText(), warmup: 256);
        Assert.Equal(oneString, actual);
        Assert.Equal(expected, value);
    }

    [Fact]
    public void WarmedTypedConfigurationAndPaintReads_DoNotAllocatePolicyStringsOrPalettes() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'zenuml':{'actorMargin':100,'mirrorActors':true},'themeVariables':{'zenumlMessageColor':'#123456'}}}%%\nzenuml\nClient->Api: Read");
        var options = new PixelLayoutOptions();
        int color = 0;
        float? margin = null;
        void Read() {
            margin = ZenUmlConfiguration.ZenUmlGeometry(document).ActorMargin;
            color = ZenUmlConfiguration.ZenUmlPaint(document, options)[ZenUmlThemeColors.Role.Message].Rgb;
        }
        Assert.Equal(0, Allocations.Measure(Read, warmup: 256));
        Assert.Equal(100, margin);
        Assert.Equal(0x123456, color);
    }
    [Theory]
    [InlineData("zenuml\n@Starter Client\nApi.run() {\nStore.read()\nreturn result\n}")]
    [InlineData("zenuml\n\"A\\pi\".run()\nApi->Store: Read\n\"Api\"->Store: Again")]
    [InlineData("zenuml\n\"A\"\"pi\".run()\n\"A\\\"pi\"->Store: Read")]
    [InlineData("zenuml\nloop Read   3   orders {Api.return()}\ncritical Protect data {Store.true()}")]
    [InlineData("zenuml\nClient.read(){if(ready){group Data {Api as \"Read service\"}\nApi.return()}else\nStore.read()}\nEnd.read()")]
    [InlineData("zenuml\nif(ready) // Invalid header comment\n{Api.read()}\nEnd.read()")]
    [InlineData("zenuml\nApi.read(){return value; Store.load()}\nEnd.read()")]
    public void WarmedCallsAndTypedReads_DoNotAllocateTokenOrIdentityStrings(string source) {
        using var context = new MermaidParserContext();
        int count = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                count += statement.MethodSpan.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(count > 0);
    }
}
