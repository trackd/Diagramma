using Xunit;

namespace Diagramma.Editor.Tests.Edits;

public sealed class StatementEditTests {
    private const string C = "classDiagram\n", S = "stateDiagram-v2\n", E = "erDiagram\n";

    [Theory]
    [InlineData("""{"op":"add","label":"A b"}""", C + "  A --> B\n", C + "  A --> B\n  class Ab[\"«A b»\"]\n")]
    [InlineData("""{"op":"add","label":"Shape","kind":"interface"}""", C + "  class A", C + "  class A\n  class «Shape» {\n    <<interface>>\n  }")]
    [InlineData("""{"op":"add","label":"X","group":"N"}""", C + "  namespace N {\n    class A\n  }", C + "  namespace N {\n    class A\n    class «X»\n  }")]
    [InlineData("""{"op":"add","label":"X","kind":"group"}""", C + "  class A", "error: A namespace needs a class: move one into a new group.")]
    [InlineData("""{"op":"connect","from":"A","to":"a b","kind":"<|--","label":"is"}""", C + "  class A\n  class `a b`", C + "  class A\n  class `a b`\n  «A <|-- `a b` : is»")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", C + "  A --> B", C + "  A --> B\n  class A[\"«x»\"]")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", C + "  class A~T~ {\n    +int y\n  }", C + "  class A~T~[\"«x»\"] {\n    +int y\n  }")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", C + "  class A[\"old\"]", C + "  class A[\"«x»\"]")]
    [InlineData("""{"op":"kind","id":"A","kind":"interface"}""", C + "  class A {\n    +int y\n  }", C + "  class A {\n    «<<interface>>»\n    +int y\n  }")]
    [InlineData("""{"op":"kind","id":"A","kind":"class"}""", C + "  class A {\n    <<interface>>\n    +int y\n  }", C + "  class A {\n    +int y\n  }")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"x"}""", C + "  A --> B", C + "  A --> B : «x»")]
    [InlineData("""{"op":"linkLabel","index":0,"label":""}""", C + "  A --> B : go", C + "  A --> B")]
    [InlineData("""{"op":"linkKind","index":0,"kind":"*--"}""", C + "  A --> B : go", C + "  A «*--» B : go")]
    [InlineData("""{"op":"reverse","index":0}""", C + "  A \"1\" --> \"*\" B : go", C + "  «B \"*\" --> \"1\" A» : go")]
    [InlineData("""{"op":"group","id":"A"}""", C + "  namespace N {\n    class A {\n      +int x\n    }\n  }\n  A --> B\n", C + "  A --> B\n  class «A» {\n    +int x\n  }\n")]
    [InlineData("""{"op":"group","id":"B","group":"N"}""", C + "  namespace N {\n    class A\n  }\n  A --> B\n", C + "  namespace N {\n    class A\n    class «B»\n  }\n  A --> B\n")]
    [InlineData("""{"op":"group","id":"B","group":"M","label":"M"}""", C + "  A --> B\n", C + "  A --> B\n  namespace M {\n    class «B»\n  }\n")]
    [InlineData("""{"op":"delete","id":"A"}""", C + "  %% first\n  A --> B\n  A : +foo()\n  note for A \"hi\"\n  C --> A\n  C --> D\n  style A fill:red\n", C + "  %% first\n  «class B»\n  C --> D\n")]
    [InlineData("""{"op":"delete","id":"N"}""", C + "  namespace N {\n    class A\n  }\n", C + "    class A\n")]
    [InlineData("""{"op":"deleteLink","index":0}""", C + "  A --> B\n  A --> C\n", C + "  «class B»\n  A --> C\n")]
    [InlineData("""{"op":"direction","direction":"LR"}""", C + "  A --> B\n", C + "  «direction LR»\n  A --> B\n")]
    [InlineData("""{"op":"color","id":"A","fill":"red"}""", C + "  A --> B\n", C + "  A --> B\n  «style A fill:red»\n")]
    [InlineData("""{"op":"delete","id":"A"}""", C + "  namespace N {\n    class A\n    A --> B\n    B --> C\n  }\n", C + "  namespace N {\n    A --> B\n    B --> C\n  }\n")]
    public void Class(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));

    [Theory]
    [InlineData("""{"op":"add","label":"Wait here"}""", S + "  [*] --> A\n", S + "  [*] --> A\n  state \"«Wait here»\" as Waithere\n")]
    [InlineData("""{"op":"add","id":"F","kind":"fork"}""", S + "  A", S + "  A\n  state «F» <<fork>>")]
    [InlineData("""{"op":"add","label":"Outer","kind":"group"}""", S + "  A", S + "  A\n  state «Outer» {\n  }")]
    [InlineData("""{"op":"connect","from":"A","to":"[*]end"}""", S + "  [*] --> A\n", S + "  [*] --> A\n  «A --> [*]»\n")]
    [InlineData("""{"op":"connect","from":"A","to":"[*]end@G"}""", S + "  state G {\n    [*] --> A\n  }\n", S + "  state G {\n    [*] --> A\n    «A --> [*]»\n  }\n")]
    [InlineData("""{"op":"connect","from":"[*]start@G#2","to":"B"}""", S + "  state G {\n    [*] --> A\n    --\n    [*] --> C\n    B\n  }\n", S + "  state G {\n    [*] --> A\n    --\n    [*] --> C\n    «[*] --> B»\n    B\n  }\n")]
    [InlineData("""{"op":"connect","from":"[*]end","to":"A"}""", S + "  A --> [*]", "error: Nothing goes on from an end.")]
    [InlineData("""{"op":"connect","from":"[*]start@X","to":"A"}""", S + "  A --> [*]", "error: The diagram has no such element.")]
    [InlineData("""{"op":"connect","from":"[*]","to":"A"}""", S + "  A --> [*]", "error: The diagram has no such element.")]
    [InlineData("""{"op":"rename","id":"A","label":"x: y"}""", S + "  A --> B\n  B --> C", S + "  A --> B\n  A : «x#58; y»\n  B --> C")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", S + "  state \"old\" as A", S + "  state \"«x»\" as A")]
    [InlineData("""{"op":"rename","id":"G","label":"x"}""", S + "  state G {\n    A\n  }", S + "  state \"«x»\" as G {\n    A\n  }")]
    [InlineData("""{"op":"rename","id":"[*]start","label":"x"}""", S + "  [*] --> A", "error: This has no text.")]
    [InlineData("""{"op":"kind","id":"A","kind":"choice"}""", S + "  B --> A", S + "  «state A <<choice>>»\n  B --> A")]
    [InlineData("""{"op":"kind","id":"A","kind":"fork"}""", S + "  B --> A\n  state A <<choice>>\n  C", S + "  «state A <<fork>>»\n  B --> A\n  C")]
    [InlineData("""{"op":"kind","id":"A","kind":"state"}""", S + "  state A <<choice>>\n  B --> A", S + "  state A\n  B --> A")]
    [InlineData("""{"op":"reverse","index":0}""", S + "  A --> B : go", S + "  «B» --> A : go")]
    [InlineData("""{"op":"group","id":"A","group":"G"}""", S + "  A --> B\n  state G {\n    C\n  }", S + "  A --> B\n  state G {\n    C\n    «A»\n  }")]
    [InlineData("""{"op":"group","id":"A"}""", S + "  state G {\n    A --> B\n  }", S + "  state G {\n    B\n  }\n  A --> B")]
    [InlineData("""{"op":"delete","id":"[*]end"}""", S + "  [*] --> A\n  A --> [*]\n  state G {\n    B --> [*]\n  }\n", S + "  [*] --> A\n  state G {\n    B --> [*]\n  }\n")]
    [InlineData("""{"op":"delete","id":"[*]end@G"}""", S + "  [*] --> A\n  A --> [*]\n  state G {\n    B --> [*]\n  }\n", S + "  [*] --> A\n  A --> [*]\n  state G {\n    «B»\n  }\n")]
    [InlineData("""{"op":"delete","id":"A"}""", S + "  [*] --> A\n  A --> B : x\n  A : text\n  note right of A : hi\n  class A,B k\n", S + "  B\n  class B k\n")]
    [InlineData("""{"op":"direction","direction":"LR"}""", S + "  direction TB\n  A", S + "  direction «LR»\n  A")]
    public void State(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));

    [Fact]
    public void State_EachStartAndEndHasItsOwnId() {
        const string source = S + "[*] --> A\nA --> [*]\nstate G {\n  [*] --> B\n  B --> [*]\n  --\n  [*] --> C\n}\n";
        string[] ids = [.. Page.Model(source).GetProperty("elements").EnumerateArray().Select(element => element.Text("id"))];
        Assert.Equal(["[*]start", "A", "[*]end", "[*]start@G", "B", "[*]end@G", "[*]start@G#2", "C"], ids);
        Assert.Equal(ids.Order(), Page.Render(source).GetProperty("parts").EnumerateArray().Where(part => part.Text("kind") == "node").Select(part => part.Text("id")).Order());
        Assert.Equal(("B", "[*]end@G"), (Page.Model(source).GetProperty("links")[3].Text("from"), Page.Model(source).GetProperty("links")[3].Text("to")));
    }

    [Theory]
    [InlineData("""{"op":"add","label":"Order line"}""", E + "  A\n", E + "  A\n  Orderline[\"«Order line»\"]\n")]
    [InlineData("""{"op":"add","label":"G","kind":"group"}""", E + "  A\n", E + "  A\n  subgraph «G»\n  end\n")]
    [InlineData("""{"op":"connect","from":"A","to":"a b"}""", E + "  A\n  \"a b\"\n", E + "  A\n  \"a b\"\n  «A ||--o{ \"a b\" : \"\"»\n")]
    [InlineData("""{"op":"connect","from":"A","to":"B","kind":"||--||","label":"has a"}""", E + "  A\n  B\n", E + "  A\n  B\n  «A ||--|| B : \"has a\"»\n")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", E + "  A {\n    int id\n  }\n", E + "  A[\"«x»\"] {\n    int id\n  }\n")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", E + "  A[\"old\"]\n", E + "  A[\"«x»\"]\n")]
    [InlineData("""{"op":"rename","id":"A","label":"x"}""", E + "  A ||--o{ B : has\n", E + "  A ||--o{ B : has\n  A[\"«x»\"]\n")]
    [InlineData("""{"op":"rename","id":"G","label":"x"}""", E + "  subgraph G\n    A\n  end\n", E + "  subgraph G [\"«x»\"]\n    A\n  end\n")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"x y"}""", E + "  A ||--o{ B : has\n", E + "  A ||--o{ B : \"«x y»\"\n")]
    [InlineData("""{"op":"linkLabel","index":0,"label":""}""", E + "  A ||--o{ B : has\n", E + "  A ||--o{ B : «\"\"»\n")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"x"}""", E + "  A ||--o{ B : \"\"\n", E + "  A ||--o{ B : \"«x»\"\n")]
    [InlineData("""{"op":"reverse","index":0}""", E + "  A ||--o{ \"a b\" : has\n", E + "  «\"a b\"» ||--o{ A : has\n")]
    [InlineData("""{"op":"group","id":"A"}""", E + "  subgraph G\n    A ||--o{ B : x\n  end\n", E + "  subgraph G\n    B\n  end\n  A ||--o{ B : x\n")]
    [InlineData("""{"op":"delete","id":"A"}""", E + "  A ||--o{ B : x\n  A {\n    int id\n  }\n  %% end\n", E + "  «B»\n  %% end\n")]
    [InlineData("""{"op":"deleteLink","index":0}""", E + "  A ||--o{ B : x\n", E + "  «A\n  B»\n")]
    public void Entity(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));
}
