using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Diagramma.Tests.Layout.Themes;

/// <summary>Mermaid's themes: their colors, how a source asks for them, and what is drawn with them.</summary>
[Collection(SerialImaging.Name)]
public sealed partial class ThemeTests {
    private const string Flow = "flowchart TD\nsubgraph s [Sub]\nA --> B\nend\nB -- label --> C";

    private static PixelScene Arrange(string source, PixelLayoutOptions? options = null) => MermaidDiagram.Arrange(source, options ?? new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });

    private static string Svg(string source, PixelLayoutOptions? options = null) => FlatSvg.EncodeToString(Arrange(source, options), new RasterOptions());

    private static string Hex(int rgb) => "#" + rgb.ToString("x6", System.Globalization.CultureInfo.InvariantCulture);

    public static TheoryData<string> Names() => ["default", "dark", "forest", "neutral", "base"];

    // Mermaid 12's calculation, which draws where the host has a classic theme or none; ThemeOptionTests has those of Mermaid 13.
    private static DiagramTheme Theme(string name) => ThemeVariables.Calculate(name)!;

    public static TheoryData<string> OneOfEachType() => [
        "flowchart LR\nA[One] -->|x| B{Two}", "sequenceDiagram\nAlice->>Bob: Hello\nloop x\nBob-->>Alice: Hi\nend", "classDiagram\nclass A{+int x}\nA <|-- B",
        "stateDiagram-v2\n[*] --> A\nA --> B: go\nstate C{\nx --> y\n}\nB --> C", "erDiagram\nA ||--o{ B : has\nA {\nint id\n}",
        "requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: sim\n}\ne - satisfies -> r", "usecase-beta\nactor User\nUser --> Login",
        "block\ncolumns 2\na[\"Alpha\"] block:g\nc[\"In\"]\nend\na --> c", "architecture-beta\ngroup api(cloud)[API]\nservice db(database)[Database] in api\nservice s(server)[Server] in api\ndb:L -- R:s",
        "C4Context\nPerson(a, \"A\", \"desc\")\nSystem(b, \"B\")\nRel(a, b, \"uses\")", "agentflow LR\nA --> B",
        "mindmap\nroot((Center))\n  Origins\n    History\n  Tools[Square]", "ishikawa-beta\nBlurry\n  Process\n    Focus\n  User", "kanban\ntodo[Todo]\n  a[A card that wraps over lines]\ndone[Done]",
        "journey\ntitle Day\nsection Work\nMake tea: 5: Me", "timeline\ntitle T\nsection S\n2002 : LinkedIn\n2004 : Facebook : Google", "eventmodeling\ntf 01 ui CartUI\ntf 02 cmd AddItem\ntf 03 evt ItemAdded",
        "treeView-beta\n\"root\"\n  \"src\"\n    \"a.cs\"", "json\n{\"a\": 1, \"b\": [1, 2]}", "railroad\na = sequence(terminal(\"x\"), nonterminal(\"bee\")) ;",
        "gantt\ntitle G\ndateFormat YYYY-MM-DD\nsection S\nOne :a, 2024-01-01, 5d", "pie showData\ntitle P\n\"a\" : 3\n\"b\" : 5", "quadrantChart\nx-axis L --> R\nquadrant-1 one\nP: [0.3, 0.6]",
        "xychart\ntitle X\nx-axis [a,b]\nbar [1,2]\nline [2,1]", "radar-beta\ntitle R\naxis a[\"A\"], b[\"B\"], c[\"C\"]\ncurve x[\"X\"]{1,2,3}", "sankey\n\nA,B,10\nA,C,5", "treemap\n\"A\"\n  \"x\": 10\n  \"y\": 20",
        "venn-beta\nset A\nset B\nunion A,B[\"AB\"]", "packet\n0-15: \"Source\"\n16-31: \"Dest\"", "cynefin-beta\ncomplex\n\"try it\"", "wardley-beta\ntitle W\ncomponent A [0.7, 0.6]\ncomponent B [0.3, 0.3]\nA -> B",
        "gitGraph\ncommit\nbranch d\ncommit\ncheckout main\nmerge d",
        "gitGraph TB:\ncommit tag: \"v1\"\nbranch d\ncommit type: REVERSE\ncheckout main\nmerge d", "swimlane-beta LR\nsubgraph s [Lane]\nsubgraph i [In]\nA --> B((Two))\nend\nend\nsubgraph t [Other]\nC(((Three)))\nend\nB --> C",
        "---\nconfig:\n  flowchart:\n    padding: 30\n---\nflowchart TD\nsubgraph s [Sub]\nA[One] --> B>Odd] & C((Circle)) & D(((Two))) & E{{Hex}} & F[(Cyl)] & G[[Sub]] & H([St])\nend", "zenuml\nA->B: hi", "info",
    ];

    /// <summary>
    /// A theme moves geometry only through its tokens (<see cref="ThemeTokens"/>), so the named themes that share them draw the same
    /// view, text places and sizes, outlined boxes and shapes that cast a shadow in every type, whatever their colours and palette
    /// slots. Neo and neo-dark share their tokens but not where the shadow falls (<see cref="Shadow_FallsWhereTheThemeWritesIt"/>).
    /// </summary>
    [Theory]
    [MemberData(nameof(OneOfEachType))]
    public void SameTokens_DrawTheSameGeometry(string source) {
        Dictionary<ThemeTokens, (string Name, string Geometry)> first = [];
        foreach (string name in (ReadOnlySpan<string>)["default", "dark", "redux", "redux-dark", "redux-color", "redux-dark-color", "neo", "neo-dark", "classic", "classic-dark", "forest", "neutral", "base"]) {
            string geometry = GeometryOf(Svg(Themed(name, source), new() { DefaultTheme = DiagramTheme.Default }));
            ThemeTokens tokens = Named(name).Tokens;
            if (!first.TryAdd(tokens, (name, geometry)))
                Assert.True(first[tokens].Geometry == geometry, $"{name} against {first[tokens].Name}:\n{geometry}\n---\n{first[tokens].Geometry}");
        }
        Assert.Equal(4, first.Count);
    }

    // Where 13.0.0's `dropShadow` puts it (specs/redux.ts, default.ts, neo.ts, neo-dark.ts); the classic family has none.
    [Theory]
    [InlineData("default", "4px 4px")]
    [InlineData("dark", "4px 4px")]
    [InlineData("redux", "4px 4px")]
    [InlineData("redux-dark-color", "4px 4px")]
    [InlineData("neo", "0 1px")]
    [InlineData("neo-dark", "1px 2px")]
    [InlineData("classic", null)]
    [InlineData("forest", null)]
    [InlineData("base", null)]
    public void Shadow_FallsWhereTheThemeWritesIt(string theme, string? offset) {
        foreach (string source in (string[])["flowchart TD\nA --> B", "gitGraph\ncommit tag: \"v\"\nbranch d\ncommit", "block\na b", "erDiagram\nA ||--|| B : x", "classDiagram\nA <|-- B"]) {
            string svg = Svg(Themed(theme, source), new() { DefaultTheme = DiagramTheme.Default });
            string[] offsets = [.. ShadowPlace().Matches(svg).Select(static match => match.Groups[1].Value).Distinct()];
            Assert.Equal(offset is null ? [] : [offset], offsets);
        }
    }

    [Theory]
    [InlineData("text")]
    [InlineData("brace")]
    [InlineData("braces")]
    public void Shadow_OfANodeWithoutABox_IsNone(string shape) {
        string svg = Svg(Themed("redux", $"flowchart TD\nZ[Top] --> A@{{ shape: {shape}, label: \"Bare\" }}"), new() { DefaultTheme = DiagramTheme.Default });
        Assert.Contains("Bare", svg);
        Assert.Single(ShadowPlace().Matches(svg));
        Assert.DoesNotContain("stroke-opacity", svg);
    }

    // Mermaid 13.0.0's shadow (`dropShadow`) on the outline of every box, and on nothing else: json's three boxes, timeline's section,
    // periods and events where the boxes are outlined (neither neo's nor the classic cScale boxes), requirement's two.
    [Theory]
    [InlineData("default", 3, 6, 2)]
    [InlineData("dark", 3, 6, 2)]
    [InlineData("redux", 3, 6, 2)]
    [InlineData("neo", 3, 0, 2)]
    [InlineData("neo-dark", 3, 0, 2)]
    [InlineData("classic", 0, 0, 0)]
    [InlineData("redux\n  themeVariables:\n    dropShadow: none", 0, 0, 0)]
    public void DropShadow_FallsFromTheBoxesOfJsonTimelineAndRequirement(string theme, int json, int timeline, int requirement) {
        string? filter = theme switch {
            "dark" => "drop-shadow(4px 4px 0 rgb(255 255 255 / 0.06))",
            "neo" => "drop-shadow(0 1px 2px rgb(0 0 0 / 0.25))",
            "neo-dark" => "drop-shadow(1px 2px 2px rgb(185 185 185 / 0.2))",
            _ => "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))",
        };
        foreach ((string source, int count) in (ReadOnlySpan<(string, int)>)[
            ("json\n{\"name\":\"x\",\"deps\":{\"a\":1,\"b\":[1,2]}}", json),
            ("timeline\n  section S\n  2002 : LinkedIn\n  2004 : Facebook : Google", timeline),
            ("requirementDiagram\n  requirement r {\n    id: 1\n  }\n  element e {\n    type: sim\n  }\n  e - satisfies -> r", requirement)]) {
            var svg = XDocument.Parse(Svg($"---\nconfig:\n  theme: {theme}\n---\n{source}", new() { DefaultTheme = DiagramTheme.Default }));
            XElement[] cast = [.. svg.Descendants().Where(static element => element.Attribute("filter") is not null)];
            Assert.Equal(count, cast.Length);
            Assert.All(cast, element => Assert.Equal(filter, (string?)element.Attribute("filter")));
        }
    }

    // The view Mermaid 13.0.0 draws; neo shares its tokens with no theme that has palette slots.
    [Theory]
    [InlineData("neo", "block\n  columns 3\n  a[\"Alpha\"] b[\"Beta wide label\"] c[\"Gamma\"]", 407, 51)]
    [InlineData("neo", "eventmodeling\n  tf 01 ui CartUI\n  tf 02 cmd AddItem\n  tf 03 evt ItemAdded", 508, 470)]
    [InlineData("neo", "ishikawa-beta\n  Blurry Photo\n    Process\n      Out of focus\n    User\n      Shaky hands\n", 300, 580)]
    [InlineData("neo", "journey\n  title My day\n  section Work\n    Make tea: 5: Me\n    Do work: 1: Me, Cat\n  section Home\n    Sit down: 3: Me", 838, 471)]
    [InlineData("neo", "kanban\n  todo[Todo]\n    a[Write some longer card text that wraps]\n    b[Two]\n  done[Done]\n    c[Three]", 422, 146)]
    [InlineData("neo", "mindmap\n  root\n    A{{Hex}}\n    B(Rounded one)", 401, 69)]
    [InlineData("neo", "sequenceDiagram\n  Alice->>Bob: Hello\n  Note over Alice: note\n  loop x\n  Bob-->>Alice: Hi\n  end", 450, 401)]
    [InlineData("neo", "timeline\n  title T\n  section S\n  2002 : LinkedIn\n  2004 : Facebook : Google", 895, 635)]
    [InlineData("classic", "railroad\n  a = sequence(terminal(\"x\"), nonterminal(\"bee\")) ;", 182.4f, 87.2f)]
    public void ThemeFontSize_SizesTheView(string theme, string source, float width, float height) {
        (float drawnWidth, float drawnHeight) = View($"---\nconfig:\n  theme: {theme}\n---\n{source}");
        Assert.Equal(width, drawnWidth, 1f);
        Assert.Equal(height, drawnHeight, 1f);
    }

    // The redux family's `nodePaddingX` and `nodePaddingY` are pixels, which `block.padding` does not move; the classic ones are multiples of it.
    [Theory]
    [InlineData("default", 431, 51)]
    [InlineData("classic", 616, 69)]
    public void BlockPadding_MovesOnlyThePaddingsTheThemeWritesInIt(string theme, float width, float height) {
        (float drawnWidth, float drawnHeight) = View($"---\nconfig:\n  theme: {theme}\n  block:\n    padding: 20\n---\nblock\n  columns 3\n  a[\"Alpha\"] b[\"Beta wide label\"] c[\"Gamma\"]");
        Assert.Equal(width, drawnWidth, 1f);
        Assert.Equal(height, drawnHeight, 1f);
    }

    // One node in Mermaid 13.0.0: the modern families' paddings are pixels, which `flowchart.padding` does not move; the classic one's follow it.
    [Theory]
    [InlineData("default", 5, "rect", 168, 57)]
    [InlineData("default", 5, "hex", 234, 65)]
    [InlineData("default", 5, "circle", 104, 104)]
    [InlineData("default", 5, "dbl-circ", 144, 144)]
    [InlineData("default", 5, "odd", 189, 57)]
    [InlineData("default", 5, "bang", 196, 81)]
    [InlineData("default", 5, "text", 144, 41)]
    [InlineData("default", 30, "rect", 168, 57)]
    [InlineData("default", 30, "hex", 234, 65)]
    [InlineData("default", 30, "circle", 104, 104)]
    [InlineData("default", 30, "dbl-circ", 144, 144)]
    [InlineData("default", 30, "odd", 189, 57)]
    [InlineData("default", 30, "bang", 196, 81)]
    [InlineData("default", 30, "text", 144, 41)]
    [InlineData("neo", 5, "rect", 168, 57)]
    [InlineData("neo", 5, "hex", 234, 65)]
    [InlineData("neo", 5, "circle", 104, 104)]
    [InlineData("neo", 5, "dbl-circ", 144, 144)]
    [InlineData("neo", 5, "odd", 189, 57)]
    [InlineData("neo", 5, "bang", 196, 81)]
    [InlineData("neo", 5, "text", 144, 41)]
    [InlineData("neo", 30, "rect", 168, 57)]
    [InlineData("neo", 30, "hex", 234, 65)]
    [InlineData("neo", 30, "circle", 104, 104)]
    [InlineData("neo", 30, "dbl-circ", 144, 144)]
    [InlineData("neo", 30, "odd", 189, 57)]
    [InlineData("neo", 30, "bang", 196, 81)]
    [InlineData("neo", 30, "text", 144, 41)]
    [InlineData("classic", 5, "rect", 156, 45)]
    [InlineData("classic", 5, "hex", 153, 40)]
    [InlineData("classic", 5, "circle", 104, 104)]
    [InlineData("classic", 5, "dbl-circ", 119, 119)]
    [InlineData("classic", 5, "odd", 147, 40)]
    [InlineData("classic", 5, "bang", 184, 69)]
    [InlineData("classic", 5, "text", 144, 43)]
    [InlineData("classic", 30, "rect", 256, 95)]
    [InlineData("classic", 30, "hex", 191, 65)]
    [InlineData("classic", 30, "circle", 129, 129)]
    [InlineData("classic", 30, "dbl-circ", 169, 169)]
    [InlineData("classic", 30, "odd", 179, 65)]
    [InlineData("classic", 30, "bang", 284, 119)]
    [InlineData("classic", 30, "text", 144, 43)]
    public void FlowchartPadding_MovesOnlyThePaddingsTheThemeWritesInIt(string theme, int padding, string shape, float width, float height) {
        (float drawnWidth, float drawnHeight) = View($"---\nconfig:\n  theme: {theme}\n  flowchart:\n    padding: {padding}\n---\nflowchart TD\nA@{{ shape: {shape}, label: \"Some label\" }}");
        Assert.Equal(width, drawnWidth, 1f);
        Assert.Equal(height, drawnHeight, 1f);
    }

    // Theme's "default" and "dark" are the classic ones.
    private static DiagramTheme Named(string name) => name switch {
        "default" => DiagramTheme.Default,
        "dark" => DiagramTheme.Dark,
        "classic" => Theme("default"),
        "classic-dark" => Theme("dark"),
        _ => ThemeVariables.Named(name, null) ?? Theme(name),
    };

    /// <summary><paramref name="source"/> under a named theme, in front matter of its own or the source's.</summary>
    private static string Themed(string name, string source) => source.StartsWith("---\nconfig:\n", StringComparison.Ordinal)
        ? source.Insert("---\nconfig:\n".Length, $"  theme: {name}\n") : $"---\nconfig:\n  theme: {name}\n---\n{source}";

    private static (float Width, float Height) View(string source) {
        string[] view = ViewBox().Match(Svg(source, new() { DefaultTheme = DiagramTheme.Default })).Value.TrimEnd('"').Split(' ');
        return (float.Parse(view[^2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(view[^1], System.Globalization.CultureInfo.InvariantCulture));
    }

    [GeneratedRegex(@"drop-shadow\((\S+ \S+)")]
    private static partial Regex ShadowPlace();

    [GeneratedRegex("viewBox=\"[^\"]*\"")]
    private static partial Regex ViewBox();

    [GeneratedRegex("<text[^>]*>[^<]*|<rect[^>]* stroke=[^>]*>|<[a-z]+[^>]* filter=\"[^>]*>")]
    private static partial Regex TextOrOutline();

    [GeneratedRegex(" (?:x|y|width|height|rx|font-size|stroke-width|text-anchor|transform|cx|cy|r|ry|points|d)=\"[^\"]*\"|(?<= )filter|>.+")]
    private static partial Regex Place();

    private static string GeometryOf(string svg) {
        var geometry = new System.Text.StringBuilder(ViewBox().Match(svg).Value);
        foreach (Match shape in TextOrOutline().Matches(svg)) {
            geometry.Append('\n');
            foreach (Match part in Place().Matches(shape.Value))
                geometry.Append(part.Value);
        }
        return geometry.ToString();
    }

    [Fact]
    public void ColorLists_AreReadOnlyCopies() {
        DiagramTheme shared = DiagramTheme.Default;
        foreach (IReadOnlyList<RgbaColor>? colors in (IReadOnlyList<RgbaColor>?[])[shared.Pie, shared.Git, shared.Series, shared.Scale, shared.Venn, shared.KanbanColumns, shared.QuadrantFills]) {
            Assert.False(colors is RgbaColor[]);
            Assert.False(colors is ICollection<RgbaColor>);
        }
        RgbaColor[] pie = [0x010203, 0x040506];
        DiagramTheme theme = shared with { Pie = pie };
        pie[0] = 0;
        Assert.Equal([0x010203, 0x040506], theme.Pie);
        Assert.Same(shared.Scale, theme.Scale);
        Assert.Same(theme.Pie, (theme with { Pie = theme.Pie }).Pie);
    }

    [Fact]
    public void Mermaid13Theme_IsOptInAndColorsGraphsAndCharts() {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        string flow = Svg("flowchart LR\nA --> B", options);
        Assert.Contains("fill=\"#ffffff\"", flow);
        Assert.Contains("stroke=\"#6a6fdc\"", flow);
        string pie = Svg("pie\n\"A\": 1\n\"B\": 2", options);
        Assert.Contains("fill=\"#e879f9\"", pie);
        Assert.Contains("fill=\"#2dd4bf\"", pie);
        Assert.Equal(0xececff, DiagramTheme.Classic.NodeFill);
    }

    [Theory]
    [InlineData("%%{init: {\"theme\": \"dark\"}}%%\n", 0x13141f)]
    [InlineData("%%{init: {\"themeVariables\": {\"background\": \"#123456\"}}}%%\n", 0x123456)]
    public void SourceTheme_PreservesOptedInMermaid13Layout(string preamble, int background) {
        string source = preamble + "xychart\nx-axis [A,B]\ny-axis 0 --> 10\nline [2,8]";
        PixelScene modern = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal((700, 500), modern.GetSize());
        Assert.Equal(background, modern.Theme!.Background);
        Assert.NotEqual(ThemeFamily.Classic, modern.Theme.Tokens.Family);
        // A classic host theme keeps its classic style and draws the xychart with Mermaid 13's one layout too.
        PixelScene classic = Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic });
        Assert.Equal(ThemeFamily.Classic, classic.Theme!.Tokens.Family);
        Assert.Equal((700, 500), classic.GetSize());
    }

    [Theory]
    [InlineData("classic", 0xececff, false)]
    [InlineData("classic-dark", 0x1f2020, true)]
    public void ClassicThemeNames_DrawVersion12Palettes(string name, int nodeFill, bool dark) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {name}\n---\nflowchart LR\nA --> B");
        DiagramTheme theme = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).Theme!;
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(nodeFill, theme.NodeFill);
        Assert.Equal(dark, theme.IsDark == true);
        Assert.Equal(nodeFill, DiagramTheme.FromMermaid(name)!.NodeFill);
    }

    [Theory]
    [InlineData("neo", 3)]
    [InlineData("neo-dark", 3)]
    [InlineData("redux", 12)]
    public void ModernThemeNames_TakeTheirFamilysRadius(string name, float radius) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {name}\n---\nstateDiagram-v2\nA --> B");
        DiagramTheme theme = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).Theme!;
        Assert.Equal(radius, theme.Tokens.Radius);
        Assert.Equal(0, theme.Tokens.DiamondRadius);
    }

    [Fact]
    public void AutoThemeName_DrawsTheDefaultTheme() {
        using var context = new MermaidParserContext();
        MermaidDocument auto = context.ParseReused("---\nconfig:\n  theme: auto\n---\nflowchart LR\nA --> B");
        MermaidDocument named = context.ParseReused("---\nconfig:\n  theme: default\n---\nflowchart LR\nA --> B");
        var host = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        DiagramTheme drawn = ThemeReader.Apply(auto, host).Theme!;
        Assert.Empty(auto.Diagnostics.ToArray());
        Assert.Equal(ThemeReader.Apply(named, host).Theme!.NodeFill, drawn.NodeFill);
        Assert.Equal(DiagramTheme.Default.NodeFill, drawn.NodeFill);
    }

    [Fact]
    public void NamedDefaultTheme_DrawsAGanttAsNoThemeDoes() {
        // Mermaid 13's `default` is the theme an unnamed diagram draws in: its task outline and `vert` marker are its
        // primaryBorderColor (#6a6fdc), not the redux family's #28253d.
        const string body = "gantt\ndateFormat YYYY-MM-DD\nsection S\nA :a1, 2026-01-01, 3d\nB :crit, done, after a1, 2d\n" +
            "C :active, 2026-01-03, 2d\nRelease :vert, 2026-01-04, 0d\n";
        var host = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Now = new DateTime(2026, 1, 4) };
        string Svg(string source) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, host), new RasterOptions());
        }

        string plain = Svg(body);
        Assert.Equal(plain, Svg("---\nconfig:\n  theme: default\n---\n" + body));
        Assert.Equal(plain, Svg("%%{init: {\"theme\": \"default\"}}%%\n" + body));
        Assert.DoesNotContain("#28253d", plain, StringComparison.Ordinal);
    }

    [Fact]
    public void AutoThemeName_FollowsADarkHost() {
        // Mermaid 13 draws `auto` as `dark` under a dark prefers-color-scheme; Diagramma's analogue is a dark host theme.
        // A document lasts until its context parses the next, so each of the three has its own.
        using var autoContext = new MermaidParserContext();
        using var darkContext = new MermaidParserContext();
        using var lightContext = new MermaidParserContext();
        foreach (string source in (string[])["---\nconfig:\n  theme: auto\n---\nflowchart LR\nA --> B",
            "%%{init: {'theme': 'auto'}}%%\nsequenceDiagram\nA->>B: hi", "---\nconfig:\n  theme: auto\n---\nagentflow\na[A] --> b[B]"]) {
            MermaidDocument auto = autoContext.ParseReused(source);
            MermaidDocument dark = darkContext.ParseReused(source.Replace("auto", "dark", StringComparison.Ordinal));
            MermaidDocument light = lightContext.ParseReused(source.Replace("auto", "default", StringComparison.Ordinal));
            foreach (DiagramTheme host in (DiagramTheme[])[DiagramTheme.Dark, DiagramTheme.ClassicDark]) {
                var options = new PixelLayoutOptions { DefaultTheme = host };
                DiagramTheme drawn = ThemeReader.Apply(auto, options).Theme!;
                Assert.True(drawn.DarkPage, source);
                Assert.Equal(ThemeReader.Apply(dark, options).Theme!.NodeFill, drawn.NodeFill);
            }
            // A light host draws it as default, the classic one too.
            foreach (DiagramTheme host in (DiagramTheme[])[DiagramTheme.Default, DiagramTheme.Classic]) {
                var options = new PixelLayoutOptions { DefaultTheme = host };
                Assert.Equal(ThemeReader.Apply(light, options).Theme!.NodeFill, ThemeReader.Apply(auto, options).Theme!.NodeFill);
            }
            Assert.Empty(auto.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void Mermaid13_BaseScaleRetainsDerivedHuePrecisionAndExplicitOverrides() {
        DiagramTheme modern = ThemeVariables.Calculate("base", mermaid13: true)!;
        DiagramTheme legacy = ThemeVariables.Calculate("base")!;
        Assert.Equal(0x77a3ff, modern.Scale[2]);
        Assert.NotEqual(modern.Scale[2], legacy.Scale[2]);
        var overrides = new Dictionary<string, string> { ["cScale1"] = "#123456", ["cScale2"] = "#abcdef" };
        DiagramTheme explicitScale = ThemeVariables.Calculate("base", overrides, mermaid13: true)!;
        Assert.Equal(0x123456, explicitScale.Scale[1]);
        Assert.Equal(0xabcdef, explicitScale.Scale[2]);
        var baseColors = new Dictionary<string, string> { ["secondaryColor"] = "#123456", ["tertiaryColor"] = "#abcdef" };
        DiagramTheme explicitBase = ThemeVariables.Calculate("base", baseColors, mermaid13: true)!;
        Assert.Equal(ThemeVariables.Adjust(0x123456, 0, 0, -25), explicitBase.Scale[1]);
        Assert.Equal(ThemeVariables.Adjust(0xabcdef, 0, 0, -25), explicitBase.Scale[2]);
    }

    // ----- colors

    [Theory]
    [InlineData(0xececff, 0, 0, -10, 0xb9b9ff)]
    [InlineData(0xececff, -160, 0, 0, 0xf9ffec)]
    [InlineData(0xff0000, 120, 0, 0, 0x00ff00)]
    [InlineData(0xff0000, -120, 0, 0, 0x0000ff)]
    [InlineData(0x808080, 90, 0, 0, 0x808080)]
    [InlineData(0x707070, 0, 0, 55, 0xfcfcfc)]
    [InlineData(0xffffff, 0, 0, 50, 0xffffff)]
    [InlineData(0x000000, 0, 0, -50, 0x000000)]
    public void Adjust(int color, double hue, double saturation, double lightness, int expected) =>
        Assert.Equal(Hex(expected), Hex(ThemeVariables.Adjust(color, hue, saturation, lightness)));

    /// <summary>A theme color over another: the components are <see cref="Diagramma.Styling.CssColor.TryReadComponents"/>'s (see CssColorTests), mixed by alpha.</summary>
    [Theory]
    [InlineData("#123", 0, 0x112233)]
    [InlineData("#ffffff80", 0, 0x808080)]
    [InlineData("rgba(255, 255, 255, 0.5)", 0, 0x808080)]
    public void Colors(string text, int under, int expected) {
        Assert.True(ThemeVariables.TryColor(text, under, out int color));
        Assert.Equal(Hex(expected), Hex(color));
    }

    [Fact]
    public void NotColors() => Assert.False(ThemeVariables.TryColor("url(x)", 0, out _));

    /// <summary><c>transparent</c> is a color now, as it is to khroma: it leaves what is under it.</summary>
    [Fact]
    public void TransparentShowsWhatIsUnder() {
        Assert.True(ThemeVariables.TryColor("transparent", 0x123456, out int color));
        Assert.Equal(new RgbaColor(0x123456, 0), new RgbaColor(color).Resolved);
    }

    // As written in Mermaid's theme files at 6374e52.
    [Fact]
    public void BuiltInColors() {
        Assert.Equal((0xececff, 0x9370db, 0x333333, 0xffffff, 0xffffde, 0xaaaa33, 0xfff5ad),
            (DiagramTheme.Classic.NodeFill, DiagramTheme.Classic.NodeStroke, DiagramTheme.Classic.Line, DiagramTheme.Classic.Background, DiagramTheme.Classic.ClusterFill, DiagramTheme.Classic.ClusterStroke, DiagramTheme.Classic.NoteFill));
        Assert.Equal((0x1f2020, 0xcccccc, 0xd3d3d3, 0x333333, 0xf9fffe), (DiagramTheme.ClassicDark.NodeFill, DiagramTheme.ClassicDark.NodeStroke, DiagramTheme.ClassicDark.Line, DiagramTheme.ClassicDark.Background, DiagramTheme.ClassicDark.Title));
        Assert.Equal((0xcde498, 0x13540c, 0x6eaa49), (DiagramTheme.Forest.NodeFill, DiagramTheme.Forest.NodeStroke, DiagramTheme.Forest.ClusterStroke));
        Assert.Equal((0xeeeeee, 0x999999, 0x666666, 0x707070), (DiagramTheme.Neutral.NodeFill, DiagramTheme.Neutral.NodeStroke, DiagramTheme.Neutral.Line, DiagramTheme.Neutral.ClusterStroke));
        Assert.Equal((0xfff4dd, 0x0b0b0b, 0x333333), (DiagramTheme.Base.NodeFill, DiagramTheme.Base.Line, DiagramTheme.Base.NodeText));
    }

    [Fact]
    public void DefaultPalettes_MatchMermaidRenderedColors() {
        // As 13.0.0 writes them (core/src/theme/specs/classic.ts).
        Assert.Equal([0x8686ff, 0xffff78, 0xd7ff86, 0xc286ff, 0xff86ff, 0xff86c2,
            0xff8686, 0xffc286, 0xc2ff86, 0x86ffc2, 0x86ffff, 0x86c2ff], DiagramTheme.Classic.Scale);
        Assert.Equal([0x0000ec, 0xdede00, 0x9dec00, 0x0076ec, 0x00ecec, 0x00ec76, 0xec00ec, 0xec0000], DiagramTheme.Classic.Git);
    }

    [Theory]
    [InlineData("default", new int[] { 0x5353ff, 0xffff45, 0xb5ff20, 0xff53ff, 0x53ffff, 0x45ff45, 0xff5353, 0x45ffff })]
    [InlineData("base", new int[] { 0xffc344, 0xc244ff, 0x5e92ff, 0x81ff44, 0xff4481, 0xff4481, 0x44ffc3, 0xffc344 })]
    [InlineData("forest", new int[] { 0x8cb42f, 0x6aff19, 0xa6cf47, 0x2fb457, 0xb4572f, 0x19ffae, 0x2f8cb4, 0x196aff })]
    [InlineData("dark", new int[] { 0x6a6e6e, 0xa40000, 0xcc2a91, 0x87a1a9, 0xbf7344, 0xeb2626, 0xb800e1, 0xfeab35 })]
    [InlineData("neutral", new int[] { 0x555555, 0xf4f4f4, 0x555555, 0xbbbbbb, 0x777777, 0x999999, 0xdddddd, 0xffffff })]
    public void VennPalettes_MatchMermaid(string name, int[] expected) {
        IReadOnlyList<RgbaColor> actual = Theme(name).Venn!;
        Assert.Equal(expected.Length, actual.Count);
        for (int i = 0; i < expected.Length; i++) {
            foreach (int shift in new[] { 0, 8, 16 }) {
                int difference = Math.Abs(((expected[i] >> shift) & 255) - ((actual[i].Rgb >> shift) & 255));
                Assert.InRange(difference, 0, name == "base" ? 1 : 0);
            }
        }
    }

    [Fact]
    public void VennPalettes_RespectThemeOverrides() {
        var overrides = new Dictionary<string, string> {
            ["primaryColor"] = "#ff0000",
            ["secondaryColor"] = "#00ff00",
            ["cScale1"] = "#123456",
            ["venn3"] = "#abcdef"
        };
        DiagramTheme standard = ThemeVariables.Calculate("default", overrides)!;
        Assert.Equal(DiagramTheme.Mermaid12.Venn![0], standard.Venn![0]);
        Assert.Equal(DiagramTheme.Mermaid12.Venn[1], standard.Venn[1]);
        Assert.Equal(0xabcdef, standard.Venn[2]);
        DiagramTheme basis = ThemeVariables.Calculate("base", overrides)!;
        Assert.Equal(0x660000, basis.Venn![0]);
        Assert.Equal(0x006600, basis.Venn[1]);
        Assert.Equal(0xabcdef, basis.Venn[2]);
        Assert.Equal(0x2e80d3, ThemeVariables.Calculate("dark", overrides)!.Venn![1]);
        Assert.Equal(0x123456, ThemeVariables.Calculate("neutral", overrides)!.Venn![1]);
        Assert.Equal(0xb3b3b3, ThemeVariables.Calculate("base", new Dictionary<string, string> { ["primaryColor"] = "#ffffff" })!.Venn![2]);
    }

    [Fact]
    public void VennPalettes_UseSourceVariablesAndSetStyles() {
        const string source = "---\nconfig:\n  theme: default\n  themeVariables:\n    venn2: '#123456'\n---\nvenn-beta\nset A\nset B\nset C\nstyle A fill:#abcdef\nstyle C fill:#ff0000,stroke:#00ff00";
        string svg = Svg(source);
        Assert.Contains("fill=\"#abcdef\"", svg);
        Assert.Contains("stroke=\"#abcdef\"", svg);
        Assert.Contains("fill=\"#123456\"", svg);
        Assert.Contains("stroke=\"#123456\"", svg);
        Assert.Contains("fill=\"#ff0000\"", svg);
        Assert.Contains("stroke=\"#00ff00\"", svg);
    }

    [Fact]
    public void DefaultPalettes_RespectExplicitOverridesButNotLatePrimaryChanges() {
        DiagramTheme theme = ThemeVariables.Calculate("default", new Dictionary<string, string> {
            ["primaryColor"] = "#ff0000",
            ["secondaryColor"] = "#00ff00",
            ["cScale0"] = "#123456",
            ["git0"] = "#abcdef"
        })!;
        Assert.Equal(0x123456, theme.Scale[0]);
        Assert.Equal(0xabcdef, theme.Git[0]);
        Assert.Equal(DiagramTheme.Mermaid12.Scale[1], theme.Scale[1]);
        Assert.Equal(DiagramTheme.Mermaid12.Scale[3], theme.Scale[3]);
        Assert.Equal(DiagramTheme.Mermaid12.Git[1], theme.Git[1]);
        Assert.Equal(DiagramTheme.Mermaid12.Git[3], theme.Git[3]);
    }

    [Fact]
    public void DefaultPalettes_AppearInThemedMindmapGitAndRadar() {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic };
        string mindmap = Svg("mindmap\n  Root\n    Branch", options);
        Assert.Contains("fill=\"#0000ec\"", mindmap);
        Assert.Contains("fill=\"#ffff78\"", mindmap);
        string git = Svg("gitGraph\ncommit\nbranch feature\ncommit", options);
        Assert.Contains("#0000ec", git);
        Assert.Contains("#dede00", git);
        string radar = Svg("radar-beta\naxis a,b,c\ncurve x{1,2,3}, y{3,2,1}", options);
        Assert.Contains("fill=\"#8686ff\"", radar);
        Assert.Contains("fill=\"#ffff78\"", radar);
    }

    [Fact]
    public void BaseFollowsItsPrimaryColor() {
        DiagramTheme theme = ThemeVariables.Calculate("base", new Dictionary<string, string> { ["primaryColor"] = "#ff0000", ["primaryTextColor"] = "#fff" })!;
        Assert.Equal((0xff0000, 0xffffff, 0x0000ff), (theme.NodeFill, theme.NodeText, theme.Pie[1]));
        Assert.Equal(Hex(0x1affff), Hex(theme.ClusterFill.Rgb));
        Assert.Equal(0x123456, ThemeVariables.Calculate("base", new Dictionary<string, string> { ["primaryColor"] = "#ff0000", ["nodeBkg"] = "#123456" })!.NodeFill);
        Assert.Equal(0xeeeeee, ThemeVariables.Calculate("base", new Dictionary<string, string> { ["darkMode"] = "true" })!.NodeText);
    }

    /// <summary>The borders of <c>base</c> are mixed from their fills (core/src/theme/spec.ts), as 13.0.0 draws them in Chromium.</summary>
    [Fact]
    public void BaseBorders_AreMixedFromTheirFills() {
        DiagramTheme theme = ThemeVariables.Calculate("base", mermaid13: true)!;
        Assert.Equal((0xd9cfbc, 0xd9cfbc, 0xd9cfbc), (theme.NodeStroke, theme.ActorStroke, theme.GanttTaskBorder!.Value));
        Assert.Equal((0xb2ac79, 0xd6c1df), (theme.NoteStroke, theme.ActivationStroke));
        Assert.Equal(0x333333, theme.SequenceSignal);
        Assert.Equal(0xffffde, theme.Railroad.TerminalFill);
        Assert.Equal(0xffffff, theme.EntityMarkerFill);
        Assert.Equal(0x2a6fff, theme.Venn![2]);
        DiagramTheme set = Of(("primaryBorderColor", "#112233"), ("noteBorderColor", "#445566"));
        Assert.Equal((0x112233, 0x112233, 0x445566), (set.NodeStroke, set.ActorStroke, set.NoteStroke));
        // The ink stays under darkMode, and gives way to the background's colour where it does not read on the fill.
        Assert.Equal(0x333333, Of(("darkMode", "true")).NodeText);
        Assert.Equal(0xf4f4f4, Of(("darkMode", "true"), ("primaryColor", "#224466")).NodeText);

        static DiagramTheme Of(params (string Name, string Value)[] set) {
            return ThemeVariables.Calculate("base", set.ToDictionary(pair => pair.Name, pair => pair.Value), mermaid13: true)!;
        }
    }

    [Fact]
    public void AVariableThatIsNotAColor_IsIgnored() =>
        Assert.Equal(DiagramTheme.ClassicDark.NodeFill, DiagramTheme.FromMermaid("dark", new Dictionary<string, string> { ["mainBkg"] = "blurple", ["fontSize"] = "16px" })!.NodeFill);

    // ----- what the source asks for

    [Theory]
    [InlineData("%%{init: {\"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {'theme': 'dark'}}%%\n" + Flow)]
    [InlineData("%%{init: {'theme': \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{initialize: {\"logLevel\": 5, \"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {\"theme\": \"\\u0064ark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {\"fontSize\": -1.5e+1, \"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {\"theme\": \"forest\"}}%%\n%%{init: {theme: forest}}%%\n%%{init: {\"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: { \"flowchart\": { \"curve\": \"linear\", \"x\": [1, {\"theme\": \"forest\"}] }, \"theme\": \"dark\" }}%%\n" + Flow)]
    [InlineData("%%{init: {\n  \"theme\": \"dark\"\n}}%%\n" + Flow)]
    [InlineData("---\nconfig:\n  theme: dark\n---\n" + Flow)]
    [InlineData("---\nconfig:\n  theme: 'dark' # not light\n---\n" + Flow)]
    [InlineData("---\nconfig:\n  flowchart:\n    theme: dark\n  theme: forest\n---\n" + Flow)]
    [InlineData("---\ntitle: x\nconfig: { theme: dark }\n---\n" + Flow)]
    [InlineData("---\nconfig:\n  theme: forest\n---\n%%{init: {\"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {\"theme\": \"forest\"}}%%\n%%{init: {\"theme\": \"dark\"}}%%\n" + Flow)]
    [InlineData("flowchart TD\n%%{init: {\"theme\": \"dark\"}}%%\nA --> B")]
    public void SourceThemes(string source) => Assert.Equal(DiagramTheme.ClassicDark.Background, Arrange(source).Theme!.Background);

    [Theory]
    [InlineData("%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#123456', 'lineColor': 'red'}}}%%\n" + Flow)]
    [InlineData("%%{init: {'theme': 'base'}}%%\n%%{init: {'themeVariables': {'primaryColor': 'rgb(18, 52, 86)', 'lineColor': '#f00'}}}%%\n" + Flow)]
    [InlineData("---\nconfig:\n  theme: base\n  themeVariables:\n    primaryColor: '#123456'\n    lineColor: \"red\" # bright\n---\n" + Flow)]
    [InlineData("---\nconfig:\n  theme: base\n  themeVariables: { primaryColor: '#123456', lineColor: red }\n---\n" + Flow)]
    [InlineData("---\nconfig:\n  themeVariables:\n    primaryColor: '#123456'\n    lineColor: red\n  theme: base\n---\n" + Flow)]
    public void SourceVariables(string source) {
        DiagramTheme theme = Arrange(source).Theme!;
        Assert.Equal((0x123456, 0xff0000), (theme.NodeFill, theme.Line));
    }

    [Theory]
    [InlineData(Flow)]
    [InlineData("%%{init: {\"flowchart\": {\"curve\": \"linear\"}}}%%\n" + Flow)]
    [InlineData("%%{init: {\"theme\": null}}%%\n" + Flow)]
    [InlineData("%%{init: {\"theme\" \"dark\"}}%%\n" + Flow)]
    [InlineData("%%{init: {{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{{}%%\n" + Flow)]
    [InlineData("%%{init}%%\n" + Flow)]
    [InlineData("%%{init: }%%\n" + Flow)]
    [InlineData("%%{init: []}%%\n" + Flow)]
    [InlineData("%%{init: \"dark\"}%%\n" + Flow)]
    [InlineData("%%{init: dark}%%\n" + Flow)]
    [InlineData("---\nconfig:\n  look: classic\n---\n" + Flow)]
    [InlineData("---\ntheme: dark\n---\n" + Flow)]
    public void NoTheme(string source) => Assert.Null(Arrange(source).Theme);

    // Mermaid 13 reads ' as " and then requires strict JSON; anything else ignores the whole directive with a warning.
    [Theory]
    [InlineData("{theme: dark}")]
    [InlineData("{\"theme\": dark}")]
    [InlineData("{\"theme\": \"dark\",}")]
    [InlineData("{\"theme\": \"dark\"} trailing")]
    [InlineData("{\"theme\": \"dark\" /* comment */}")]
    [InlineData("{\"theme\": \"dark\", \"wrap\": True}")]
    [InlineData("{\"theme\": \"dark\", \"fontSize\": 0x14}")]
    [InlineData("{\"theme\": \"dark\", \"fontSize\": .5}")]
    [InlineData("{\"theme\": \"dark\", \"fontSize\": 01}")]
    [InlineData("{\"theme\": \"dark\", \"fontSize\": 1.}")]
    [InlineData("{\"theme\": \"dark\", \"fontSize\": +5}")]
    [InlineData("{\"theme\": \"dark\", \"x\": NaN}")]
    [InlineData("{\"theme\": \"dark\", \"x\": [1,]}")]
    [InlineData("{\"theme\": \"dark\", \"x\": \"\\x\"}")]
    [InlineData("{\"theme\": \"dark\", \"x\": \"a\tb\"}")]
    [InlineData("{\"theme\": \"it's dark\"}")]
    [InlineData("{'the\"me': 'dark'}")]
    [InlineData("{\"theme\": \"dark\" \"x\": 1}")]
    [InlineData("{\"theme\": \"dark\"}{}")]
    public void NonJsonInit_IsIgnoredWithAWarning(string arguments) {
        string source = "%%{init: " + arguments + "}%%\n" + Flow;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.InvalidDirective), (warning.Severity, warning.Code));
        Assert.Equal(arguments, document.Text(warning.Span).ToString());
    }

    [Fact]
    public void UnknownTheme_IsTheNearestOneWithAWarning() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"theme\": \"redux-dark\"}}%%\n" + Flow);
        Assert.Equal(DiagramTheme.ClassicDark.Background, MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Theme!.Background);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(document.Diagnostics.ToArray()).Severity);
    }

    /// <summary>
    /// Under the Mermaid 13 host the redux and neo themes are drawn as 13.0.0 draws them, without a warning: a flowchart box in
    /// its mainBkg and nodeBorder, neo's in the gradient that replaces it, on its background (core/src/theme/specs/redux.ts, neo.ts,
    /// registry.ts THEME_NAMES).
    /// </summary>
    [Theory]
    [InlineData("redux", "#ffffff", "#28253d", "#ffffff")]
    [InlineData("redux-color", "#ffffff", "#28253d", "#ffffff")]
    [InlineData("redux-dark", "#111113", "#ffffff", "#333333")]
    [InlineData("redux-dark-color", "#111113", "#ffffff", "#333333")]
    [InlineData("neo", "#ffffff", "url(#diagramma-outline-0042ebffeb0042ff)", "#ffffff")]
    [InlineData("neo-dark", "#2a2020", "url(#diagramma-outline-0042ebffeb0042ff)", "#333333")]
    public void Mermaid13_NamedThemes_DrawTheirOwnPalette(string name, string fill, string stroke, string background) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {name}\n---\nflowchart LR\nA --> B\n");
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains($"fill=\"{fill}\" stroke=\"{stroke}\"", svg, StringComparison.Ordinal);
        Assert.Contains($"<rect width=\"100%\" height=\"100%\" fill=\"{background}\"", svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// The dark themes' notes, timeline title (<c>textColor</c>, not <c>titleColor</c>) and mindmap labels (<c>nodeBorder</c> in
    /// redux's rounded look), in the ink and, for a note, the fill of 13.0.0's render.
    /// </summary>
    [Theory]
    [InlineData("dark", "stateDiagram-v2\nA\nnote right of A : Mark", "#28253d", "#fef9c3")]
    [InlineData("dark", "classDiagram\nclass A\nnote for A \"Mark\"", "#28253d", "#fef9c3")]
    [InlineData("dark", "sequenceDiagram\nparticipant A\nnote over A: Mark", "#28253d", "#fef9c3")]
    [InlineData("dark", "timeline\ntitle Mark\n2000 : a", "#e8e9f7", null)]
    [InlineData("redux-dark", "timeline\ntitle Mark\n2000 : a", "#cccccc", null)]
    [InlineData("redux-dark-color", "timeline\ntitle Mark\n2000 : a", "#cccccc", null)]
    [InlineData("neo-dark", "timeline\ntitle Mark\n2000 : a", "#cccccc", null)]
    [InlineData("redux-dark", "mindmap\n Mark\n  a", "#ffffff", null)]
    [InlineData("redux-dark", "mindmap\n root\n  Mark", "#ffffff", null)]
    [InlineData("neo-dark", "mindmap\n root\n  Mark", "#e0dfdf", null)]
    public void Mermaid13_DarkThemes_WriteNotesTitlesAndMindmapsInTheirInk(string name, string body, string ink, string? fill) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange($"---\nconfig:\n  theme: {name}\n---\n{body}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        XElement label = Assert.Single(root.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Mark");
        Assert.Equal(ink, (string?)label.Attribute("fill"));
        if (fill is not null)
            Assert.Contains($"fill=\"{fill}\"", svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// redux-color and redux-dark-color paint each type as 13.0.0 does: a box takes its palette slot, in declaration order, the
    /// dark theme's in mainBkg under the slot's border; packet has one fill and one stroke, and timeline fills with the slot's
    /// border in light (shared/src/svg/document.ts paletteSlots, diagram-packet and diagram-timeline theme/table.ts).
    /// </summary>
    [Theory]
    [InlineData("redux-color", "classDiagram\nclass A\nclass B", "#fdf4ff #f0fdfa", "#e879f9 #2dd4bf")]
    [InlineData("redux-dark-color", "classDiagram\nclass A\nclass B", "#111113", "#e879f9 #2dd4bf")]
    [InlineData("redux-color", "erDiagram\nA\nB", "#fdf4ff #f0fdfa", "#e879f9 #2dd4bf")]
    [InlineData("redux-dark-color", "erDiagram\nA\nB", "#111113", "#e879f9 #2dd4bf")]
    [InlineData("redux-dark-color", "requirementDiagram\nrequirement r {\nid: 1\n}\nelement e {\ntype: x\n}", "#111113", "#e879f9 #2dd4bf")]
    [InlineData("redux-dark-color", "block-beta\nblock:g\na\nend", "#111113", "#e879f9 #ffffff")]
    [InlineData("redux-dark-color", "usecase-beta\nactor A\nA --> b", "#111113", "#a78bfa #2dd4bf")]
    [InlineData("redux-dark-color", "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: x", "#111113", "#e879f9 #2dd4bf")]
    [InlineData("dark", "usecase-beta\nactor A\nA --> b", "#23254a", "#a78bfa #2dd4bf")]
    [InlineData("redux-color", "packet-beta\n0-15: \"a\"\n16-31: \"b\"", "#efefef #000000", "#000000")]
    [InlineData("redux-dark-color", "packet-beta\n0-15: \"a\"\n16-31: \"b\"", "#333333 #e0dfdf", "#e0dfdf")]
    [InlineData("redux-color", "timeline\n2000 : a\n2001 : b", "#e879f9 #2dd4bf #ff91ff #302c49", "#e879f9 #2dd4bf #ff91ff #28253d")]
    [InlineData("redux-dark-color", "timeline\n2000 : a\n2001 : b", "#111113 #141417", "#e879f9 #2dd4bf #ff91ff #ffffff")]
    [InlineData("redux-color", "mindmap\n root\n  a\n  b", "#46ecd5 #ffb86a #28253d", "#f4a8ff #46ecd5")]
    [InlineData("redux-dark-color", "mindmap\n root\n  a\n  b\n  c", "#46ecd5 #ffb86a #dab2ff #1a0032", "#f4a8ff #46ecd5")]
    public void Mermaid13_PaletteThemes_PaintEachTypeInItsSlots(string name, string body, string fills, string strokes) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {name}\n---\n{body}\n");
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        foreach (string fill in fills.Split(' '))
            Assert.Contains($"fill=\"{fill}\"", svg, StringComparison.Ordinal);
        foreach (string stroke in strokes.Split(' '))
            Assert.Contains($"stroke=\"{stroke}\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("#232341", svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// A palette slot paints over the box colours of <c>themeVariables</c>, as 13.0.0 (paletteSlots), and a dark theme's slot is
    /// filled in the authored colour; a host's own colour wins over the slot, one colour at a time.
    /// </summary>
    [Fact]
    public void Mermaid13_PaletteSlots_BeatAuthoredBoxColoursAndYieldToTheHosts() {
        const string variables = "  themeVariables:\n    mainBkg: '#ddeeff'\n    nodeBorder: '#ff0000'\n    clusterBkg: '#ddeeff'\n    clusterBorder: '#ff0000'\n";
        const string group = "flowchart LR\nsubgraph g\n a@{shape: text}\nend", lane = "swimlane-beta LR\nsubgraph g\n a@{shape: text}\nend";
        foreach (string body in (string[])["classDiagram\nclass A", "erDiagram\nA", group, lane]) {
            foreach ((string name, string fill) in new[] { ("default", "#fdf4ff"), ("redux-color", "#fdf4ff"), ("redux-dark-color", "#ddeeff") }) {
                string drawn = Draw($"---\nconfig:\n  theme: {name}\n{variables}---\n{body}\n", DiagramTheme.Default);
                Assert.Contains($"\"{fill}\"", drawn, StringComparison.Ordinal);
                Assert.Contains("\"#e879f9\"", drawn, StringComparison.Ordinal);
                Assert.DoesNotContain("\"#ff0000\"", drawn, StringComparison.Ordinal);
            }
            string hosted = Draw(body + "\n", DiagramTheme.Default with { NodeFill = 0xddeeff, ClusterFill = 0xddeeff });
            Assert.Contains("\"#ddeeff\"", hosted, StringComparison.Ordinal);
            Assert.Contains("\"#e879f9\"", hosted, StringComparison.Ordinal);
        }

        static string Draw(string source, DiagramTheme theme) {
            using var context = new MermaidParserContext();
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }
    }

    [Theory]
    [InlineData("Dark", "dark")]
    [InlineData("REDUX-dark", "redux-dark")]
    [InlineData("Auto", "auto")]
    public void ATheme_IsReadInAnyCase(string name, string meant) {
        using var context = new MermaidParserContext();
        string source = $"---\nconfig:\n  theme: {name}\n---\nflowchart LR\nA --> B";
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions()));
        Diagnostic warning = Assert.Single(document.GetDiagnostics());
        Assert.Equal(DiagnosticCode.NotInMermaid, warning.Code);
        Assert.StartsWith($"This is drawn with the theme \"{meant}\".", warning.Message, StringComparison.Ordinal);
        Assert.Equal(source.Replace(name, meant, StringComparison.Ordinal), Assert.Single(MermaidDiagram.GetFixes(document)).Apply(source));
    }

    /// <summary>The warning has the name as it is written, what is drawn, the name that was probably meant and all there are.</summary>
    [Theory]
    [InlineData("forrest", "Theme \"forrest\" is not available; using default. Did you mean \"forest\"? There are: ")]
    [InlineData("solarized", "Theme \"solarized\" is not available; using default. There are: ")]
    [InlineData("\"null\"", "Theme \"null\" is not available; using base. There are: ")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz", "Theme \"abcdefghijklmnopqrstuvwxyzabcdefghijklmn\" is not available; using default. There are: ")]
    public void UnknownTheme_SaysWhatWasMeantAndWhatThereIs(string name, string start) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {name}\n---\nflowchart LR\nA --> B");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions()));
        string message = Assert.Single(document.GetDiagnostics()).Message;
        Assert.StartsWith(start, message, StringComparison.Ordinal);
        string[] names = message[start.Length..].TrimEnd('.').Split(", ");
        Assert.Contains("auto", names);
        // Every name of the list is one that the drawing takes, and no theme is missing.
        Assert.Equal(Enum.GetValues<MermaidTheme>().Length, names.Length);
        Assert.All(names, static known => {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused($"---\nconfig:\n  theme: {known}\n---\nflowchart LR\nA --> B");
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions()));
            Assert.Empty(document.GetDiagnostics());
        });
    }

    /// <summary>
    /// A name Mermaid 13.0.0 has no theme for draws its default theme, and the name "null" its base theme, in every type, from the
    /// root or the type's own section, with THEME_UNAVAILABLE at the name (core/src/theme/registry.ts resolveThemeName).
    /// </summary>
    [Theory]
    [InlineData("flowchart LR\nA --> B", null)]
    [InlineData("journey\ntitle T\nsection s\nA: 3: Me", null)]
    [InlineData("pie title T\n\"a\": 3", null)]
    [InlineData("pie title T\n\"a\": 3", "pie")]
    [InlineData("kanban\n t[Todo]\n  a[x]", null)]
    [InlineData("json-beta\n{\"a\":1}", null)]
    [InlineData("agentflow-beta\na[A] --> b[B]", null)]
    [InlineData("agentflow-beta\na[A] --> b[B]", "agentflow")]
    [InlineData("venn-beta\nset A\nset B", "venn")]
    public void Mermaid13_UnavailableTheme_IsTheDefaultInEveryType(string body, string? section) {
        foreach ((string name, string standIn) in new[] { ("nosuch", "default"), ("redux-foo", "default"), ("\"null\"", "base") }) {
            (string drawn, Diagnostic[] diagnostics, string at) = Draw(name);
            (string expected, Diagnostic[] none, _) = Draw(standIn);
            Assert.Equal(expected, drawn);
            Assert.Empty(none);
            Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.NotRendered), (Assert.Single(diagnostics).Severity, diagnostics[0].Code));
            Assert.Contains(name.Trim('"'), at, StringComparison.Ordinal);
        }

        (string, Diagnostic[], string) Draw(string name) {
            string setting = section is null ? $"  theme: {name}\n" : $"  theme: forest\n  {section}:\n    theme: {name}\n";
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused($"---\nconfig:\n{setting}---\n{body}\n");
            string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
            Diagnostic[] diagnostics = document.Diagnostics.ToArray();
            return (svg, diagnostics, diagnostics.Length == 0 ? "" : document.Text(diagnostics[0].Span).ToString());
        }
    }

    /// <summary>A theme that is no string changes nothing in 13.0.0, at the root or in a section; it is warned of here. Null is no setting.</summary>
    [Theory]
    [InlineData("42", true)]
    [InlineData("true", true)]
    [InlineData("null", false)]
    public void Mermaid13_ThemeThatIsNoName_KeepsTheTheme(string value, bool warns) {
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        foreach ((string section, string body) in new[] { ("flowchart", Flow), ("venn", "venn-beta\nset A\nset B"), ("agentflow", "agentflow-beta\na[A] --> b[B]") }) {
            string forest = Svg("%%{init: {\"theme\": \"forest\"}}%%\n" + body, options);
            foreach ((string settings, string expected) in new[] { ($"\"theme\": \"forest\", \"{section}\": {{\"theme\": {value}}}", forest), ($"\"theme\": {value}", Svg(body, options)) }) {
                using var context = new MermaidParserContext();
                MermaidDocument document = context.ParseReused($"%%{{init: {{{settings}}}}}%%\n{body}");
                Assert.Equal(expected, FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, options), new RasterOptions()));
                Assert.Equal(warns ? [DiagnosticCode.NotRendered] : [], document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code));
            }
        }
    }

    [Fact]
    public void Hosts_ChooseAndRefuse() {
        Assert.Equal(DiagramTheme.Forest, Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Forest }).Theme);
        string dark = "%%{init: {\"theme\": \"dark\"}}%%\n" + Flow;
        Assert.Equal(DiagramTheme.ClassicDark.Background, Arrange(dark, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Forest }).Theme!.Background);
        Assert.Null(Arrange(dark, new PixelLayoutOptions { Theme = DiagramTheme.Terminal }).Theme);
        Assert.Equal(DiagramTheme.Forest, Arrange(dark, new PixelLayoutOptions { Theme = DiagramTheme.Forest }).Theme);
        Assert.ThrowsAny<ArgumentException>(() => Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark with { Pie = [] } }));
        Assert.ThrowsAny<ArgumentException>(() => Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark with { Line = -1 } }));
        Assert.ThrowsAny<ArgumentException>(() => Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark with { Venn = [] } }));
        Assert.ThrowsAny<ArgumentException>(() => Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark with { Venn = [-1] } }));
    }

    // ----- what is drawn

    private static readonly Dictionary<string, (string Source, Func<DiagramTheme, int[]> Colors)> s_drawn = new() {
        ["flowchart"] = (Flow, static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb, t.NodeText.Rgb, t.ClusterFill.Rgb, t.ClusterStroke.Rgb, t.Title.Rgb, t.Line.Rgb, t.Text.Rgb]),
        ["state"] = ("stateDiagram-v2\n[*] --> A\nA --> B: x\nnote right of A: note", static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb, t.Line.Rgb, t.NoteFill.Rgb, t.NoteStroke.Rgb, t.NoteText.Rgb]),
        ["class"] = ("classDiagram\nA <|-- B\nnote for A \"note\"", static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb, (t.ClassText ?? t.NodeText).Rgb, t.NoteFill.Rgb]),
        ["er"] = ("erDiagram\nA ||--o{ B : has\nA {\nint id PK\n}", static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb, t.NodeText.Rgb, t.Text.Rgb]),
        ["requirement"] = ("requirementDiagram\nrequirement a {\nid: 1\n}", static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb]),
        ["mindmap"] = ("mindmap\n  r((Root))\n    a[A]", static t => [t.Git[0].Rgb, t.Scale[1].Rgb]),
        // Mermaid 13: a person is v12's #08427b and a relation the page's textColor in every theme (diagram-c4 theme/table.ts).
        ["c4"] = ("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"Knows\")", static t => [0x08427b, t.Text.Rgb]),
        ["sequence"] = ("sequenceDiagram\nparticipant A\nparticipant D@{ \"type\": \"database\" }\nA->>+D: hi\nnote over A: note\nD-->>-A: x\nloop again\nA->>D: y\nend",
            static t => [t.ActorFill.Rgb, t.ActorStroke.Rgb, t.ActorText.Rgb, t.NoteFill.Rgb, t.NoteText.Rgb, t.ActivationFill.Rgb, t.ActivationStroke.Rgb, t.Line.Rgb, t.Text.Rgb]),
        ["block"] = ("block\na[\"A\"] b\na --> b", static t => [t.NodeFill.Rgb, t.NodeStroke.Rgb, t.NodeText.Rgb, t.Line.Rgb]),
        // The group border: Mermaid 13's `inline(calloutBorder, primaryBorderColor)` (diagram-architecture theme/table.ts).
        ["architecture"] = ("architecture-beta\ngroup g(cloud)[G]\nservice a(server)[A] in g\nservice b(disk)[B]\na:R --> L:b", static t => [(t.ArchitectureGroupBorder ?? t.NodeStroke).Rgb]),
        ["pie"] = ("pie\ntitle T\n\"a\": 1\n\"b\": 2", static t => [t.Pie[0].Rgb, t.Pie[1].Rgb, (t.PieTitle ?? t.Title).Rgb]),
        ["git"] = ("gitGraph\ncommit\nbranch b\ncommit", static t => [t.Git[0].Rgb, t.Git[1].Rgb]),
        ["gantt"] = ("gantt\ndateFormat YYYY-MM-DD\na: a, 2026-01-01, 3d\nb: done, b, 2026-01-01, 3d\nc: active, c, 2026-01-01, 3d\nd: crit, d, 2026-01-01, 3d", static t => [t.Task.Rgb, t.TaskDone.Rgb, t.TaskActive.Rgb, t.TaskCritical.Rgb]),
        ["timeline"] = ("timeline\n2020 : a\n2021 : b", static t => t.TimelineClassicRules is null ? [t.Line.Rgb] : [t.Scale[0].Rgb, t.Scale[1].Rgb]),
        ["journey"] = ("journey\nsection s\na: 5: Me", static t => [t.Journey.Fill0!.Value]),
        // Column k takes kanbanColumn<k + 2>, cScale lightened 10 % (diagram-kanban theme/table.ts), unless the theme sets columns.
        ["kanban"] = ("kanban\n  t[T]\n    a[A]\n  d[D]", static t => t.KanbanColumns is { } columns ? [columns[2 % columns.Count].Rgb, columns[3 % columns.Count].Rgb]
            : [ThemeVariables.Adjust(t.Scale[2].Rgb, 0, 0, 10), ThemeVariables.Adjust(t.Scale[3].Rgb, 0, 0, 10)]),
        ["xychart"] = ("xychart\nbar [1, 2]\nline [2, 1]", static t => [t.Series[0].Rgb, t.Series[1].Rgb, (t.XyChartXAxisLine ?? t.Text).Rgb]),
        ["radar"] = ("radar-beta\naxis a, b, c\ncurve x{1, 2, 3}", static t => [t.Scale[0].Rgb]),
        ["sankey"] = ("sankey-beta\na,b,1", static t => [t.Text.Rgb]),
        // A section paints its leaves in cScale0; a lone top-level leaf is transparent, as in Mermaid 13.
        ["treemap"] = ("treemap\n\"s\"\n  \"a\": 1", static t => [t.Scale[0].Rgb]),
        ["packet"] = ("packet\n0-7: \"a\"", static t => [t.PacketBlockFill!.Value.Rgb, t.PacketLabel!.Value.Rgb]),
        ["quadrant"] = ("quadrantChart\nA: [0.5, 0.5]", static t => [t.QuadrantFills![0].Rgb, t.QuadrantFills![1].Rgb]),
    };

    public static TheoryData<string, string> Drawn() {
        var data = new TheoryData<string, string>();
        foreach (string type in s_drawn.Keys) {
            foreach (string theme in new[] { "default", "dark", "forest", "neutral", "base" })
                data.Add(type, theme);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Drawn))]
    public void EveryType_IsDrawnInTheThemesColors(string type, string name) {
        (string source, Func<DiagramTheme, int[]> colors) = s_drawn[type];
        DiagramTheme theme = Theme(name);
        string svg = Svg(source, new PixelLayoutOptions { DefaultTheme = theme });
        foreach (int color in colors(theme).Append(theme.Background.Rgb))
            Assert.True(svg.Contains(Hex(color), StringComparison.OrdinalIgnoreCase), $"{Hex(color)} is not in the {name} {type}.");
        // The host's foreground is not used for anything.
        Assert.DoesNotContain("#d4d4d4", name == "neutral" ? string.Empty : svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheSourcesOwnStyles_WinOverTheTheme(string name) {
        string svg = Svg(Flow + "\nstyle A fill:#010203,stroke:#040506,color:#070809\nlinkStyle 0 stroke:#0a0b0c", new PixelLayoutOptions { DefaultTheme = Theme(name) });
        foreach (string color in new[] { "#010203", "#040506", "#070809", "#0a0b0c" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheBackground_IsTheThemes_WhateverTheHostSays(string name) {
        PixelScene scene = Arrange(Flow, new PixelLayoutOptions { DefaultTheme = Theme(name) });
        foreach (int? background in (int?[])[null, 0x123456]) {
            var target = new RgbaRaster();
            scene.Rasterize(target, new RasterOptions { Background = background });
            Assert.Equal(Theme(name).Background, (target.Pixels.Span[0] << 16) | (target.Pixels.Span[1] << 8) | target.Pixels.Span[2]);
            Assert.Equal(255, target.Pixels.Span[3]);
        }
    }

    [Theory]
    [InlineData(ImageProtocol.Sixel)]
    [InlineData(ImageProtocol.Kitty)]
    [InlineData(ImageProtocol.ITerm2)]
    [InlineData(null)]
    public void EveryImage_DrawsTheSameWhateverTheHostsColors(ImageProtocol? protocol) {
        PixelScene scene = Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Forest });
        var renderer = new ImageRenderer();
        string Draw(int? background, int foreground, bool indexed) {
            var options = new ImageOptions { Protocol = protocol ?? default, IndexedPng = indexed, Raster = new RasterOptions { Background = background, Foreground = foreground } };
            return protocol is null ? Convert.ToBase64String(renderer.RenderPng(scene, options)) : renderer.RenderTerminal(scene, options);
        }
        Assert.Equal(Draw(null, 0xd4d4d4, false), Draw(0x102030, 0x405060, false));
        Assert.Equal(Draw(null, 0xd4d4d4, true), Draw(0x102030, 0x405060, true));
    }

    [Fact]
    public void DrawingAllocatesNothing() {
        PixelScene scene = Arrange(Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark });
        var renderer = new ImageRenderer();
        var output = new TextBufferWriter(1 << 20);
        var options = new ImageOptions { Protocol = ImageProtocol.Sixel };
        Assert.Equal(0, Allocations.Measure(() => {
            output.Clear();
            renderer.WriteTerminal(scene, output, options);
        }));
    }

    /// <summary>
    /// An authored <c>themeVariables.fontSize</c> is the text size of the types whose text follows it in Mermaid 13.0.0 (probed in
    /// each, modern and classic), and no size at all in the others, whose sizes are their configuration's. A host font of another
    /// size does not scale it.
    /// </summary>
    [Theory]
    [MemberData(nameof(OneOfEachType))]
    public void AuthoredFontSize_IsTheTextSizeOfTheTypesThatFollowIt(string source) {
        bool follows = !((string[])["usecase", "C4Context", "treeView", "gantt", "pie", "quadrantChart", "xychart", "sankey", "treemap", "venn", "packet", "cynefin", "wardley", "info"])
            .Any(source.StartsWith);
        foreach (string theme in (string[])["default", "classic", "neo"]) {
            string authored = Themed(theme + "\n  themeVariables:\n    fontSize: 19px", source);
            foreach (float host in (float[])[16, 32]) {
                var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = host } };
                Assert.Equal(follows, Svg(authored, options).Contains("font-size=\"19\"", StringComparison.Ordinal));
            }
        }
    }

    [Fact]
    public void Cells_HaveNoTheme() => Assert.Null(Arrange("%%{init: {\"theme\": \"dark\"}}%%\n" + Flow, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Mode = LayoutMode.Cells }).Theme);

    // Palettes a named theme of 13.0.0 resolves for its own types, read from its theme tables.
    [Theory]
    [InlineData("redux", "venn", new[] { 0xcccccc })]
    [InlineData("neo-dark", "venn", new[] { 0xe879f9, 0x2dd4bf })]
    [InlineData("neutral", "venn", new[] { 0xa1a1a1, 0xb0b0b0, 0x888888, 0xa1a1a1 })]
    [InlineData("classic-dark", "kanban", new[] { 0x383a3a, 0x3e0000, 0x771955, 0x546e76 })]
    [InlineData("redux-dark-color", "kanban", new[] { 0xee75ff, 0x18e7cb, 0xffa037, 0xc17fff })]
    [InlineData("base", "quadrant", new[] { 0x333333, 0x2e2e2e, 0x292929, 0x242424 })]
    [InlineData("classic", "quadrant", new[] { 0x131300, 0x0e0e00, 0x090900, 0x040400 })]
    [InlineData("redux-dark", "quadrant", new[] { 0xe0dfdf, 0xdbdada, 0xd6d5d5, 0xd1d0d0 })]
    [InlineData("neutral", "quadrant", new[] { 0x111111, 0x0c0c0c, 0x070707, 0x020202 })]
    public void NamedThemes_ResolveTheirTypesPalettes(string name, string type, int[] expected) {
        PixelScene scene = MermaidDiagram.Arrange("%%{init: {\"theme\": \"" + name + "\"}}%%\nkanban\n  a[A]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        DiagramTheme theme = scene.Theme!;
        int[] actual = type switch {
            "venn" => [.. theme.Venn!.Select(static color => color.Rgb)],
            "kanban" => [.. theme.KanbanColumns!.Select(static color => color.Rgb)],
            _ => [.. theme.QuadrantTexts!.Select(static color => color!.Value.Rgb)],
        };
        Assert.Equal(expected, actual[..expected.Length]);
    }

    // 13.0.0's `base`: a group title is the page's text colour, a treemap section's authored stroke keeps the theme's 0.4, and a
    // message number is the inverse of lineColor.
    [Theory]
    [InlineData("agentflow TB\nflow drafts[\"Drafts\"]\nend", "#333333\">Drafts", "#090600")]
    [InlineData("treemap\n\"M\":::imp\n  \"A\": 20\nclassDef imp fill:#f96,stroke:#123456;", "stroke=\"#123456\" stroke-width=\"2\" stroke-opacity=\"0.4\"", "#090600")]
    [InlineData("sequenceDiagram\nautonumber\nA->>B: x", "fill=\"#f4f4f4\">1<", "#ffffff")]
    public void Base_ColorsTheseAsTheReference(string body, string expected, string never) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\": \"base\"}}%%\n" + body,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains(expected, svg, StringComparison.Ordinal);
        Assert.DoesNotContain(never, svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// One variable under a named theme reaches what 13.0.0 draws from it there and nothing else (generated-config.mjs --themes):
    /// each pair is a colour that is drawn, or with a minus one that is not.
    /// </summary>
    [Theory]
    [InlineData("neo", "mainBkg", "sequenceDiagram\nA->>B: x", "#336699")]
    [InlineData("redux-dark", "nodeBorder", "sequenceDiagram\nA->>B: x", "#336699")]
    [InlineData("neo-dark", "textColor", "sequenceDiagram\nA->>B: x", "stroke=\"#336699\"")]
    [InlineData("redux-dark-color", "actorBkg", "sequenceDiagram\nA->>B: x", "#336699")]
    [InlineData("neo-dark", "noteBkgColor", "sequenceDiagram\nNote over A: x", "#7094b8")]
    [InlineData("neo", "noteBkgColor", "sequenceDiagram\nNote over A: x", "fill=\"#ffffff\">x<")]
    [InlineData("redux-dark", "primaryTextColor", "classDiagram\nclass A", "-#336699")]
    [InlineData("redux-dark", "textColor", "classDiagram\nclass A", "fill=\"#336699\"")]
    [InlineData("redux-dark", "canvasBkg", "stateDiagram-v2\nstate A {\n  B\n}", "-#336699")]
    [InlineData("forest", "canvasNodeBkg", "stateDiagram-v2\nstate A {\n  B\n}", "#336699")]
    [InlineData("redux", "canvasNodeBkg", "stateDiagram-v2\nstate A {\n  B\n}", "-#336699")]
    [InlineData("neo", "primaryTextColor", "packet\n0-7: \"a\"", "-#336699")]
    [InlineData("dark", "rowOdd", "erDiagram\nA {\n  int id\n}", "#336699")]
    [InlineData("redux-dark-color", "rowEven", "erDiagram\nA {\n  int id\n  int n\n}", "#336699")]
    [InlineData("redux-color", "rowOdd", "erDiagram\nA {\n  int id\n}", "-#336699")]
    [InlineData("forest", "mainBkg", "gitGraph\ncommit tag: \"v1\"\ncommit type: HIGHLIGHT", "-#336699")]
    [InlineData("classic", "primaryColor", "gitGraph\ncommit type: HIGHLIGHT", "#336699")]
    public void OneVariable_ReachesWhatTheThemeDrawsFromIt(string name, string variable, string body, string expected) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\": \"" + name + "\", \"themeVariables\": {\"" + variable + "\": \"#336699\"}}}%%\n" + body,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        if (expected[0] == '-')
            Assert.DoesNotContain(expected[1..], svg, StringComparison.Ordinal);
        else
            Assert.Contains(expected, svg, StringComparison.Ordinal);
    }

    /// <summary>`usecase.colorScheme: rotate` takes nothing from a theme without a palette (diagram-usecase render/paint.ts).</summary>
    [Theory]
    [InlineData("redux", false)]
    [InlineData("redux-dark", false)]
    [InlineData("classic", false)]
    [InlineData("redux-color", true)]
    public void RotatedUseCases_TakeAPaletteOnlyWhereTheThemeHasOne(string name, bool rotated) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {\"theme\": \"" + name + "\", \"usecase\": {\"colorScheme\": \"rotate\"}}}%%\nusecase\nactor User\nusecase(Sign in)\nUser --> usecase",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Equal(rotated, svg.Contains("#2dd4bf", StringComparison.Ordinal));
    }
}
