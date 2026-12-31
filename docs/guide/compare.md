# What changed between two versions

Give two versions of a diagram, the older one first. You get a list of what changed, and a picture of it:

```csharp
using Diagramma.Mermaid;

string before = """
    flowchart LR
    cart[Cart] --> pay[Pay]
    pay --> post[Send by post]
    """;
string after = """
    flowchart LR
    cart[Cart] --> pay[Pay by card]
    pay --> mail[Send a mail]
    """;

DiagramComparison changes = MermaidDiagram.Compare(before, after);
File.WriteAllText("changes.svg", changes.ToSvg());
foreach (DiagramChange change in changes.Changes)
    Console.WriteLine($"{change.Kind} {change.Part} {change.Name}");
```

It prints:

```text
Changed Element Pay by card
Removed Element Send by post
Removed Link Pay --> Send by post
Added Element Send a mail
Added Link Pay by card --> Send a mail
```

![The newer flowchart, with the changed box in amber, the new one in green and the removed one in red](images/changes.svg)

The picture is the newer diagram with the removed parts still in it:

| | Line | Sign | Text |
|---|---|---|---|
| Added | thick, green; a dashed or dotted link stays so | `+` | |
| Removed | dashed, red | `−` | |
| Changed or moved | dotted, amber | `~` | the older text or value: "was: Pay" |

`ToPng`, `ToTerminal`, `ToText` and `Arrange` do the same for the other outputs, and take a theme and a layout as everywhere. The picture holds no
Mermaid text, because it is neither of the two diagrams.

## The list

A `DiagramChange` says what happened (`Kind`), to what (`Part`) and its `Name`. `Before` and `After` are its places in the two texts. One of them is
null for a part that is only in the other.

- `Kind` is `Added`, `Removed`, `Changed` or `Moved`. Moved means into another group, or to another place where the order counts, as in a
  sequence diagram.
- `Part` is `Element`, `Group`, `Link` or `Member`.
- A box that got another id but kept its text and its links is changed, not removed and added.
- Colours, styles, settings, comments, titles and the direction are not compared.

A class or an entity that changed is followed by its members that did:

```csharp
using Diagramma.Mermaid;

string before = "classDiagram\nclass Order {\n+int id\n+int total\n}";
string after = "classDiagram\nclass Order {\n+int id\n+decimal total\n+pay()\n}";

foreach (DiagramChange change in MermaidDiagram.Compare(before, after).Changes)
    Console.WriteLine($"{change.Kind} {change.Part} {change.Name}");
```

It prints:

```text
Changed Element Order
Changed Member Order.total
Added Member Order.pay
```

In the picture and in `ToText` the class has the sign, and the words are behind its rows, since a `+` or `-` before a member is its visibility:
`+decimal total (was: +int total)`, `+pay() (added)`. A removed row stays in its place, with `(removed)`. The rows have the colours of the table above.

## What each type shows

All types have the list. The picture depends on the type:

| Types | In the picture |
|---|---|
| `flowchart`, `swimlane`, `agentflow`, `classDiagram`, `stateDiagram`, `erDiagram`, `block`, `architecture`, `requirementDiagram`, C4, `usecase`, `mindmap`, `treeView`, `ishikawa`, `sequenceDiagram`, `journey`, `timeline`, `kanban`, `quadrantChart`, `cynefin` | all changes, and the removed parts |
| `pie`, `treemap`, `xychart`, `radar`, `packet`, `venn`, `gantt` | the changes with their signs and older values, without the removed parts: a slice that is gone would take a share of the pie, and a task would move the ones behind it |
| `gitGraph`, `zenuml`, `json`, `sankey`, `wardley`, `eventmodeling`, `railroad` | the coloured lines, without signs, older texts and removed parts. As terminal text these show the newer diagram without marks |

`ShowsRemovedParts` is false when something was removed that the picture doesn't show. It can also be false for a type of the first row, when the two
versions don't go into one diagram:

```csharp
using Diagramma.Mermaid;

DiagramComparison changes = MermaidDiagram.Compare("pie\n\"Dogs\" : 3\n\"Fish\" : 1", "pie\n\"Dogs\" : 4");
File.WriteAllBytes("changes.png", changes.ToPng());
if (!changes.ShowsRemovedParts) {
    foreach (DiagramChange change in changes.Changes.Where(change => change.Kind == DiagramChangeKind.Removed))
        Console.WriteLine($"Not in the picture: {change.Name}");
}
```

It prints:

```text
Not in the picture: Fish
```

## Mistakes and limits

A mistake in either text throws a `MermaidException`, as `ToSvg` does. Two different types throw an `ArgumentException`. A `SecurityProfile` given to
`Compare` holds for both texts and for the drawing.

On the command line, [`diagramma compare`](command-line.md#compare-two-versions) does the same, and in PowerShell [`Compare-Diagram`](powershell.md#see-what-changed).
