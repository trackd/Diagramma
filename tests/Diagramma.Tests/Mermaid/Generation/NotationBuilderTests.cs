namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The builders of event models, railroad diagrams and JSON: what they write and what they refuse.</summary>
public sealed class NotationBuilderTests {
    [Fact]
    public void EventModel_NumbersItsSteps() {
        EventModelingBuilder model = MermaidDiagram.EventModeling().Ui("Cart").Command("Shop.AddItem", "{ id: 42 }").Event("Shop.ItemAdded").ReadModel("Items", from: "Shop.ItemAdded")
            .NewFlow().Processor("titles", "one\n  { two }\n}").Command("Shop.AddItem", name: "again").Event("Done", null, null, "Shop.AddItem", "again");
        Assert.Equal("""
            eventmodeling
            tf 01 ui Cart
            tf 02 cmd Shop.AddItem { { id: 42 } }
            tf 03 evt Shop.ItemAdded
            tf 04 rmo Items ->> 03
            rf 05 pcr
            titles [[d5]]
            tf 06 cmd Shop.AddItem
            tf 07 evt Done ->> 06 ->> 06
            data d5 {
              one
                { two }
              }
            }

            """.ReplaceLineEndings("\n"), model.ToMermaid());
        _ = GeneratedDiagram.Parse(model);
    }

    [Fact]
    public void EventModel_HasAtMost999Steps() {
        EventModelingBuilder model = MermaidDiagram.EventModeling();
        for (int i = 0; i < 999; i++)
            _ = model.Event("E");
        Assert.EndsWith("tf 999 evt E\n", model.ToMermaid(), StringComparison.Ordinal);
        _ = GeneratedDiagram.Parse(model);
        Assert.Throws<InvalidOperationException>(() => model.Event("E"));
        model.Clear();
        Assert.Equal("eventmodeling\ntf 01 evt E\n", model.Event("E").ToMermaid());
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("a.b c")]
    [InlineData("a.")]
    [InlineData("é")]
    [InlineData("9a")]
    [InlineData("a-b")]
    [InlineData("event")]
    [InlineData("Shop.command")]
    [InlineData("a\ntf 02 ui b")]
    public void EventModel_RefusesANameMermaidCannotDraw(string name) => Assert.Throws<ArgumentException>(() => MermaidDiagram.EventModeling().Ui(name));

    [Fact]
    public void EventModel_RefusesAnUnknownStep() {
        EventModelingBuilder model = MermaidDiagram.EventModeling().Ui("a", name: "first");
        Assert.Throws<ArgumentException>(() => model.Ui("b", from: "c"));
        Assert.Throws<ArgumentException>(() => model.Ui("b", name: "first"));
    }

    [Fact]
    public void ZenUml_NestsWhatACallLeadsTo() {
        ZenUmlBuilder diagram = MermaidDiagram.ZenUml().Actor("Client").Group("Back end", back => back.Database("Order store", "Orders").Participant("Api", stereotype: "service", fill: new RgbaColor(0xff0000)))
            .Comment("one\ntwo")
            .Call("Client", "Api", "read(id)", read => read
                .If("id > 0", found => found.Call(null, "Order store", "load all", returns: "order").Return("order"))
                .ElseIf("(", odd => odd.Loop("each", each => each.Send("Api", "Client", "a {b} \"c\"")))
                .Else(missing => missing.Return("not found")))
            .Try(risky => risky.Create("Api", "Mail", arguments: "to, 5")).Catch("Fault", failed => failed.Reply("Api", "Client", "oops")).Finally(last => last.Call("Api", "Api", "close()"))
            .Divider("later").Reference("Shipping", "Api", "Order store");
        Assert.Equal("""
            zenuml
            @Actor Client
            group "Back end" {
              @Database "Order store" as Orders
              <<service>> Api #ff0000
            }
            // one
            // two
            Client->Api.read(id) {
              if(id > 0) {
                order = "Order store"."load all"
                return order
              }
              else if("(") {
                loop each {
                  Api->Client: a {b} "c"
                }
              }
              else {
                return "not found"
              }
            }
            try {
              Api->new Mail(to, 5)
            }
            catch(Fault) {
              Api-->Client: oops
            }
            finally {
              Api->Api.close()
            }
            == later ==
            ref("Shipping", Api, "Order store")

            """.ReplaceLineEndings("\n"), diagram.ToMermaid());
        _ = GeneratedDiagram.Parse(diagram);
    }

    [Fact]
    public void ZenUml_RefusesWhatMermaidCannotRead() {
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.ZenUml().If("a", then => then.Send("a", "b", "c")).Else(rest => rest.Return("d")) is ZenUmlIfBuilder more ? more : throw new InvalidOperationException());
        ZenUmlIfBuilder choice = MermaidDiagram.ZenUml().If("a", then => then.Send("a", "b", "c"));
        choice.Send("a", "b", "between");
        Assert.Throws<InvalidOperationException>(() => choice.Else(rest => rest.Return("d")));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.ZenUml().Loop("a", body => body.Send("a", "b", "} c")));
        Assert.Equal("zenuml\na->b: } c\n", MermaidDiagram.ZenUml().Send("a", "b", "} c").ToMermaid());
        Assert.Throws<ArgumentException>(() => MermaidDiagram.ZenUml().Participant("a").Participant("a"));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.ZenUml().Call("a", " ", "b"));
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.ZenUml().InGroup("a").InGroup("b"));
    }

    /// <summary>A lambda that uses nothing from around it, and the variable where the builder has one.</summary>
    [Fact]
    public void Notations_AreBuiltAgainForNothing() {
        EventModelingBuilder model = MermaidDiagram.EventModeling();
        RailroadBuilder grammar = MermaidDiagram.Railroad();
        ZenUmlBuilder calls = MermaidDiagram.ZenUml();
        MermaidBuilder[] all = [model, grammar, calls];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (MermaidBuilder builder in all)
                builder.Clear();
            ZenUmlBuilder group = calls.InGroup("group");
            foreach (string name in (ReadOnlySpan<string>)["one", "two", "three"]) {
                model.Ui(name).Command("Shop.Add", "a\nb", from: name).NewFlow();
                grammar.Rule(name, static rule => rule.Terminal("-").Choice(static any => any.Rules("a", "b")));
                group.Database(name, "a label");
                calls.Call("Client", name, "read(id)", static read => read.If("a > b", static yes => yes.Return("c")).Else(static no => no.Send("a", "b", "c")));
            }
        }, warmup: 256));
        Assert.All(all, builder => GeneratedDiagram.Parse(builder));
    }

    [Fact]
    public void Railroad_WritesItsRules() {
        string[] digits = ["0", "1", "\"2\"\\"];
        RailroadBuilder grammar = MermaidDiagram.Railroad()
            .Rule("number", number => number.Optional(sign => sign.Terminal("-")).OneOrMore(more => more.Rule("digit")))
            .Rule("digit", digit => digit.Choice(any => {
                foreach (string value in digits)
                    any.Terminal(value);
                any.Sequence(two => two.Special("any").ZeroOrMore(rest => rest.Rules("a", "b")));
            }));
        Assert.Equal("""
            railroad
            number = sequence(optional(sequence(terminal("-"))), oneOrMore(sequence(nonterminal("digit")))) ;
            digit = sequence(choice(terminal("0"), terminal("1"), terminal("#quot;2#quot;#92;"), sequence(special("any"), zeroOrMore(sequence(nonterminal("a"), nonterminal("b")))))) ;

            """.ReplaceLineEndings("\n"), grammar.ToMermaid());
        _ = GeneratedDiagram.Parse(grammar);
    }

    [Fact]
    public void Railroad_RefusesWhatCannotStand() {
        foreach (string name in (string[])["", "a b", "9", "choice", "é", "a = b"])
            Assert.Throws<ArgumentException>(() => MermaidDiagram.Railroad().Rule(name, rule => rule.Terminal("a")));
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Railroad().Rule("a", _ => { }));
        Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Railroad().Rule("a", rule => rule.Choice(_ => { })));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Railroad().Rule("a", rule => rule.Terminal("a")).Rule("a", rule => rule.Terminal("b")));
        RailroadPartBuilder? kept = null;
        RailroadBuilder grammar = MermaidDiagram.Railroad().Rule("a", rule => (kept = rule).Terminal("a"));
        Assert.Throws<InvalidOperationException>(() => kept!.Terminal("b"));
        grammar.Clear();
        Assert.Throws<InvalidOperationException>(() => grammar.Rule("a", _ => throw new InvalidOperationException()));
        Assert.Throws<InvalidOperationException>(grammar.ToMermaid);
        grammar.Clear();
        Assert.Equal("railroad\nb = sequence(terminal(\"b\")) ;\n", grammar.Rule("b", rule => rule.Terminal("b")).ToMermaid());
    }

    [Fact]
    public void Json_IsWrittenAsItIs() {
        JsonBuilder tree = MermaidDiagram.Json("{\"a b\": {\"c\": [1, \"%%{init}%%\"]}, \"d\": null}", DiagramDirection.TopToBottom).Collapse("[\"a b\"].c").Style(new MermaidStyle { Fill = 0xff0000 }, "d", "$");
        Assert.Equal("""
            json
            direction TB
            {"a b": {"c": [1, "\u0025\u0025{init}\u0025\u0025"]}, "d": null}
            ["a b"].c@{ view: collapsed }
            style d fill:#ff0000
            style $ fill:#ff0000

            """.ReplaceLineEndings("\n"), tree.ToMermaid());
        _ = GeneratedDiagram.Parse(tree);
        tree.Clear();
        Assert.DoesNotContain("style", tree.ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Json_RefusesWhatIsNone() {
        foreach (string text in (string[])["", "{", "{} {}", "{}\nstyle a fill:#f00", "// a\n1", "[1,]", "01", new string('[', 300) + new string(']', 300)])
            Assert.Throws<ArgumentException>(() => MermaidDiagram.Json(text));
        foreach (string path in (string[])["", "a b", "a\nstyle", "[x]", "a@{"])
            Assert.Throws<ArgumentException>(() => MermaidDiagram.Json("1").Collapse(path));
    }
}
