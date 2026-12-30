using Xunit;

namespace Diagramma.Editor.Tests.Edits;

public sealed class SequenceEditTests {
    private const string Q = "sequenceDiagram\n", Three = Q + "  A->>B: one\n  loop often\n    B->>C: two\n  end\n  C->>A: three\n";

    [Theory]
    [InlineData("""{"op":"add","label":"Web shop"}""", Q + "  participant A\n  A->>A: x\n", Q + "  participant A\n  participant Webshop as «Web shop»\n  A->>A: x\n")]
    [InlineData("""{"op":"add","label":"Db","kind":"database"}""", Q + "  A->>B: x\n", Q + "  A->>B: x\n  participant «Db»@{ \"type\": \"database\" }\n")]
    [InlineData("""{"op":"add","label":"Db","group":"box@18"}""", Q + "  box Aqua One\n    actor A\n  end\n", Q + "  box Aqua One\n    actor A\n    participant «Db»\n  end\n")]
    [InlineData("""{"op":"add","label":"Two","kind":"group"}""", Q + "  actor A\n", Q + "  actor A\n  box «Two»\n  end\n")]
    [InlineData("""{"op":"rename","id":"B","label":"Bob; x"}""", Q + "  A->>B: x\n", Q + "  A->>B: x\n  participant B as «Bob#59; x»\n")]
    [InlineData("""{"op":"rename","id":"A","label":"Al"}""", Q + "  participant A as Old\n", Q + "  participant A as «Al»\n")]
    [InlineData("""{"op":"rename","id":"A","label":"Al"}""", Q + "  actor A\n", Q + "  actor A as «Al»\n")]
    [InlineData("""{"op":"rename","id":"box@18","label":"Two"}""", Q + "  box Aqua One\n    actor A\n  end\n", Q + "  box Aqua «Two»\n    actor A\n  end\n")]
    [InlineData("""{"op":"kind","id":"A","kind":"actor"}""", Q + "  participant A as x\n", Q + "  «actor» A as x\n")]
    [InlineData("""{"op":"kind","id":"A","kind":"queue"}""", Q + "  actor A as x\n", Q + "  «participant» A@{ \"type\": \"queue\" } as x\n")]
    [InlineData("""{"op":"kind","id":"A","kind":"queue"}""", Q + "  participant A@{ \"type\": \"database\" }\n", Q + "  participant A@{ \"type\": \"«queue»\" }\n")]
    [InlineData("""{"op":"kind","id":"B","kind":"actor"}""", Q + "  A->>B: x\n", Q + "  A->>B: x\n  «actor B as B»\n")]
    [InlineData("""{"op":"group","id":"A","group":"box@34"}""", Q + "  participant A\n  box One\n    actor B\n  end\n", Q + "  box One\n    actor B\n    participant «A»\n  end\n")]
    [InlineData("""{"op":"group","id":"B"}""", Q + "  box One\n    actor B\n  end\n", Q + "  box One\n  end\n  actor «B»\n")]
    [InlineData("""{"op":"color","id":"A","fill":"red"}""", Q + "  actor A", "error: A sequence diagram has no colours for its participants.")]
    [InlineData("""{"op":"direction","direction":"LR"}""", Q + "  actor A", "error: A sequence diagram has no direction.")]
    public void Participants(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));

    [Theory]
    [InlineData("", "  C->>A: three\n", "  C->>A: three\n  A->>B: «new»\n")]
    [InlineData(""","after":-1""", "  A->>B: one\n", "  A->>B: «new»\n  A->>B: one\n")]
    [InlineData(""","after":0""", "  A->>B: one\n", "  A->>B: one\n  A->>B: «new»\n")]
    [InlineData(""","after":1""", "    B->>C: two\n", "    B->>C: two\n    A->>B: «new»\n")]
    public void Connect_PutsTheMessageInTime(string after, string old, string replaced) =>
        Assert.Equal(Three.Replace(old, replaced, StringComparison.Ordinal), Page.Edit(Three, $$"""{"op":"connect","from":"A","to":"B","label":"new"{{after}}}"""));

    [Theory]
    [InlineData("""{"op":"connect","from":"A","to":"A","after":9}""", Three, "error: The diagram has no such message.")]
    [InlineData("""{"op":"connect","from":"A","to":"A","after":-1}""", Q + "  create actor B\n  A->>B: x\n", Q + "  «A->>A:»\n  create actor B\n  A->>B: x\n")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"a;b"}""", Q + "  A->>B: x\n", Q + "  A->>B: «a#59;b»\n")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"a"}""", Q + "  A->>B:\n", Q + "  A->>B: «a»\n")]
    [InlineData("""{"op":"linkKind","index":0,"kind":"-->>"}""", Q + "  A->>+B: x\n", Q + "  A«-->>»+B: x\n")]
    [InlineData("""{"op":"reverse","index":0}""", Q + "  A->>B: x\n", Q + "  «B»->>A: x\n")]
    [InlineData("""{"op":"deleteLink","index":0}""", Q + "  A->>+B: x\n  B-->>-A: y\n", Q + "  «activate B»\n  B-->>-A: y\n")]
    [InlineData("""{"op":"deleteLink","index":0}""", Q + "  A->>B: x\n  loop z\n    A->>A: y\n  end\n", Q + "  «participant B»\n  loop z\n    A->>A: y\n  end\n")]
    [InlineData("""{"op":"deleteLink","index":1}""", Q + "  A->>B: x\n  create actor C\n  A->>C: y\n  C->>A: z\n", Q + "  A->>B: x\n  actor C\n  C->>A: z\n")]
    [InlineData("""{"op":"deleteLink","index":1}""", Q + "  A->>B: x\n  destroy B\n  A->>B: y\n", Q + "  A->>B: x\n")]
    [InlineData("""{"op":"delete","id":"A"}""", Q + "  A->>+B: x\n  note over A,B: n\n  note left of A: m\n  activate A\n  deactivate A\n  B-->>-A: y\n  B->>C: z\n", Q + "  «activate B»\n  note over B: n\n  deactivate B\n  B->>C: z\n")]
    [InlineData("""{"op":"delete","id":"box@18"}""", Q + "  box One\n    actor B\n  end\n", Q + "    actor B\n")]
    public void Messages(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));
}
