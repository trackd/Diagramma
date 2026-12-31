using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// Mermaid 13 lays every C4 diagram out on its grid (diagram-c4 layout/grid.ts): the elements in statement order four to a row,
/// the boundaries below them two to a row, under every theme and on every page. The crossings are Mermaid 13's own, counted
/// on its rendering of the same source (docs/syntax/c4.md, the component and container diagrams).
/// </summary>
public sealed class C4MermaidGridTests {
    private const string Component = """
        C4Component
        title Component diagram for Internet Banking System - API Application
        Container(spa, "Single Page Application", "javascript and angular", "Provides all the internet banking functionality to customers via their web browser.")
        Container(ma, "Mobile App", "Xamarin", "Provides a limited subset to the internet banking functionality to customers via their mobile device.")
        ContainerDb(db, "Database", "Relational Database Schema", "Stores user registration information, hashed authentication credentials, access logs, etc.")
        System_Ext(mbs, "Mainframe Banking System", "Stores all of the core banking information about customers, accounts, transactions, etc.")
        Container_Boundary(api, "API Application") {
            Component(sign, "Sign In Controller", "MVC Rest Controller", "Allows users to sign in to the internet banking system")
            Component(accounts, "Accounts Summary Controller", "MVC Rest Controller", "Provides customers with a summary of their bank accounts")
            Component(security, "Security Component", "Spring Bean", "Provides functionality related to singing in, changing passwords, etc.")
            Component(mbsfacade, "Mainframe Banking System Facade", "Spring Bean", "A facade onto the mainframe banking system.")
            Rel(sign, security, "Uses")
            Rel(accounts, mbsfacade, "Uses")
            Rel(security, db, "Read & write to", "JDBC")
            Rel(mbsfacade, mbs, "Uses", "XML/HTTPS")
        }
        Rel_Back(spa, sign, "Uses", "JSON/HTTPS")
        Rel(spa, accounts, "Uses", "JSON/HTTPS")
        Rel(ma, sign, "Uses", "JSON/HTTPS")
        Rel(ma, accounts, "Uses", "JSON/HTTPS")
        """;

    private const string Container = """
        C4Container
        title Container diagram for Internet Banking System
        System_Ext(email_system, "E-Mail System", "The internal Microsoft Exchange system")
        Person(customer, Customer, "A customer of the bank, with personal bank accounts")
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
        """;

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, 800f)]
    [InlineData(true, 800f)]
    public void ComponentDiagram_FillsMermaidsRowsUnderEveryThemeAndPage(bool modern, float? width) {
        PixelGraph graph = Draw(Component, modern, width);
        AssertRow(graph, "spa", "ma", "db", "mbs");
        AssertRow(graph, "sign", "accounts", "security", "mbsfacade");
        LayeredGraph.Item boundary = Item(graph, "api");
        Assert.True(boundary.Top > Item(graph, "spa").Bottom);
        Assert.True(boundary.Top > Item(graph, "mbs").Bottom);
        // Mermaid 13 draws two crossings: spa to accounts over ma to sign, and the two lines under the boundary's row.
        Assert.Equal(2, Crossings(graph));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerDiagram_FillsMermaidsRowsAndCrossesAsOften(bool modern) {
        PixelGraph graph = Draw(Container, modern, 800);
        AssertRow(graph, "email_system", "customer", "banking_system");
        AssertRow(graph, "spa", "mobile_app", "web_app", "database");
        Assert.True(Item(graph, "backend_api").Top > Item(graph, "spa").Bottom);
        Assert.Equal(Item(graph, "spa").Left, Item(graph, "backend_api").Left, 0.01f);
        Assert.True(Item(graph, "c1").Top > Item(graph, "customer").Bottom);
        // Mermaid 13 draws five.
        Assert.Equal(5, Crossings(graph));
    }

    [Fact]
    public void ClassicTheme_TakesTheGridItsRowsAndItsRoutes() {
        PixelGraph classic = Draw(Component, false, 800);
        PixelGraph modern = Draw(Component, true, 800);
        Assert.Equal(modern.Graph.Edges.Length, classic.Graph.Edges.Length);
        for (int i = 0; i < modern.Graph.Edges.Length; i++)
            Assert.Equal(modern.Drawn[i].Route.Length, classic.Drawn[i].Route.Length);
    }

    private static void AssertRow(PixelGraph graph, params string[] ids) {
        for (int i = 1; i < ids.Length; i++) {
            LayeredGraph.Item before = Item(graph, ids[i - 1]), item = Item(graph, ids[i]);
            Assert.True(item.Left > before.Right, $"{ids[i]} is not right of {ids[i - 1]}.");
            Assert.True(item.Top < before.Bottom && before.Top < item.Bottom, $"{ids[i]} is not in the row of {ids[i - 1]}.");
        }
    }

    private static int Crossings(PixelGraph graph) {
        int count = 0;
        for (int i = 0; i < graph.Drawn.Count; i++) {
            for (int j = i + 1; j < graph.Drawn.Count; j++)
                count += Crossings(graph.Drawn[i].Route, graph.Drawn[j].Route);
        }

        return count;
    }

    private static int Crossings(Vector2[] first, Vector2[] second) {
        int count = 0;
        for (int a = 1; a < first.Length; a++) {
            for (int b = 1; b < second.Length; b++) {
                if (Proper(first[a - 1], first[a], second[b - 1], second[b]))
                    count++;
            }
        }

        return count;

        static bool Proper(Vector2 p, Vector2 q, Vector2 r, Vector2 s) {
            return Turn(p, q, r) * Turn(p, q, s) < 0 && Turn(r, s, p) * Turn(r, s, q) < 0;
        }

        static float Turn(Vector2 a, Vector2 b, Vector2 c) {
            return ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        }
    }

    private static LayeredGraph.Item Item(PixelGraph graph, string id) {
        for (int i = 0; i < graph.Boxes.Count; i++) {
            if (graph.Boxes[i].Id == id)
                return graph.Graph.Items[i];
        }

        throw new InvalidOperationException(id);
    }

    private static PixelGraph Draw(string source, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, options, ref title));
        graph.Draw(new PixelSceneBuilder(), title, keep: true);
        Assert.Empty(document.Diagnostics.ToArray());
        return graph;
    }
}
