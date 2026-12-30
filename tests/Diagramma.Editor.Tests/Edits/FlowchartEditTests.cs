using Xunit;

namespace Diagramma.Editor.Tests.Edits;

public sealed class FlowchartEditTests {
    [Theory]
    [InlineData("""{"op":"add","label":"New one"}""", "flowchart LR\n  A --> B", "flowchart LR\n  A --> B\n  Newone[\"«New one»\"]")]
    [InlineData("""{"op":"add","label":"New one"}""", "flowchart LR\n  A --> B\n\n", "flowchart LR\n  A --> B\n  Newone[\"«New one»\"]\n\n")]
    [InlineData("""{"op":"add","label":"x"}""", "flowchart LR", "flowchart LR\n    x1[\"«x»\"]")]
    [InlineData("""{"op":"add"}""", "flowchart LR\n  N1", "flowchart LR\n  N1\n  N2[\"«N2»\"]")]
    [InlineData("""{"op":"add","id":"Q","label":"Ask","kind":"diam"}""", "flowchart LR\n\tA", "flowchart LR\n\tA\n\tQ{\"«Ask»\"}")]
    [InlineData("""{"op":"add","label":"Doc","kind":"doc"}""", "flowchart LR\n  A", "flowchart LR\n  A\n  Doc@{ shape: doc, label: \"«Doc»\" }")]
    [InlineData("""{"op":"add","label":"In","group":"G"}""", "flowchart LR\n  subgraph G\n    A\n  end\n  B", "flowchart LR\n  subgraph G\n    A\n    In[\"«In»\"]\n  end\n  B")]
    [InlineData("""{"op":"add","label":"In","group":"G"}""", "flowchart LR\n  subgraph G; A; end", "flowchart LR\n  subgraph G; A; \n    In[\"«In»\"]\n  end")]
    [InlineData("""{"op":"add","label":"Two","kind":"group"}""", "flowchart LR\n  A", "flowchart LR\n  A\n  subgraph Two [\"«Two»\"]\n  end")]
    [InlineData("""{"op":"add","label":"a \"b\" <c>\nd"}""", "flowchart LR\n  A", "flowchart LR\n  A\n  abcd1[\"«a #quot;b#quot; #lt;c#gt;<br/>d»\"]")]
    [InlineData("""{"op":"add","label":"A","id":"A"}""", "flowchart LR\n  A", "error: This id is taken, or is no id.")]
    [InlineData("""{"op":"add","kind":"nothing"}""", "flowchart LR\n  A", "error: This type has no such kind of element.")]
    [InlineData("""{"op":"add","group":"nothing"}""", "flowchart LR\n  A", "error: The diagram has no such group.")]
    [InlineData("""{"op":"add","label":"X","from":"A"}""", "flowchart LR\n  A", "flowchart LR\n  A\n  X[\"«X»\"]\n  A --> X")]
    public void Add(string edit, string source, string expected) => Check(edit, source, expected);

    [Theory]
    [InlineData("""{"op":"connect","from":"A","to":"B"}""", "flowchart LR\n  A\n  B\n", "flowchart LR\n  A\n  B\n  «A --> B»\n")]
    [InlineData("""{"op":"connect","from":"A","to":"G","kind":"-.->","label":"a|b"}""", "flowchart LR\n  A\n  subgraph G\n    B\n  end", "flowchart LR\n  A\n  subgraph G\n    B\n  end\n  «A -.->|\"a|b\"| G»")]
    [InlineData("""{"op":"connect","from":"A","to":"C"}""", "flowchart LR\n  A", "error: The diagram has no such element.")]
    public void Connect(string edit, string source, string expected) => Check(edit, source, expected);

    [Theory]
    [InlineData("A", "Go", "flowchart LR\n  A[Start] --> B", "flowchart LR\n  A[\"«Go»\"] --> B")]
    [InlineData("A", "Go", "flowchart LR\n  A[\"Start\"] --> B", "flowchart LR\n  A[\"«Go»\"] --> B")]
    [InlineData("B", "Go (now)", "flowchart LR\n  A --> B --> C", "flowchart LR\n  A --> B[\"«Go (now)»\"] --> C")]
    [InlineData("A", "x<br>y", "flowchart LR\n  A[\"a<br>b\"]", "flowchart LR\n  A[\"«x<br>y»\"]")]
    [InlineData("A", "Go", "flowchart LR\n  A@{ shape: cyl, label: \"Old\" }", "flowchart LR\n  A@{ shape: cyl, label: \"«Go»\" }")]
    [InlineData("A", "Go", "flowchart LR\n  A@{ shape: cyl }", "flowchart LR\n  A@{ shape: cyl, label: \"«Go»\" }")]
    [InlineData("G", "Two", "flowchart LR\n  subgraph G [One]\n    A\n  end", "flowchart LR\n  subgraph G [\"«Two»\"]\n    A\n  end")]
    [InlineData("G", "Two", "flowchart LR\n  subgraph G\n    A\n  end", "flowchart LR\n  subgraph G [\"«Two»\"]\n    A\n  end")]
    public void Rename(string id, string label, string source, string expected) => Check($$"""{"op":"rename","id":"{{id}}","label":"{{label}}"}""", source, expected);

    [Theory]
    [InlineData("A", "diam", "flowchart LR\n  A[Start] --> B", "flowchart LR\n  A«{Start}» --> B")]
    [InlineData("B", "circle", "flowchart LR\n  A[Start] --> B:::k", "flowchart LR\n  A[Start] --> B«((\"B\"))»:::k")]
    [InlineData("A", "doc", "flowchart LR\n  A[Start] --> B", "flowchart LR\n  A[Start]«@{ shape: doc }» --> B")]
    [InlineData("A", "hex", "flowchart LR\n  A@{ shape: cyl, label: \"Old\" }", "flowchart LR\n  A@{ shape: «hex», label: \"Old\" }")]
    [InlineData("G", "hex", "flowchart LR\n  subgraph G\n    A\n  end", "error: A group has no other shape.")]
    public void Kind(string id, string kind, string source, string expected) => Check($$"""{"op":"kind","id":"{{id}}","kind":"{{kind}}"}""", source, expected);

    [Theory]
    [InlineData("""{"op":"linkLabel","index":0,"label":"no"}""", "flowchart LR\n  A -->|yes| B", "flowchart LR\n  A -->|\"«no»\"| B")]
    [InlineData("""{"op":"linkLabel","index":0,"label":"no"}""", "flowchart LR\n  A -- yes --> B", "flowchart LR\n  A -- \"«no»\" --> B")]
    [InlineData("""{"op":"linkLabel","index":1,"label":"no"}""", "flowchart LR\n  A --> B --> C", "flowchart LR\n  A --> B -->|\"«no»\"| C")]
    [InlineData("""{"op":"linkLabel","index":0,"label":""}""", "flowchart LR\n  A -->|yes| B", "flowchart LR\n  A --> B")]
    [InlineData("""{"op":"linkLabel","index":0,"label":""}""", "flowchart LR\n  A -- yes --> B", "flowchart LR\n  A «-->» B")]
    [InlineData("""{"op":"linkKind","index":0,"kind":"==>"}""", "flowchart LR\n  A -->|yes| B", "flowchart LR\n  A «==>»|yes| B")]
    [InlineData("""{"op":"linkKind","index":0,"kind":"==>"}""", "flowchart LR\n  A -- yes --> B", "flowchart LR\n  A «==>|yes|» B")]
    [InlineData("""{"op":"linkKind","index":0,"kind":"->"}""", "flowchart LR\n  A --> B", "error: This type has no such kind of link.")]
    [InlineData("""{"op":"linkKind","index":1,"kind":"==>"}""", "flowchart LR\n  A --> B", "error: The diagram has no such link.")]
    [InlineData("""{"op":"reverse","index":0}""", "flowchart LR\n  A[a] -->|yes| B{b}", "flowchart LR\n  «B{b}» -->|yes| A[a]")]
    [InlineData("""{"op":"reverse","index":0}""", "flowchart LR\n  A[a] --> B --> C", "flowchart LR\n  «A[a]\n  B --> A\n  B --> C»")]
    [InlineData("""{"op":"reverse","index":1}""", "flowchart LR\n  A & B --> C", "flowchart LR\n  «A --> C\n  C --> B»")]
    [InlineData("""{"op":"deleteLink","index":1}""", "flowchart LR\n  A --> B --> C", "flowchart LR\n  «A --> B\n  C»")]
    [InlineData("""{"op":"deleteLink","index":0}""", "flowchart LR\n  A & B --> C", "flowchart LR\n  «A\n  B --> C»")]
    [InlineData("""{"op":"deleteLink","index":0}""", "flowchart LR\n  A --> B; B --> C; %% last\n  linkStyle 0,1 stroke:red", "flowchart LR\n  «A»; B --> C; %% last\n  linkStyle 0 stroke:red")]
    public void Links(string edit, string source, string expected) => Check(edit, source, expected);

    [Theory]
    [InlineData("A", "", "flowchart LR\n  subgraph G [One]\n    A[x]\n  end\n  B\n", "flowchart LR\n  subgraph G [One]\n  end\n  B\n  «A»[x]\n")]
    [InlineData("A", "", "flowchart LR\n  subgraph G [One]\n    A\n  end\n  A --> B\n", "flowchart LR\n  subgraph G [One]\n  end\n  A --> B\n")]
    [InlineData("A", "", "flowchart LR\n  subgraph G [One]\n    A --> B\n  end\n", "flowchart LR\n  subgraph G [One]\n    B\n  end\n  A --> B\n")]
    [InlineData("B", "G", "flowchart LR\n  subgraph G [One]\n    A\n  end\n  A --> B\n", "flowchart LR\n  subgraph G [One]\n    A\n    «B»\n  end\n  A --> B\n")]
    [InlineData("B", "G", "flowchart LR\n  B[b]\n  subgraph G [One]\n    A\n  end\n", "flowchart LR\n  subgraph G [One]\n    A\n    «B»[b]\n  end\n")]
    [InlineData("A", "H", "flowchart LR\n  subgraph G\n    A[a]\n  end\n  subgraph H\n    B\n  end\n", "flowchart LR\n  subgraph G\n  end\n  subgraph H\n    B\n    «A»[a]\n  end\n")]
    [InlineData("H", "G", "flowchart LR\n  subgraph G\n    A\n  end\n  subgraph H\n    B\n  end\n", "flowchart LR\n  subgraph G\n    A\n    subgraph «H»\n      B\n    end\n  end\n")]
    [InlineData("H", "", "flowchart LR\n  subgraph G\n    subgraph H\n      B\n    end\n  end\n", "flowchart LR\n  subgraph G\n  end\n  subgraph «H»\n    B\n  end\n")]
    [InlineData("G", "H", "flowchart LR\n  subgraph G\n    subgraph H\n      B\n    end\n  end\n", "error: A group cannot stand inside itself.")]
    public void Group(string id, string group, string source, string expected) => Check($$"""{"op":"group","id":"{{id}}","group":"{{group}}"}""", source, expected);

    [Fact]
    public void Group_MakesTheGroupItNames() =>
        Check("""{"op":"group","id":"A","group":"G","label":"One"}""", "flowchart LR\n  A --> B\n", "flowchart LR\n  A --> B\n  subgraph G [\"One\"]\n    «A»\n  end\n");

    [Theory]
    [InlineData("""{"op":"color","id":"A","fill":"#ff0000"}""", "flowchart LR\n  A", "flowchart LR\n  A\n  «style A fill:#ff0000»")]
    [InlineData("""{"op":"color","id":"A","fill":"red","stroke":"#000"}""", "flowchart LR\n  A\n  style A fill:#fff,stroke-width:2px", "flowchart LR\n  A\n  style A «stroke-width:2px,fill:red,stroke:#000»")]
    [InlineData("""{"op":"color","id":"A","fill":""}""", "flowchart LR\n  A\n  style A fill:#fff", "flowchart LR\n  A")]
    [InlineData("""{"op":"color","id":"A","fill":"red;x"}""", "flowchart LR\n  A", "error: This is no colour.")]
    public void Color(string edit, string source, string expected) => Check(edit, source, expected);

    [Theory]
    [InlineData("A", "flowchart LR\n  A[a] --> B\n  C\n", "flowchart LR\n  «B»\n  C\n")]
    [InlineData("B", "flowchart LR\n  A[a] --> B --> C\n", "flowchart LR\n  «A[a]\n  C»\n")]
    [InlineData("A", "flowchart LR\n  A & B --> C\n  A --> D\n", "flowchart LR\n  «B --> C»\n  D\n")]
    [InlineData("A", "flowchart LR\n  A --> B\n  C --> B\n  %% keep\n  style A,C fill:red\n  class A k\n  click A callback\n  linkStyle 0,1 stroke:red", "flowchart LR\n  C --> B\n  %% keep\n  style C fill:red\n  linkStyle 0 stroke:red")]
    [InlineData("G", "flowchart LR\n  subgraph G [One]\n    direction TB\n    A\n  end\n  G --> B", "flowchart LR\n    A\n  B")]
    public void Delete(string id, string source, string expected) => Check($$"""{"op":"delete","id":"{{id}}"}""", source, expected);

    [Theory]
    [InlineData("flowchart LR\n  A", "flowchart «BT»\n  A")]
    [InlineData("flowchart\n  A", "flowchart «BT»\n  A")]
    [InlineData("graph TD; A", "graph «BT»; A")]
    public void Direction(string source, string expected) => Check("""{"op":"direction","direction":"BT"}""", source, expected);

    [Fact]
    public void WindowsLineEnds_Stay() {
        const string source = "flowchart LR\r\n  subgraph G\r\n    A[a]\r\n  end\r\n  A --> B --> C\r\n";
        foreach (string edit in (string[])["""{"op":"add","label":"X","group":"G"}""", """{"op":"add","label":"X","kind":"group"}""", """{"op":"deleteLink","index":0}""", """{"op":"group","id":"A"}""", """{"op":"delete","id":"A"}""", """{"op":"delete","id":"G"}""", """{"op":"color","id":"A","fill":"red"}"""]) {
            string changed = Page.Edit(source, edit);
            Assert.DoesNotContain("error", changed, StringComparison.Ordinal);
            Assert.DoesNotContain("\n", changed.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
            Assert.DoesNotContain("\r", changed.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Delete_KeepsANodeThatOnlyItsLinksNamed() =>
        Check("""{"op":"delete","id":"A"}""", "flowchart LR\n  A --> C\n  C --> A", "flowchart LR\n  C");

    private static void Check(string edit, string source, string expected) => Assert.Equal(expected, Page.Edit(source, edit));
}
