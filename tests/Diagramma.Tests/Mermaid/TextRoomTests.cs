using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Text drawings that failed at every width, so were refused as too large, though they are small: the cell layout had no port, row or
/// column for what they hold.
/// </summary>
public sealed class TextRoomTests {
    [Fact]
    public void FourEdgesBetweenTwoBlocks_AreAllDrawn() {
        string text = Draw("block\n  a-->b\n  a---b\n  a<-->b\n  a==>b", 40);
        Assert.Contains("▶", text, StringComparison.Ordinal);
        Assert.Contains("━", text, StringComparison.Ordinal);
        Assert.Equal(4, Heads(text));
    }

    [Fact]
    public void SpacesAroundOneRowOfBlocks_AreLeftOutWhereTheRowDoesNotFit() =>
        Assert.Equal(Draw("block\na", 40), Draw("block\nspace:100001\na\nspace:3", 40));

    [Fact]
    public void ParallelLabelledUseCaseRelations_KeepEveryLabelAndEnd() {
        string text = Draw("usecase-beta\nA -- one --> B\nA <-- two -- B\nA o-- three -- B\nA x-- four -- B\nA -- five --o B\nA -- six --x B\nA -- seven -- B", 80);
        foreach (string label in (string[])["one", "two", "three", "four", "five", "six", "seven"])
            Assert.Contains(label, text, StringComparison.Ordinal);
        Assert.Equal((1, 1, 2, 2), (Count(text, '▶'), Count(text, '◀'), Count(text, '●'), Count(text, '✕')));
    }

    [Theory]
    [InlineData("A --o B", "( A )─────●( B )")]
    [InlineData("A --x B", "( A )─────✕( B )")]
    [InlineData("A o-- B", "( A )●─────( B )")]
    [InlineData("A x-- B", "( A )✕─────( B )")]
    public void UseCaseCircleAndCrossEnds_AreDrawn(string relation, string expected) =>
        Assert.Contains(expected, Draw("usecase-beta\n" + relation, 80), StringComparison.Ordinal);

    [Fact]
    public void SequenceNameWithLineBreaks_IsWrittenOnLinesOfItsOwn() {
        string text = Draw("sequenceDiagram\nparticipant A as Read<br/>value\nA->>B: Go", 80);
        Assert.Contains("│Read │", text, StringComparison.Ordinal);
        Assert.Contains("│value│", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SequenceNoteLeftOfTheFirstParticipant_KeepsItsWordsWhole() {
        string text = Draw("sequenceDiagram\nparticipant A\nparticipant B\nnote left of A: Before\nnote right of B: After", 80);
        Assert.Contains("│Before│ ┆", text, StringComparison.Ordinal);
        Assert.Contains("┆ │After│", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ManyEdgesBetweenTwoC4Elements_KeepTheirLabels() {
        string text = Draw("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"r1\")\nRel(a, b, \"r2\")\nRel(a, b, \"r3\")\nRel(a, b, \"r4\")\nRel(a, b, \"r5\")\nRel(a, b, \"r6\")\nBiRel(a, b, \"r7\")", 80);
        for (int i = 1; i <= 7; i++)
            Assert.Contains("r" + i, text, StringComparison.Ordinal);
        Assert.Equal(8, Heads(text));
    }

    [Fact]
    public void CompositeStateWithALoopAndTwoExits_IsDrawn() {
        string text = Draw("stateDiagram\n[*] --> S1\nS1 --> S2 : Done\nS1 --> [*] : Aborted\nS2 --> S3 : Done\nS2 --> [*] : Aborted\nstate S3 {\n[*] --> L\nL --> L : New\nL --> P : Enough\n}\nS3 --> S3 : Failed\nS3 --> [*] : Saved\nS3 --> [*] : Aborted", 160);
        foreach (string label in (string[])["New", "Enough", "Failed", "Saved"])
            Assert.Contains(label, text, StringComparison.Ordinal);
    }

    [Fact]
    public void RuleOfADescribedState_GoesUnderItsWholeName() {
        string[] lines = Draw("stateDiagram-v2\nstate \"First<br/>Second\" as s\ns : Body", 80).Split('\n');
        int second = Array.FindIndex(lines, static line => line.Contains("Second", StringComparison.Ordinal));
        Assert.Contains("├", lines[second + 1], StringComparison.Ordinal);
        Assert.Contains("Body", lines[second + 2], StringComparison.Ordinal);
    }

    /// <summary>The edges along both sides of the boundary, and their labels, find room beside it.</summary>
    [Fact]
    public void EdgesRoundABoundary_FindRoomAtItsSides() {
        string text = MermaidDiagram.ArrangeText("""
        C4Container
        title Container diagram for Internet Banking System
        System_Ext(email_system, "E-Mail System", "The internal Microsoft Exchange system", $tags="v1.0")
        Person(customer, Customer, "A customer of the bank, with personal bank accounts", $tags="v1.0")
        Container_Boundary(c1, "Internet Banking") {
            Container(spa, "Single-Page App", "JavaScript, Angular", "Provides all the Internet banking functionality to customers via their web browser")
            Container_Ext(mobile_app, "Mobile App", "C#, Xamarin", "Provides a limited subset of the Internet banking functionality to customers via their mobile device")
            Container(web_app, "Web Application", "Java, Spring MVC", "Delivers the static content and the Internet banking SPA")
            ContainerDb(database, "Database", "SQL Database", "Stores user registration information, hashed auth credentials, access logs, etc.")
            ContainerDb_Ext(backend_api, "API Application", "Java, Docker Container", "Provides Internet banking functionality via API")
        }
        System_Ext(banking_system, "Mainframe Banking System", "Stores all of the core banking information about customers, accounts, transactions, etc.")
        Rel(customer, web_app, "Uses", "HTTPS")
        Rel(customer, spa, "Uses", "HTTPS")
        Rel(customer, mobile_app, "Uses")
        Rel(web_app, spa, "Delivers")
        Rel(spa, backend_api, "Uses", "async, JSON/HTTPS")
        Rel(mobile_app, backend_api, "Uses", "async, JSON/HTTPS")
        Rel_Back(database, backend_api, "Reads from and writes to", "sync, JDBC")
        Rel(email_system, customer, "Sends e-mails to")
        Rel(backend_api, email_system, "Sends e-mails using", "sync, SMTP")
        Rel(backend_api, banking_system, "Uses", "sync/async, XML/HTTPS")
        """)!.ToText(CellCharset.Unicode);
        foreach (string label in (string[])["Sends e-mails using", "Sends e-mails to", "Delivers", "Reads from and writes to", "XML/HTTPS]", "Mainframe Banking System"])
            Assert.Contains(label, text, StringComparison.Ordinal);
        Assert.True(text.Split('\n').Max(static line => line.Length) <= 240);
    }

    /// <summary>Two sibling nodes that point at each other's side are ranks across, wider than 240 columns, and fit one below the other.</summary>
    [Fact]
    public void BoundariesTooWideAcross_AreDrawnDown() {
        string text = MermaidDiagram.ArrangeText("""
        C4Deployment
        title Deployment Diagram for Internet Banking System - Live
        Deployment_Node(mob, "Customer's mobile device", "Apple IOS or Android"){
            Container(mobile, "Mobile App", "Xamarin", "Provides a limited subset of the Internet Banking functionality to customers via their mobile device.")
        }
        Deployment_Node(comp, "Customer's computer", "Microsoft Windows or Apple macOS"){
            Deployment_Node(browser, "Web Browser", "Google Chrome, Mozilla Firefox,<br/> Apple Safari or Microsoft Edge"){
                Container(spa, "Single Page Application", "JavaScript and Angular", "Provides all of the Internet Banking functionality to customers via their web browser.")
            }
        }
        Deployment_Node(plc, "Big Bank plc", "Big Bank plc data center"){
            Deployment_Node(dn, "bigbank-api*** x8", "Ubuntu 16.04 LTS"){
                Deployment_Node(apache, "Apache Tomcat", "Apache Tomcat 8.x"){
                    Container(api, "API Application", "Java and Spring MVC", "Provides Internet Banking functionality via a JSON/HTTPS API.")
                }
            }
            Deployment_Node(bb2, "bigbank-web*** x4", "Ubuntu 16.04 LTS"){
                Deployment_Node(apache2, "Apache Tomcat", "Apache Tomcat 8.x"){
                    Container(web, "Web Application", "Java and Spring MVC", "Delivers the static content and the Internet Banking single page application.")
                }
            }
            Deployment_Node(bigbankdb01, "bigbank-db01", "Ubuntu 16.04 LTS"){
                Deployment_Node(oracle, "Oracle - Primary", "Oracle 12c"){
                    ContainerDb(db, "Database", "Relational Database Schema", "Stores user registration information, hashed authentication credentials, access logs, etc.")
                }
            }
            Deployment_Node(bigbankdb02, "bigbank-db02", "Ubuntu 16.04 LTS") {
                Deployment_Node(oracle2, "Oracle - Secondary", "Oracle 12c") {
                    ContainerDb(db2, "Database", "Relational Database Schema", "Stores user registration information, hashed authentication credentials, access logs, etc.")
                }
            }
        }
        Rel(mobile, api, "Makes API calls to", "json/HTTPS")
        Rel(spa, api, "Makes API calls to", "json/HTTPS")
        Rel_U(web, spa, "Delivers to the customer's web browser")
        Rel(api, db, "Reads from and writes to", "JDBC")
        Rel(api, db2, "Reads from and writes to", "JDBC")
        Rel_R(db, db2, "Replicates data to")
        """)!.ToText(CellCharset.Unicode);
        foreach (string label in (string[])["Customer's mobile device", "bigbank-web*** x4", "Oracle - Secondary", "Replicates data to", "Makes API calls to"])
            Assert.Contains(label, text, StringComparison.Ordinal);
    }

    /// <summary>Two labelled links into one side of a box in a group: each has its own way to it, with a blank between them, not one round the box.</summary>
    [Fact]
    public void LinksIntoABoxInAGroup_ArriveApartOnOneSide() {
        string[] rows = Draw("flowchart TB\nsubgraph S\nb[a box with room for two labels]\nend\nx -->|first| b\ny -->|second| b", 80).Split('\n');
        string heads = Assert.Single(rows, static row => row.Contains('▼'));
        Assert.Equal(2, Count(heads, '▼'));
        Assert.InRange(heads.LastIndexOf('▼') - heads.IndexOf('▼'), 4, 20);
    }

    /// <summary>A link does not run over the place where another leaves its box: with "Requests" there the two read as one line with a branch, ┬.</summary>
    [Fact]
    public void LinkPastTheEndOfAnother_KeepsOffIt() {
        string text = Draw("""
            C4Container
            Person(customer, "Customer")
            System_Ext(email, "Email")
            System_Boundary(bank, "Bank") {
              Container(web, "Web", "Browser")
              Container(api, "API", ".NET")
              Container_Boundary(data, "Data") {
                ContainerDb(db, "Database", "SQL")
                ContainerQueue(queue, "Queue", "AMQP")
              }
            }
            System_Boundary(other, "Partner") {
              Container(service, "Service", "HTTP")
            }
            Rel(customer, web, "Uses")
            Rel(web, api, "Calls")
            Rel(api, db, "Reads")
            Rel(api, service, "Requests")
            """, 80);
        Assert.Contains("Requests", text, StringComparison.Ordinal);
        Assert.DoesNotContain("┬", text, StringComparison.Ordinal);
    }

    /// <summary>The links across the frames shut one of them in; drawn before the others it has its way, and the drawing fits the columns asked for.</summary>
    [Fact]
    public void LinkTheOthersShutIn_IsDrawnFirst() {
        string text = Draw("flowchart LR\nsubgraph g0\na0\na4\nend\nsubgraph g1\na1\na5\nend\nsubgraph g2\na2\na6\nend\na3 --> a4\na0 --> a6\na2 --> a4\na1 -->|l3| a2\na5 --> a2\na6 --> a3\na1 --> a4\na0 --> a6\na0 -->|l8| a6\na6 --> a1\na0 --> a3\na5 -->|l13| a2\na2 --> a5\na3 -->|l15| a5\na0 --> a2", 80);
        Assert.All(text.Split('\n'), static row => Assert.InRange(row.Length, 0, 80));
        Assert.Equal(15, Heads(text));
    }

    /// <summary>Where a thin line crosses a thick one each keeps its weight.</summary>
    [Fact]
    public void ThinLinkAcrossAThickOne_KeepsItsWeight() {
        string text = Draw("flowchart TD\na ==> x\na ==> y\na ==> z\nb --> x\nb --> y\nb --> z\nc --> x\nc --> y\nc --> z", 80);
        Assert.Contains("┿", text, StringComparison.Ordinal);
        Assert.Contains("╂", text, StringComparison.Ordinal);
        Assert.DoesNotContain("╋", text, StringComparison.Ordinal);
    }

    /// <summary>A link back beside one down runs straight, its label on it, though the label would have more room two columns on.</summary>
    [Fact]
    public void LinkBackWithAShortLabel_RunsStraight() =>
        Assert.Contains("   │ ▲\n   │ │\n   │ No\n   │ │\n   ▼ │\n", Draw("flowchart TD\nA[Start] --> B{Ready?}\nB -->|Yes| C[Done]\nB -->|No| A", 80), StringComparison.Ordinal);

    /// <summary>Every box of one rank linked to every one of the next, each link with a label: all are written whole, each on a row where it has room.</summary>
    [Theory]
    [InlineData("flowchart TD", 12, "a{0} -->|l{0}x{1}| b{1}\n")]
    [InlineData("erDiagram", 8, "A{0} ||--o{{ B{1} : l{0}x{1}\n")]
    public void EveryBoxLinkedToEveryOther_KeepsEveryLabel(string header, int count, string link) {
        var source = new System.Text.StringBuilder(header + "\n");
        for (int a = 0; a < count; a++)
            for (int b = 0; b < count; b++)
                source.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, link, a, b);
        using var context = new MermaidParserContext();
        TextScene? scene = MermaidDiagram.ArrangeText(context.Parse(source.ToString()), new TextLayoutOptions { Width = 240 });
        Assert.NotNull(scene);
        var labels = scene.Labels.ToArray().Select(static label => label.Text).ToHashSet();
        for (int a = 0; a < count; a++)
            for (int b = 0; b < count; b++)
                Assert.Contains($"l{a}x{b}", labels);
    }

    private static int Count(string text, char glyph) => text.AsSpan().Count(glyph);

    private static int Heads(string text) => Count(text, '▶') + Count(text, '◀') + Count(text, '▲') + Count(text, '▼');

    private static string Draw(string source, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        TextScene? scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width });
        Assert.True(scene is not null, string.Join(", ", document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)));
        return scene.ToText(CellCharset.Unicode);
    }
}
