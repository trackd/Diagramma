namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>Mermaid's C4 grid has four elements to a row, whatever the page; the drawing is scaled to the page, not reflowed.</summary>
public sealed class C4GridColumnTests {
    private const string Four = "C4Container\nContainer(a, \"Alpha\", \"C#\")\nContainer(b, \"Beta\", \"C#\")\nContainer(c, \"Gamma\", \"C#\")\nContainer(d, \"Delta\", \"C#\")\n";
    private const string LongLabel = "Rel(a, d, \"Sends a long description of everything\", \"asynchronous messages\")";

    private const string Banking = """
        C4Container
        System_Ext(email_system, "E-Mail System", "The internal Microsoft Exchange system")
        Person(customer, "Customer", "A customer of the bank, with personal bank accounts")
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
        Rel_Back(customer, email_system, "Sends e-mails to")
        Rel(spa, backend_api, "Uses", "async, JSON/HTTPS")
        Rel(mobile_app, backend_api, "Uses", "async, JSON/HTTPS")
        Rel_Back(database, backend_api, "Reads from and writes to", "sync, JDBC")
        Rel(backend_api, email_system, "Sends e-mails using", "sync, SMTP")
        Rel(backend_api, banking_system, "Uses", "sync/async, XML/HTTPS")
        """;

    [Fact]
    public void NarrowerBudgets_KeepFourColumns() {
        for (int width = 1200; width >= 200; width -= 100)
            Assert.Equal(4, Columns(Arrange(Four + LongLabel, width), "a", "b", "c", "d"));
    }

    [Fact]
    public void LabelsElsewhere_DoNotMoveNeighboursApart() {
        PixelGraph plain = Arrange(Four, null);
        PixelGraph labelled = Arrange(Four + LongLabel, null);
        Assert.Equal(Item(plain, "b").Left - Item(plain, "a").Right, Item(labelled, "b").Left - Item(labelled, "a").Right, 3);
    }

    [Fact]
    public void LabelsBetweenNeighbours_FitOnTheLineBetweenThem() {
        PixelGraph graph = Arrange(Four + "Rel(a, b, \"Sends a long description\")", null);
        LayeredGraph.Edge edge = graph.Graph.Edges[0];
        Assert.True(Item(graph, "b").Left - Item(graph, "a").Right >= edge.LabelWidth + 20);
        Assert.Equal(Item(graph, "c").Left - Item(graph, "b").Right, Item(graph, "d").Left - Item(graph, "c").Right, 3);
    }

    [Fact]
    public void ContainerDiagram_KeepsMermaidsFourColumnsOnAnOrdinaryPage() {
        PixelGraph page = Arrange(Banking, 800);
        PixelGraph natural = Arrange(Banking, null);
        Assert.Equal(natural.Graph.Width, page.Graph.Width);
        Assert.Equal(4, Columns(page, "spa", "mobile_app", "web_app", "database", "backend_api"));
    }

    private static int Columns(PixelGraph graph, params string[] ids) => ids.Select(id => MathF.Round(Item(graph, id).Left)).Distinct().Count();

    private static LayeredGraph.Item Item(PixelGraph graph, string id) {
        for (int i = 0; i < graph.Boxes.Count; i++) {
            if (graph.Boxes[i].Id == id)
                return graph.Graph.Items[i];
        }

        throw new InvalidOperationException(id);
    }

    private static PixelGraph Arrange(string source, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }, ref title));
        Assert.Empty(document.Diagnostics.ToArray());
        return graph;
    }
}
