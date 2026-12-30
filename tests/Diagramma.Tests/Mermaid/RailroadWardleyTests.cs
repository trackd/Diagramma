using System.Globalization;
using System.Numerics;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Layout;

namespace Diagramma.Tests.Mermaid;

/// <summary>Railroad diagrams in their four syntaxes, and Wardley maps. How they are drawn is tested with the other new types too.</summary>
[Collection(SerialImaging.Name)]
public sealed class RailroadWardleyTests {
    internal const string Ebnf = "railroad-ebnf-beta\ntitle Sums\nexpr = term, { ('+' | '-'), term } ;\nfactor = number | \"(\" expr \")\" | name [ '(' args ')' ] | ? any char ? ;\nname ::= letter - 'x' (letter | digit)+ ; (* and *) /* so on */";
    internal const string Abnf = "railroad-abnf-beta\n; about dates\ndate = 4DIGIT \"-\" 2DIGIT *2WSP ;\nhex = \"0x\" 1*8HEXDIG / %x41-5A [\",\" hex];";
    internal const string Peg = "railroad-peg-beta\nstart <- !'end' word+ ('/' / .)* &eof ; # the end";
    internal const string Functions = "railroad-beta\nlist = sequence(terminal(\"[\"), optional(nonterminal('item')), zeroOrMore(choice(terminal(\",\"), special(\"gap\"))), oneOrMore(terminal(\"]\")));";
    internal const string Map = "wardley-beta\ntitle Tea\nsize [800, 500]\nevolution Idea@0.2 -> Custom@0.5 / Lab -> Product@1.0\nanchor Business [0.95, 0.63]\ncomponent Cup of Tea [0.79, 0.61] label [-60, 12]\ncomponent \"Tea (green)\" [0.63, 0.81] (buy)\ncomponent Kettle [0.43, 0.35] (build) (inertia)\ncomponent Power [0.10, 0.70] inertia\nBusiness -> Cup of Tea\nCup of Tea -.-> Tea (green); leaves\nCup of Tea +'boils'> Kettle\nKettle +<> Power\npipeline Power {\n  component Coal [0.6]\n  component Solar [0.85] label [0, 24]\n}\nevolve Kettle 0.62\nnote \"Faster\" [0.30, 0.05]\nannotations [0.9, 0.05]\nannotation 1,[0.5, 0.75] \"Watch\"\naccelerator Funding [0.75, 0.1]\ndeaccelerator Rules [0.2, 0.2]";

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)];

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    /// <summary>A rule's tree in one notation, whichever syntax it came from.</summary>
    private static string Shape(SyntaxChildren<RailroadAlternative> alternatives) {
        var text = new StringBuilder();
        foreach (RailroadAlternative alternative in alternatives) {
            text.Append(text.Length > 0 ? " | " : string.Empty);
            bool first = true;
            foreach (RailroadElement element in alternative.Elements) {
                text.Append(first ? string.Empty : " ");
                first = false;
                text.Append(element.IsException ? "-" : string.Empty).Append(element.Lookahead switch { RailroadLookahead.Positive => "&", RailroadLookahead.Negative => "!", _ => string.Empty });
                text.Append(element.Kind switch {
                    RailroadElementKind.Terminal => "'" + element.Text.ToString() + "'",
                    RailroadElementKind.NonTerminal => element.Text.ToString(),
                    RailroadElementKind.Special => "?" + element.Text.ToString() + "?",
                    _ => "(" + Shape(element.Alternatives) + ")",
                });
                if ((element.Minimum, element.Maximum) != (1, 1))
                    text.Append('{').Append(element.Minimum).Append(',').Append(element.Maximum?.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
        }
        return text.ToString();
    }

    private static List<string> Shapes(MermaidDocument document) => [.. All<RailroadRule>(document).Select(static rule => rule.Name.ToString() + ": " + Shape(rule.Alternatives))];

    [Theory]
    [InlineData(Ebnf, RailroadNotation.Ebnf, "expr: term (('+' | '-') term){0,}", "factor: number | '(' expr ')' | name ('(' args ')'){0,1} | ?any char?", "name: letter -'x' (letter | digit){1,}")]
    [InlineData(Abnf, RailroadNotation.Abnf, "date: DIGIT{4,4} '-' DIGIT{2,2} WSP{0,2}", "hex: '0x' HEXDIG{1,8} | '%x41-5A' (',' hex){0,1}")]
    [InlineData(Peg, RailroadNotation.Peg, "start: !'end' word{1,} ('/' | ?.?){0,} &eof")]
    [InlineData(Functions, RailroadNotation.Functions, "list: ('[' (item){0,1} ((',' | ?gap?)){0,} (']'){1,})")]
    public void Railroads_AreOneTree(string source, RailroadNotation notation, params string[] rules) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(notation, All<RailroadDiagram>(document).Single().Notation);
        Assert.Equal(rules, Shapes(document));
    }

    [Theory]
    [InlineData("railroad-ebnf-beta a=b;", "a: b")]
    [InlineData("railroad-ebnf-beta\na = b? c* d+ ;", "a: b{0,1} c{0,} d{1,}")]
    [InlineData("railroad-ebnf-beta\na = b?? ;", "a: b{0,1}")]
    [InlineData("railroad-ebnf-beta\na = b+? ;", "a: b{0,}")]
    [InlineData("railroad-ebnf-beta\na = b ? x ? ;", "a: b ?x?")]
    [InlineData("railroad-ebnf-beta\na = b - c? ;", "a: (b -c){0,1}")]
    [InlineData("railroad-ebnf-beta\na = b - c* ;", "a: (b -c){0,}")]
    [InlineData("railroad-ebnf-beta\na = b - c+ ;", "a: (b -c){1,}")]
    [InlineData("railroad-ebnf-beta\na = b - c?* ;", "a: (b -c){0,}")]
    [InlineData("railroad-ebnf-beta\na = b? - c ;", "a: b{0,1} -c")]
    [InlineData("railroad-ebnf-beta\na = b? - c+ ;", "a: (b{0,1} -c){1,}")]
    [InlineData("railroad-ebnf-beta\na = b - c - d? ;", "a: (b -c -d){0,1}")]
    [InlineData("railroad-ebnf-beta\na = b - c? - d ;", "a: (b -c){0,1} -d")]
    [InlineData("railroad-ebnf-beta\na = b - c? - d* ;", "a: ((b -c){0,1} -d){0,}")]
    [InlineData("railroad-ebnf-beta\na = (b - c)? ;", "a: (b -c){0,1}")]
    [InlineData("railroad-ebnf-beta\na = b - (c?) ;", "a: b -(c{0,1})")]
    [InlineData("railroad-ebnf-beta\na = b - [c] ;", "a: b -(c){0,1}")]
    [InlineData("railroad-ebnf-beta\na = (b | c) - {d | e}? ;", "a: ((b | c) -(d | e){0,}){0,1}")]
    [InlineData("railroad-ebnf-beta\na = x, b - c?, y | z ;", "a: x (b -c){0,1} y | z")]
    [InlineData("railroad-ebnf-beta\na = b? ;\nc = d? ;", "a: b{0,1}", "c: d{0,1}")]
    [InlineData("railroad-ebnf-beta\na = 'x;y' | \"it\\\"s\" ;", "a: 'x;y' | 'it\\\"s'")]
    [InlineData("railroad-ebnf-beta\na =\n  b\n  %% not this\n  | c\n;", "a: b | c")]
    [InlineData("railroad-ebnf-beta\na = [ { b } ] ;", "a: ((b){0,}){0,1}")]
    [InlineData("railroad-ebnf\na = b ;", "a: b")]
    [InlineData("railroad-abnf-beta\na = *b 1*c *2d 3e ;", "a: b{0,} c{1,} d{0,2} e{3,3}")]
    [InlineData("railroad-abnf-beta\na = 2[b] ;", "a: (b){0,2}")]
    [InlineData("railroad-abnf-beta\na = \"\\\" / %d13.10 / %b1 ;", "a: '\\' | '%d13.10' | '%b1'")]
    [InlineData("railroad-abnf-beta\na = b;\n; c\nd = e;", "a: b", "d: e")]
    [InlineData("railroad-abnf-beta\na = b ; not the end\n;", "a: b")]
    [InlineData("railroad-peg-beta\na <- b / c d? ;", "a: b | c d{0,1}")]
    [InlineData("railroad-peg-beta\na <- &(b / c) . ;", "a: &(b | c) ?.?")]
    [InlineData("railroad-beta\na = terminal('x');\nb = choice(terminal('y'));", "a: 'x'", "b: ('y')")]
    [InlineData("railroad-ebnf-beta\ntitle T %% c\nsecond = b ;", "second: b")]
    [InlineData("railroad-ebnf-beta%% comment\na = b ;", "a: b")]
    [InlineData("railroad-ebnf-beta\ntitle\naccDescr {\n x\n}\naccTitle: T\na = b ;", "a: b")]
    [InlineData("railroad-ebnf-beta\na = b ---\nnot: this\n---\nc ;", "a: b c")]

    [InlineData("railroad-ebnf-beta\na = \"<b c=\"d\">\" ;", "a: '<b c=\"d\">'")]
    [InlineData("railroad-beta\nchoices = terminal('x');\nrailroad = terminal('y');", "choices: 'x'", "railroad: 'y'")]
    public void RailroadRules_AreRead(string source, params string[] rules) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(rules, Shapes(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Theory]
    [InlineData("railroad-ebnf-beta\na b ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\n= b ;", DiagnosticCode.InvalidIdentifier)]
    [InlineData("railroad-ebnf-beta\na = ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b | ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b , ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = (b ;", DiagnosticCode.UnbalancedBracket)]
    [InlineData("railroad-ebnf-beta\na = b - ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na <- b ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = 'b ;", DiagnosticCode.UnterminatedString)]
    [InlineData("railroad-ebnf-beta\na = b (* c ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b /* c ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b\u00a0c ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b\u2028c ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-ebnf-beta\na = b ;\ntitle = c ;", DiagnosticCode.InvalidIdentifier)]
    [InlineData("railroad-beta\nchoice = terminal('b');", DiagnosticCode.InvalidIdentifier)]
    [InlineData("railroad-peg-beta\na <- #x; b ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-peg-beta\na <- b?* ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-abnf-beta\na = b; c = d;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-abnf-beta\na = 2* 3 b ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-peg-beta\na <- [b] ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-peg-beta\na <- ! ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-abnf-beta\na = 'b' ;", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-beta\na = what('b');", DiagnosticCode.InvalidIdentifier)]
    [InlineData("railroad-beta\na = terminal(b);", DiagnosticCode.UnexpectedToken)]
    [InlineData("railroad-beta\na = optional(terminal('b'), terminal('c'));", DiagnosticCode.UnbalancedBracket)]
    public void MalformedRules_ReportOnce_AndTheNextIsRead(string source, DiagnosticCode code) {
        string next = source.StartsWith("railroad-peg", StringComparison.Ordinal) ? "\nlater <- z ;" : source.StartsWith("railroad-beta", StringComparison.Ordinal) ? "\nlater = terminal('z');" : "\nlater = z ;";
        using MermaidDocument document = Parse(source + next);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Contains("later", Shapes(document)[^1], StringComparison.Ordinal);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    [Fact]
    public void RailroadStrings_DoNotEscapeALineBreak() {
        using MermaidDocument document = Parse("railroad-beta\na = terminal('b\\\nc');");
        Assert.Equal(DiagnosticCode.UnterminatedString, Codes(document)[0]);
    }

    [Theory]
    [InlineData(Ebnf)]
    [InlineData(Abnf)]
    [InlineData(Peg)]
    [InlineData(Functions)]
    [InlineData("railroad-ebnf-beta\na = (b | c) - d* - e+, f ;")]
    public void ReusedContext_ParsesRailroadsWithoutAllocating(string source) {
        using var context = new MermaidParserContext();
        Assert.Empty(context.Parse(source).Diagnostics.ToArray());
        Assert.Equal(0, Allocations.Measure(() => context.Parse(source)));
    }

    [Fact]
    public void RailroadRule_WithoutItsSemicolon_EndsAtTheNextRule() {
        using MermaidDocument document = Parse("railroad-ebnf-beta\na = b\nc = d ;");
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.UnexpectedToken, new SourceSpan(24, 0)), (diagnostic.Code, diagnostic.Span));
        Assert.Equal("c: d", Shapes(document)[^1]);
    }

    /// <summary>
    /// Mermaid 13.0.0's wardley limits (diagram-wardley limits.spec.ts): anchors and components, a pipeline's included, count
    /// against maxNodes and links against maxEdges; the one error is at the first over the cap; 10,000 nodes by default.
    /// </summary>
    [Theory]
    [InlineData(5, 0, null)]
    [InlineData(2, 0, "component B")]
    [InlineData(4, 0, "component D")]
    [InlineData(0, 3, null)]
    [InlineData(0, 2, "U -> B")]
    [InlineData(0, 0, "component c10000")]
    public void WardleyLimits_AreMermaid13s(int maxNodes, int maxEdges, string? offending) {
        string source = offending == "component c10000"
            ? "wardley-beta\n" + string.Join('\n', Enumerable.Range(0, 10_001).Select(static i => "component c" + i.ToString(CultureInfo.InvariantCulture) + " [0.5, 0.5]"))
            : "wardley-beta\nanchor U [0.9, 0.9]\ncomponent A [0.5, 0.5]\ncomponent B [0.4, 0.4]\npipeline B {\n  component C [0.3]\n  component D [0.6]\n}\nU -> A\nA -> B\nU -> B\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        if (maxNodes > 0)
            options = options with { MaxNodes = maxNodes };
        if (maxEdges > 0)
            options = options with { MaxEdges = maxEdges };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        PixelScene? scene = MermaidDiagram.Arrange(document, options);
        Diagnostic[] errors = [.. document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Error)];
        if (offending is null) {
            Assert.Empty(errors);
            Assert.NotNull(scene);
            return;
        }
        Assert.Null(scene);
        Diagnostic error = Assert.Single(errors);
        Assert.Equal(maxEdges > 0 ? DiagnosticCode.TooManyEdges : DiagnosticCode.TooManyNodes, error.Code);
        Assert.Equal(source.IndexOf(offending, StringComparison.Ordinal), error.Span.Start);
    }

    [Fact]
    public void DeepNesting_IsRefused() {
        foreach (string source in new[] {
            "railroad-ebnf-beta\na = " + new string('(', 5000) + "b" + new string(')', 5000) + ";",
            "railroad-ebnf-beta\na = b" + string.Concat(Enumerable.Repeat(" - c*", 5000)) + ";",
            "railroad-beta\na = " + string.Concat(Enumerable.Repeat("optional(", 3000)) + "terminal('b')" + new string(')', 3000) + ";",
        }) {
            using MermaidDocument document = Parse(source);
            Assert.Contains(DiagnosticCode.NestingTooDeep, Codes(document));
        }
    }

    [Fact]
    public void Railroads_RunFromLeftToRight() {
        PixelScene scene = MermaidDiagram.Arrange("railroad-ebnf-beta\na = b 'c' ( 'd' | e ) ;\nf = g ;");
        Assert.Equal(["a", "b", "c", "d", "e", "f", "g"], scene.Parts.Select(static part => part.Text));
        Assert.Equal([-1, 0, 0, 0, 0, -1, 5], scene.Parts.Select(static part => part.From));
        Assert.Equal(["a", "b", "", "", "e", "f", "g"], scene.Parts.Select(static part => part.Id));
        Vector2[] at = [.. Enumerable.Range(0, 7).Select(part => (scene.PartBounds(part).Min + scene.PartBounds(part).Max) / 2)];
        Assert.True(at[1].X < at[2].X && at[2].X < at[3].X);
        Assert.Equal(at[1].Y, at[2].Y, 1);
        Assert.Equal(at[3].X, at[4].X, 1);
        Assert.True(at[3].Y < at[1].Y && at[4].Y > at[1].Y);
        Assert.True(at[5].Y > scene.PartBounds(0).Max.Y);
    }

    // Mermaid 13.0.0's four notations each have a plain and a -beta header (parser/notation.ts RAILROAD_HEADERS), matched
    // in lower case and as a whole word; the eight function names are case-sensitive and take at least one argument.
    [Theory]
    [InlineData("railroad\na = terminal('x');", true)]
    [InlineData("railroad-abnf\na = b;", true)]
    [InlineData("railroad-peg\na <- b ;", true)]
    [InlineData("Railroad-beta\na = terminal('x');", false)]
    [InlineData("RAILROAD-EBNF-BETA\na = b ;", false)]
    [InlineData("railroad-betax\na = terminal('x');", false)]
    [InlineData("railroad-ebnf-beta:\na = b ;", false)]
    [InlineData("railroad-bnf-beta\na = b ;", false)]
    [InlineData("railroad-beta\na = Terminal('x');", false)]
    [InlineData("railroad-beta\na = zeroormore(terminal('x'));", false)]
    [InlineData("railroad-beta\na = sequence();", false)]
    [InlineData("railroad-beta\na = choice();", false)]
    public void Mermaid13_HeadersAndFunctionNames_AreMermaids(string source, bool accepted) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(accepted, Codes(document).Length == 0);
        Assert.Equal(accepted, MermaidDiagram.TryArrange(source, out _));
    }

    // Mermaid 13.0.0 draws every rule it reads (model.ts): a repeated name is two rules, names differ by case, a rule may
    // name itself or a rule that is not there, and a header alone is an empty drawing.
    [Theory]
    [InlineData("railroad-ebnf-beta\na = b ;\na = c ;", "a: b", "a: c")]
    [InlineData("railroad-ebnf-beta\na = b ;\nA = c ;", "a: b", "A: c")]
    [InlineData("railroad-ebnf-beta\na = a ;", "a: a")]
    [InlineData("railroad-ebnf-beta\na = undefined_rule ;", "a: undefined_rule")]
    [InlineData("railroad-ebnf-beta\na ::= b ;", "a: b")]
    [InlineData("railroad-ebnf-beta")]
    public void Mermaid13_RepeatedSelfNamingAndMissingRules_AreDrawnAsWritten(string source, params string[] rules) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Codes(document));
        Assert.Equal(rules, Shapes(document));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    // Read from 13.0.0's SVG of this source: stations 36.1 high and as wide as their text and 20 px of room, a terminal
    // rounded by 10, on a 534.22 by 128.2 canvas (a pixel scene is whole pixels, and starts the rule name 2 px in).
    [Fact]
    public void Mermaid13_StationSizesAndCanvasAreMermaids() {
        const string source = "railroad-beta\na = sequence(terminal('x'), nonterminal('y'), special('z'), optional(terminal('o')), " +
            "zeroOrMore(terminal('m')), oneOrMore(terminal('p')), choice(terminal('c'), terminal('d')));";
        using MermaidDocument document = Parse(source);
        Assert.True(RailroadLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        PixelCommand[] stations = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle)];
        float[] widths = [27, 27, 50.35f, 27.78f, 31.66f, 27.78f, 27, 27.78f];
        float[] radii = [10, 0, 0, 10, 10, 10, 10, 10];
        Assert.Equal(widths.Length, stations.Length);
        for (int i = 0; i < stations.Length; i++) {
            Assert.Equal(widths[i], stations[i].B.X - stations[i].A.X, 0.02f);
            Assert.Equal(36.1f, stations[i].B.Y - stations[i].A.Y, 0.02f);
            Assert.Equal(radii[i], stations[i].Radius);
        }
        Assert.InRange(size.X, 534.2f, 535.22f);
        Assert.InRange(size.Y, 128.2f, 129.2f);
    }

    // 13.0.0 writes width="100%" and a max-width over the same view box for railroad.useMaxWidth true, and the intrinsic
    // width and height for false; nothing else moves.
    [Theory]
    [InlineData("true", "width=\"123\" height=\"87\" viewBox=\"0 0 123 87\" style=\"max-width:123px;width:100%;height:auto\"")]
    [InlineData("false", "width=\"123\" height=\"87\" viewBox=\"0 0 123 87\"")]
    public void Mermaid13_UseMaxWidth_KeepsTheViewBox(string value, string root) {
        const string body = "railroad-ebnf-beta\na = b ;";
        using MermaidDocument document = Parse("%%{init: {'railroad': {'useMaxWidth': " + value + "}}}%%\n" + body);
        Assert.Empty(Codes(document));
        string svg = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
        string plain = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
        Assert.Contains(root, svg[..svg.IndexOf('>')], StringComparison.Ordinal);
        Assert.Equal(plain[plain.IndexOf('>')..], svg[svg.IndexOf('>')..]);
    }

    [Fact]
    public void Mermaid13_RailroadUsesReferenceStationsAndRepetitionSpacing() {
        const string source = "railroad-ebnf-beta\nexpr = term, { '+', term } ;";
        using MermaidDocument document = Parse(source);
        Assert.True(RailroadLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        PixelCommand[] stations = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(3, stations.Length);
        Assert.Equal(0xf0f1fe, stations[0].Ink.Rgb);
        Assert.Equal(0xffffde, stations[1].Ink.Rgb);
        Assert.Equal(10, stations[1].Radius);
        GeometryLabel plus = Assert.Single(scene.Labels, label => label.Value == "+");
        // The station frames its label with room above and below.
        Assert.True(stations[1].B.Y - stations[1].A.Y > plus.FontSize * 2, $"station {stations[1].A} to {stations[1].B}");
        Assert.InRange(plus.Y, stations[1].A.Y, stations[1].B.Y);
        Assert.Equal(14, plus.FontSize);
        Assert.InRange(size.X, 300, 304);
        Assert.InRange(size.Y, 124, 125);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Ink.Rgb == 0xadadad);

        // A host without a theme draws the same geometry, Mermaid 13 has one railroad layout.
        Assert.True(RailroadLowering.Lower(document, new PixelLayoutOptions(), null, out PixelSceneBuilder plain, out Vector2 plainSize));
        Assert.Equal(14, Assert.Single(plain.Labels, label => label.Value == "+").FontSize);
        Assert.Equal(size, plainSize);
    }

    [Fact]
    public void Mermaid13_RailroadTracksAndMarkersUseThemeLineColor() {
        using MermaidDocument document = Parse("railroad-ebnf-beta\nexpr = term, { '+' } ;");
        var theme = DiagramTheme.Default with { Line = 0x123456 };
        Assert.True(RailroadLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] tracks = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeBezier).ToArray();
        PixelCommand[] markers = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillEllipse).ToArray();
        Assert.NotEmpty(tracks);
        Assert.Equal(2, markers.Length);
        Assert.All(tracks, track => Assert.Equal(theme.Line, track.Ink.Rgb));
        Assert.All(markers, marker => Assert.Equal(theme.Line, marker.Ink.Rgb));
    }

    [Fact]
    public void Mermaid13_RailroadMultipleRulesKeepTheirLabelsInsideTheCanvas() {
        using MermaidDocument document = Parse(Ebnf);
        Assert.True(RailroadLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        Assert.Contains(scene.Labels, label => label.Value == "expr =");
        Assert.Contains(scene.Labels, label => label.Value == "factor =");
        Assert.Contains(scene.Labels, label => label.Value == "name =");
        Assert.All(scene.Labels, label => {
            Assert.True(label.Left >= 0);
            Assert.True(label.Left + label.Width <= size.X);
            Assert.True(label.Y >= 0 && label.Y <= size.Y);
        });
    }

    [Fact]
    public void Repetitions_SayHowOften() {
        Assert.Contains("1–8×", Labels("railroad-abnf-beta\na = 1*8b ;"));
        Assert.Contains("4×", Labels("railroad-abnf-beta\na = 4b ;"));
        Assert.Contains("2+", Labels("railroad-abnf-beta\na = 2*b ;"));
        Assert.Equal(["a =", "b"], Labels("railroad-abnf-beta\na = *b ;").Order(StringComparer.Ordinal));
        Assert.Contains("? any ?", Labels("railroad-ebnf-beta\na = ? any ? ;"));
        Assert.Contains("? any \"x\" ?", Labels("railroad-ebnf-beta\na = ? any\n\"x\" ? ;"));
        Assert.Contains("? \"x\" ?", Labels("railroad-ebnf-beta\na = ? \"x\" ? ;"));
        Assert.Contains("? x y ?", string.Concat(Labels("railroad-ebnf-beta\na = ? \"`**x** y`\" ? ;")));
        Assert.Contains("? x ?", string.Concat(Labels("%%{init: {\"markdownAlwaysOn\": true}}%%\nrailroad-ebnf-beta\na = ? **x** ? ;")));
        Assert.Contains("? !\"x\" ?", Labels("railroad-peg-beta\na <- !'x' ;"));
        Assert.Contains("? !(...) ?", Labels("railroad-peg-beta\na <- !(b c) ;"));
        Assert.Contains("it\"s", Labels("railroad-ebnf-beta\na = \"it\\\"s\" ;"));
        Assert.Contains("x y\\z", Labels("railroad-ebnf-beta\na = \"x\\ny\\\\z\" ;"));
        Assert.Contains("x\\ny", Labels("railroad-abnf-beta\na = \"x\\ny\" ;"));
        Assert.Contains("\"&lt;", Labels("railroad-ebnf-beta\na = \"#quot;&lt;\" ;"));
        // Mermaid 13 draws no railroad title (D218): the unquoted title is the scene's heading only.
        Assert.Equal("My \"T\"", MermaidDiagram.Arrange("railroad-ebnf-beta\ntitle \"My \\\"T\\\"\"\na = b ;").Heading);
        Assert.Equal("My T", MermaidDiagram.Arrange("railroad-ebnf-beta\ntitle 'My T'\na = b ;").Heading);
        Assert.DoesNotContain("My T", Labels("railroad-ebnf-beta\ntitle 'My T'\na = b ;"));

        static List<string> Labels(string source) =>
            [.. System.Xml.Linq.XDocument.Parse(Diagramma.Imaging.SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions())).Descendants().Where(static e => e.Name.LocalName == "text").Select(static e => e.Value)];
    }

    // ----- maps

    /// <summary>
    /// A name with <c>&lt;br&gt;</c> and one with a written <c>\n</c> are two components, as Mermaid 13 keeps them; a link between
    /// components at the same place is not drawn, as Mermaid leaves it out.
    /// </summary>
    [Fact]
    public void BrokenNames_AreTwoComponents_AndCoincidentLinksAreLeftOut() {
        PixelScene? scene = MermaidDiagram.Arrange("wardley-beta\ncomponent \"a\\nb\" [0.5, 0.2]\ncomponent \"a<br>b\" [0.3, 0.5]\n\"a\\nb\" -> \"a<br>b\"\ncomponent C [0.7, 0.7]\ncomponent D [0.7, 0.7]\nC -> D");
        Assert.NotNull(scene);
        Assert.Equal(["a\nb", "a\nb", "C", "D"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Text));
        Assert.Equal((0, 1), Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Edge) is var edge ? (edge.From, edge.To) : default);
    }

    [Fact]
    public void Maps_HaveEverything() {
        using MermaidDocument document = Parse(Map);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal((800, 500), (All<WardleySize>(document)[0].Width, All<WardleySize>(document)[0].Height));
        Assert.Equal([("Idea", "", 0.2), ("Custom", "Lab", 0.5), ("Product", "", 1.0)], All<WardleyStage>(document).Select(static stage => (stage.Name.ToString(), stage.SecondName.ToString(), stage.Boundary!.Value)));
        List<WardleyComponent> components = All<WardleyComponent>(document);
        Assert.Equal(["Business", "Cup of Tea", "Tea (green)", "Kettle", "Power", "Coal", "Solar"], components.Select(static component => component.Name.ToString()));
        Assert.Equal([WardleyComponentKind.Anchor, WardleyComponentKind.Component, WardleyComponentKind.Component, WardleyComponentKind.Component, WardleyComponentKind.Component, WardleyComponentKind.Pipeline, WardleyComponentKind.Pipeline], components.Select(static component => component.Kind));
        Assert.Equal((95, 63), (components[0].Visibility, components[0].Evolution));
        Assert.Equal((-60, 12), components[1].LabelOffset);
        Assert.Equal((TextForm.Quoted, 81, WardleyStrategy.Buy), (components[2].NameForm, components[2].Evolution, components[2].Strategy));
        Assert.Equal((WardleyStrategy.Build, true), (components[3].Strategy, components[3].HasInertia));
        Assert.True(components[4].HasInertia);
        List<WardleyLink> links = All<WardleyLink>(document);
        Assert.Equal(["Business>Cup of Tea", "Cup of Tea>Tea (green)", "Cup of Tea>Kettle", "Kettle>Power"], links.Select(static link => link.From.ToString() + ">" + link.To.ToString()));
        Assert.Equal([WardleyFlow.None, WardleyFlow.None, WardleyFlow.Forward, WardleyFlow.Both], links.Select(static link => link.Flow));
        Assert.Equal(["", "leaves", "boils", ""], links.Select(static link => link.Label.ToString()));
        Assert.Equal([false, true, false, false], links.Select(static link => link.IsDashed));
        Assert.Equal(("Kettle", 62), (All<WardleyEvolve>(document)[0].Name.ToString(), All<WardleyEvolve>(document)[0].Target));
        Assert.Equal([WardleyMarkKind.Note, WardleyMarkKind.Annotations, WardleyMarkKind.Annotation, WardleyMarkKind.Accelerator, WardleyMarkKind.Deaccelerator], All<WardleyMark>(document).Select(static mark => mark.Kind));
        Assert.Equal("Power", All<WardleyPipeline>(document)[0].Name.ToString());
    }

    [Theory]
    [InlineData("A->B", "A", "B")]
    [InlineData("real-time processing -> end-user", "real-time processing", "end-user")]
    // As Mermaid's NAME_WITH_SPACES, a name keeps a "-" that is not before ">".
    [InlineData("A-->B", "A-", "B")]
    [InlineData("byte pair (BPE) > R&D", "byte pair (BPE)", "R&D")]
    [InlineData("\"1 - 2\" -> d3", "1 - 2", "d3")]
    [InlineData("A +< B", "A", "B")]
    [InlineData("A -> B +>", "A", "B")]
    [InlineData("'A' +> \"B\"", "A", "B")]
    public void Links_AreRead(string link, string from, string to) {
        using MermaidDocument document = Parse("wardley-beta\n" + link);
        Assert.Empty(document.Diagnostics.ToArray());
        WardleyLink read = All<WardleyLink>(document).Single();
        Assert.Equal((from, to), (read.From.ToString(), read.To.ToString()));
    }

    [Theory]
    [InlineData("component A", DiagnosticCode.UnexpectedToken)]
    [InlineData("component A [0.5]", DiagnosticCode.UnexpectedToken)]
    [InlineData("component A [0.5, 101]", DiagnosticCode.InvalidValue)]
    [InlineData("component A [0.5, 0.5", DiagnosticCode.UnbalancedBracket)]
    [InlineData("component A [0.5, 0.5] (what)", DiagnosticCode.UnexpectedToken)]
    [InlineData("component A [0.5, 0.5] more", DiagnosticCode.UnexpectedToken)]
    [InlineData("component A [0.5, 0.5] label [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("anchor [0.5, 0.5]", DiagnosticCode.InvalidIdentifier)]
    [InlineData("A B", DiagnosticCode.InvalidLink)]
    [InlineData("A ->", DiagnosticCode.InvalidIdentifier)]
    [InlineData("A +'x B", DiagnosticCode.UnterminatedString)]
    [InlineData("evolve A", DiagnosticCode.InvalidValue)]
    [InlineData("evolution A", DiagnosticCode.UnexpectedToken)]
    [InlineData("size [1]", DiagnosticCode.UnexpectedToken)]
    [InlineData("note A [0.1, 0.1]", DiagnosticCode.InvalidNote)]
    [InlineData("annotation [0.1, 0.1] \"a\"", DiagnosticCode.InvalidValue)]
    [InlineData("pipeline A", DiagnosticCode.UnexpectedToken)]
    [InlineData("anchor A [0.1, 0.1]\npipeline A {", DiagnosticCode.UnclosedBlock)]
    public void MalformedLines_ReportOnce(string line, DiagnosticCode code) {
        using MermaidDocument document = Parse("wardley-beta\n" + line);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.False(MermaidDiagram.TryArrange("wardley-beta\n" + line, out _));
    }

    [Fact]
    public void Components_AreWhereTheySay() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\nsize [896, 596]\ncomponent A [0.5, 0.25]\ncomponent B [1.0, 1.0]\ncomponent C [0.0, 0.0]\nA +> B\nC +< A");
        Assert.Equal((896, 596), scene.GetSize());
        // 800 by 500 pixels of map, from its bottom left corner.
        Assert.Equal("A", scene.DescribeAt(new(48 + 200, 548 - 250)));
        Assert.Equal("B", scene.DescribeAt(new(848, 48)));
        Assert.Equal("C", scene.DescribeAt(new(48, 548)));
        Assert.Null(scene.DescribeAt(new(700, 500)));
        // What flows back points back.
        Assert.Equal(["A", "B", "C", "A → B", "A → C"], Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe));
    }

    [Fact]
    public void Pipelines_AreBelowTheirComponent() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\nsize [896, 596]\ncomponent Power [0.5, 0.1]\npipeline Power {\ncomponent Coal [0.5]\ncomponent Sun [0.7]\n}\nSun -> Power\nCoal -> Sun");
        Assert.Equal("Coal", scene.DescribeAt(new(48 + 400, 298)));
        Assert.Equal("Sun", scene.DescribeAt(new(48 + 560, 298)));
        // Over the middle of what is in it, not where it says.
        Assert.Equal("Power", scene.DescribeAt(new(48 + 480, 298 - 14)));
        // A link from inside to the pipeline is not drawn.
        Assert.Equal(["Coal → Sun"], Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe).Where(static told => told.Contains('→', StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("A -> B", DiagnosticCode.NotRendered, true)]
    [InlineData("evolve A 0.5", DiagnosticCode.NotRendered, true)]
    [InlineData("pipeline A {\ncomponent B [0.5]\n}", DiagnosticCode.InvalidIdentifier, false)]
    [InlineData("size [10, 10]", DiagnosticCode.ValueOutOfRange, false)]
    [InlineData("size [800, 9000]", DiagnosticCode.ValueOutOfRange, false)]
    public void WhatCannotBeDrawn_IsSaid(string line, DiagnosticCode code, bool drawn) {
        using MermaidDocument document = Parse("wardley-beta\n" + line);
        Assert.Equal(drawn, MermaidDiagram.Arrange(document) is not null);
        Assert.Equal([code], Codes(document));
    }

    [Fact]
    public void EmptyMaps_AreDrawn() => Assert.Equal((900, 600), MermaidDiagram.Arrange("wardley-beta").GetSize());

    [Theory]
    [InlineData("wardley-beta\ntitle Tea\nanchor User [0.95, 0.63]", 900, 600)]
    [InlineData("wardley-beta\nsize [800, 500]\nanchor User [0.95, 0.63]", 800, 500)]
    public void Mermaid13_WardleyAxesAndTitleStayInsideConfiguredCanvas(string source, int width, int height) {
        using MermaidDocument document = Parse(source);
        Assert.True(WardleyLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null,
            out PixelSceneBuilder scene, out Vector2 size));
        Assert.Equal(new Vector2(width, height), size);
        GeometryLabel visibility = Assert.Single(scene.Labels, label => label.Value == "Visibility");
        Assert.Equal(-90, visibility.Rotation);
        Assert.Equal(11.8f, visibility.X, 0.01f); // its baseline is a third of the padding in (layout.ts yLabel)
        Assert.Equal(height / 2f, visibility.Y);
        Assert.Equal(12, visibility.FontSize);
        GeometryLabel stage = Assert.Single(scene.Labels, label => label.Value == "Genesis");
        Assert.Equal(10, stage.FontSize);
        GeometryLabel anchor = Assert.Single(scene.Labels, label => label.Value == "User");
        Assert.Equal(10, anchor.FontSize);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolyline && command.Pattern == (5f, 5f));
        if (source.Contains("title Tea", StringComparison.Ordinal)) {
            GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Tea");
            Assert.Equal(24, title.Y);
            Assert.Equal(12.6f, title.FontSize, 3);
        }
    }

    [Fact]
    public void ThemelessWardleyTitle_TakesMermaid13Layout() {
        using MermaidDocument document = Parse("wardley-beta\ntitle Tea");
        Assert.True(WardleyLowering.Lower(document, new PixelLayoutOptions(), null,
            out PixelSceneBuilder scene, out Vector2 size));
        Assert.Equal(600, size.Y, 1);
        Assert.Equal(-90, Assert.Single(scene.Labels, label => label.Value == "Visibility").Rotation);
    }

    [Fact]
    public void TheseTypes_HaveACellLayout() {
        // Railroad and wardley are drawn as text as Mermaid 13 draws them (RailroadTrackTests, WardleyKeyTests).
        foreach (string source in new[] { Ebnf, Abnf, Peg, Functions, Map }) {
            Assert.True(MermaidDiagram.TryArrangeText(source, out _));
            Assert.NotNull(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Mode = LayoutMode.Cells }));
        }
    }

    /// <summary>What a PEG predicate looks for is read through brackets around one element, as in Mermaid 13; anything longer is <c>(...)</c>.</summary>
    [Theory]
    [InlineData("!(\"Stock\")", "? !\"Stock\" ?")]
    [InlineData("!((b))", "? !b ?")]
    [InlineData("!(&(\"b\"))", "? !&\"b\" ?")]
    [InlineData("!(.)", "? !. ?")]
    [InlineData("&(b c)", "? &(...) ?")]
    [InlineData("&(b / c)", "? &(...) ?")]
    [InlineData("!(b)*", "? !(...) ?")]
    public void PegPredicate_ReadsThroughBracketsAroundOneElement(string element, string drawn) {
        PixelScene? scene = MermaidDiagram.Arrange($"railroad-peg-beta\na <- {element} ;");
        Assert.NotNull(scene);
        Assert.Contains(scene.Parts, part => part.Text == drawn);
    }
}
