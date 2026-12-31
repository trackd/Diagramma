using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

public sealed class SequenceBuilderTests {
    /// <summary>The source after the declarations.</summary>
    private static string Steps(SequenceBuilder sequence) => string.Join('\n', sequence.ToMermaid().Split('\n').SkipWhile(line =>
        line.StartsWith("sequence", StringComparison.Ordinal) || line.StartsWith("participant", StringComparison.Ordinal))).TrimEnd();

    private static SequenceBuilder Pair() => MermaidDiagram.Sequence().Participants("a", "b");

    [Fact]
    public void Script_IsWrittenInTheOrderOfTheCode() {
        SequenceBuilder sequence = MermaidDiagram.Sequence()
            .Actor("User")
            .Participant("api", "Order API")
            .Database("Orders")
            .Call("User", "api", "Read(id)", steps => steps
                .Call("api", "Orders", "Find(id)")
                .Reply("Orders", "api", "order")
                .Alt("found", found => found.NoteRight("api", "cache it"))
                .Else("missing", missing => missing.Reply("api", "User", "404"))
                .Reply("api", "User", "200"));
        Assert.Equal("""
            sequenceDiagram
            actor User
            participant api as Order API
            participant Orders@{"type":"database"}
            User->>api: Read(id)
            activate api
            api->>Orders: Find(id)
            Orders-->>api: order
            alt found
            Note right of api: cache it
            else missing
            api-->>User: 404
            end
            api-->>User: 200
            deactivate api

            """, sequence.ToMermaid(), ignoreLineEndingDifferences: true);
        Assert.Equal(5, sequence.Arrange().Parts.Count(part => part.Kind == ScenePartKind.Edge));
        SequenceBranch branch = Assert.Single(GeneratedDiagram.All<SequenceBranch>(sequence));
        Assert.Equal((SequenceBranchKind.Else, SequenceBlockKind.Alt), (branch.Kind, branch.Owner.Kind));
    }

    [Fact]
    public void Arrows_RoundTripInEveryCombination() {
        foreach (SequenceArrowHead head in Enum.GetValues<SequenceArrowHead>()) {
            foreach (SequenceLineStyle line in Enum.GetValues<SequenceLineStyle>()) {
                for (int flags = 0; flags < 16; flags++) {
                    var arrow = new SequenceArrow {
                        Head = head,
                        Line = line,
                        CircleAtSender = (flags & 1) != 0,
                        CircleAtReceiver = (flags & 2) != 0,
                        TwoWay = (flags & 4) != 0,
                        AtSender = (flags & 8) != 0,
                    };
                    if ((arrow.TwoWay && (head != SequenceArrowHead.Filled || arrow.AtSender)) || (arrow.AtSender && head < SequenceArrowHead.FilledTop)) {
                        Assert.Throws<ArgumentException>(() => Pair().Message("a", "b", "x", arrow));
                        continue;
                    }
                    SequenceMessage parsed = Assert.Single(GeneratedDiagram.All<SequenceMessage>(Pair().Message("a", "b", "x", arrow)));
                    Assert.Equal((head, line, arrow.TwoWay, arrow.AtSender, arrow.CircleAtSender, arrow.CircleAtReceiver),
                        (parsed.Head, parsed.Line, parsed.IsBidirectional, parsed.IsReverse, parsed.IsFromCentral, parsed.IsToCentral));
                    Assert.Equal(("a", "b"), (parsed.From.Id.ToString(), parsed.To.Id.ToString()));
                }
            }
        }
    }

    [Fact]
    public void MessageKinds_HaveTheirUsualArrows() {
        SequenceBuilder sequence = Pair().Call("a", "b", "1").Reply("b", "a", "2").Send("a", "b", "3").Message("a", "b", "4")
            .Message("a", "b", "5", new() { Head = SequenceArrowHead.None, Line = SequenceLineStyle.Dotted });
        Assert.Equal("a->>b: 1\nb-->>a: 2\na-)b: 3\na->>b: 4\na-->b: 5", Steps(sequence));
        Assert.Equal(SequenceArrowHead.Filled, default(SequenceArrow).Head);
    }

    [Theory]
    [InlineData(SequenceParticipantKind.Participant)]
    [InlineData(SequenceParticipantKind.Actor)]
    [InlineData(SequenceParticipantKind.Boundary)]
    [InlineData(SequenceParticipantKind.Control)]
    [InlineData(SequenceParticipantKind.Entity)]
    [InlineData(SequenceParticipantKind.Database)]
    [InlineData(SequenceParticipantKind.Collections)]
    [InlineData(SequenceParticipantKind.Queue)]
    public void Kinds_RoundTripForDeclaredAndCreatedParticipants(SequenceParticipantKind kind) {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Participant("first", "First one", kind).Create("first", "Second; <one>", "new", kind: kind);
        List<SequenceParticipant> parsed = GeneratedDiagram.All<SequenceParticipant>(sequence);
        Assert.Equal([(kind, false, "First one"), (kind, true, "Second; <one>")], parsed.Select(item => (item.Kind, item.IsCreated, item.GetLabelText().ToString())));
        Assert.NotEmpty(sequence.Arrange().Parts);
    }

    [Fact]
    public void Blocks_NestAndKeepTheirBranches() {
        static void Note(SequenceBuilder steps) {
            steps.NoteOver("a", "n");
        }

        SequenceBuilder sequence = Pair()
            .Loop("l", loop => loop.Opt("o", Note).Break("b", Note).Rect(new RgbaColor(0x010203, 128), Note))
            .Par("p", Note).And("q", and => and.Critical("c", Note).Option("d", Note)).And("r", _ => { })
            .NoteOver("a", "last");
        Assert.Equal("""
            loop l
            opt o
            Note over a: n
            end
            break b
            Note over a: n
            end
            rect rgba(1,2,3,0.502)
            Note over a: n
            end
            end
            par p
            Note over a: n
            and q
            critical c
            Note over a: n
            option d
            Note over a: n
            end
            and r
            end
            Note over a: last
            """, Steps(sequence), ignoreLineEndingDifferences: true);
        Assert.Equal(["Loop", "Opt", "Break", "Rect", "Par", "Critical"], GeneratedDiagram.All<SequenceBlock>(sequence).Select(block => block.Kind.ToString()));
        Assert.NotEmpty(sequence.Arrange().Parts);
    }

    [Fact]
    public void OpenedBlocks_WriteTheSameAsLambdas() {
        SequenceAltBuilder sequence = Pair().Alt("x", x => x.NoteOver("a", "1")).Else("y", y => y.NoteOver("a", "2"));
        SequenceBuilder opened = Pair();
        using (opened.OpenBlock(SequenceBlockKind.Alt, "x")) {
            opened.NoteOver("a", "1");
            Assert.Throws<InvalidOperationException>(opened.ToMermaid);
        }
        using (opened.OpenBranch("y"))
            opened.NoteOver("a", "2");
        Assert.Equal(sequence.ToMermaid(), opened.ToMermaid());
    }

    [Fact]
    public void Branches_FollowTheirBlockAtOnce() {
        SequenceBuilder sequence = Pair();
        SequenceAltBuilder alt = sequence.Alt("x", _ => { });
        sequence.NoteOver("a", "1");
        Assert.Throws<InvalidOperationException>(() => alt.Else("y", _ => { }));
        sequence.Par("p", _ => { });
        Assert.Throws<InvalidOperationException>(() => alt.Else("y", _ => { }));
        sequence.Loop("l", _ => { });
        Assert.Throws<InvalidOperationException>(() => sequence.OpenBranch("y"));
        MermaidScope loop = sequence.OpenBlock(SequenceBlockKind.Loop, "outer");
        alt.Alt("in", _ => { });
        loop.Dispose();
        Assert.Throws<InvalidOperationException>(() => alt.Else("y", _ => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.OpenBlock(SequenceBlockKind.Rect, "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.OpenRect(new RgbaColor(0x1000000)));
        Assert.Equal("alt x\nend\nNote over a: 1\npar p\nend\nloop l\nend\nloop outer\nalt in\nend\nend", Steps(sequence));
        GeneratedDiagram.Parse(sequence);
    }

    [Fact]
    public void WritingTheSource_DoesNotEndTheLastBlockForGood() {
        SequenceBuilder sequence = Pair();
        SequenceAltBuilder alt = sequence.Alt("x", x => x.NoteOver("a", "1"));
        Assert.EndsWith("Note over a: 1\nend\n", sequence.ToMermaid(), StringComparison.Ordinal);
        alt.Else("y", y => y.NoteOver("a", "2"));
        Assert.Equal("alt x\nNote over a: 1\nelse y\nNote over a: 2\nend", Steps(sequence));
    }

    [Fact]
    public void ABodyThatThrows_LeavesItsBlockClosed() {
        SequenceBuilder sequence = Pair();
        Assert.Throws<InvalidCastException>(() => sequence.Loop("l", _ => throw new InvalidCastException()));
        Assert.Throws<InvalidCastException>(() => sequence.Call("a", "b", "x", _ => throw new InvalidCastException()));
        Assert.Throws<InvalidCastException>(() => sequence.Box("box", _ => throw new InvalidCastException()));
        Assert.EndsWith("loop l\nend\na->>b: x\nactivate b\ndeactivate b\nNote over a: after\n", sequence.NoteOver("a", "after").ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Lifetimes_BeginAndEndWithAMessage() {
        SequenceBuilder sequence = Pair()
            .Call("a", "b", "1")
            .Create("a", "job", "start", "The job")
            .Reply("job", "a", "ready")
            .Activate("job")
            .Destroy("a", "job", "stop")
            .DestroySelf("b", "a", "bye");
        Assert.Equal("a->>b: 1\ncreate participant job as The job\na->>job: start\njob-->>a: ready\nactivate job\ndestroy job\na-xjob: stop\ndestroy b\nb->>a: bye", Steps(sequence));
        GeneratedDiagram.Parse(sequence);
        Assert.NotEmpty(sequence.Arrange().Parts);
        Assert.Throws<InvalidOperationException>(() => sequence.Call("a", "job", "late"));
        Assert.Throws<InvalidOperationException>(() => sequence.NoteLeft("job", "late"));
        Assert.Throws<InvalidOperationException>(() => sequence.Create("a", "b", "again"));
        Assert.Throws<InvalidOperationException>(() => sequence.Create("a", "a", "self"));
    }

    [Fact]
    public void Activations_MustBeOpenToEndAndEndWithTheirTarget() {
        Assert.Throws<InvalidOperationException>(() => Pair().Deactivate("a"));
        SequenceBuilder sequence = Pair().Call("a", "b", "work", steps => steps.DestroySelf("b", "a", "gone"));
        Assert.Equal("a->>b: work\nactivate b\ndestroy b\nb->>a: gone", Steps(sequence));
        GeneratedDiagram.Parse(sequence);
    }

    [Fact]
    public void Notes_StandBesideOrOverLifelines() {
        SequenceBuilder sequence = Pair().NoteLeft("a", "1").NoteRight("a", "2").NoteOver("a", "3").NoteOver("b", "a", "4");
        Assert.Equal("Note left of a: 1\nNote right of a: 2\nNote over a: 3\nNote over b,a: 4", Steps(sequence));
        Assert.Equal(4, GeneratedDiagram.All<SequenceNote>(sequence).Count);
    }

    [Fact]
    public void Boxes_KeepColorsApartFromTitles() {
        SequenceBuilder sequence = MermaidDiagram.Sequence()
            .Box("red", box => box.Actor("a").Queue("q"))
            .Participant("b")
            .Box("", box => box.Database("d"), new RgbaColor(0xEEF4FF))
            .Call("a", "b", "x");
        Assert.Equal("""
            sequenceDiagram
            box transparent red
              actor a
              participant q@{"type":"queue"}
            end
            participant b
            box rgb(238,244,255)
              participant d@{"type":"database"}
            end
            a->>b: x

            """, sequence.ToMermaid(), ignoreLineEndingDifferences: true);
        Assert.Contains("red", GeneratedDiagram.DrawnText(sequence), StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => sequence.Box("x", box => box.Box("y", _ => { })));
    }

    [Fact]
    public void Colors_RoundTripInEveryCulture() {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try {
            for (int alpha = 0; alpha < 256; alpha++) {
                SequenceBuilder sequence = MermaidDiagram.Sequence().Rect(new RgbaColor(0x123456, (byte)alpha), _ => { });
                SequenceBlock block = Assert.Single(GeneratedDiagram.All<SequenceBlock>(sequence));
                Assert.True(Diagramma.Styling.CssColor.TryRead(block.Label, out RgbaColor read));
                Assert.Equal(new RgbaColor(0x123456, (byte)alpha), read);
            }
        }
        finally {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("end", "end_")]
    [InlineData("Note", "Note_")]
    [InlineData("loop", "loop_")]
    [InlineData("a->>b", "a_b")]
    public void Ids_AreNeverKeywordsOrSyntax(string name, string id) {
        SequenceBuilder sequence = MermaidDiagram.Sequence().Call(name, name, "x").Participant(name);
        SequenceParticipant participant = Assert.Single(GeneratedDiagram.All<SequenceParticipant>(sequence));
        Assert.Equal((id, name), (participant.Id.ToString(), participant.GetLabelText().ToString()));
    }

    [Fact]
    public void Raw_StandsWhereItWasAdded() =>
        Assert.Equal("a->>b: 1\nautonumber\na->>b: 2", Steps(Pair().Call("a", "b", "1").Raw("autonumber").Call("a", "b", "2")));

    [Fact]
    public void Misuse_ThrowsBeforeChangingAnything() {
        SequenceBuilder sequence = Pair().Call("a", "b", "x");
        string before = sequence.ToMermaid();
        Assert.Throws<ArgumentException>(() => sequence.Participant("a"));
        Assert.Throws<ArgumentNullException>(() => sequence.Call("a", "b", null!));
        Assert.Throws<ArgumentNullException>(() => sequence.Call("a", "b", "x", null!));
        Assert.Throws<ArgumentNullException>(() => sequence.Participant(null!));
        Assert.Throws<ArgumentNullException>(() => sequence.Loop(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => sequence.Loop("x", null!));
        Assert.Throws<ArgumentNullException>(() => sequence.NoteOver("a", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.Message("a", "b", "x", new() { Head = (SequenceArrowHead)200 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.Message("a", "b", "x", new() { Line = (SequenceLineStyle)255 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => sequence.Participant("c", kind: (SequenceParticipantKind)255));
        Assert.Equal(before, sequence.ToMermaid());
        sequence.Call("a", "nobody", "x");
        Assert.Contains("'nobody'", Assert.Throws<InvalidOperationException>(sequence.ToMermaid).Message, StringComparison.Ordinal);
        sequence.Clear();
        Assert.Equal("sequenceDiagram\n", sequence.ToMermaid());
    }
}
