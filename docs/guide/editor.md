# The editor

People can draw and change a diagram with Diagramma's editor, by mouse in the drawing or as Mermaid text beside it. Both are the same diagram:
a change in one is in the other at once.
You can put it on your own web page as one element, `<diagramma-editor>`. It runs in the browser and sends nothing anywhere.

The part that reads and changes the text of a diagram is a .NET library of its own, `Diagramma.Editor`. Use it when you build an
editor that is not a web page, or when a program should change diagrams that people wrote.

## Start from a diagram you have, or write with a live preview

Copy the Mermaid text, or a whole ` ```mermaid ` block from a README, and press Ctrl+V (⌘V on a Mac) on the drawing: the diagram opens, ready to be changed
with the mouse. A text with several blocks gives a list to choose from. In the code, a paste is text as in any editor. [Files, pictures](#open-a-file-or-a-picture)
and links of Mermaid Live open too.

To write and only watch the drawing, press the button beside **Code** and choose **Writing with a live preview**: the code on the left, the drawing on the
right, and nothing else. It follows while you type; a mistake leaves the last good drawing there until it is gone. **Drawing with the mouse** in the same menu
goes back to the shapes and the panel.

## Correct a mistake

A mistake is underlined in the code and listed below it with its line. Where the editor knows a correction, a button beside the message makes it,
such as **Add 'end'**. The same button stands in the line with the mistake while the cursor is there; Ctrl+. (⌘. on a Mac) goes to it. When there are
several, choose the one you meant. Undo takes it back. In C# they come from `DiagramEditor.GetFixes(source)`, or without the editor from
[`MermaidDiagram.GetFixes`](getting-started.md#correct-a-mistake).

## Suggestions while you type

After a letter, the code shows what may stand there: the types of diagram, keywords, directions, arrows, shapes, icons, settings with their values, and
the ids that are in the diagram already. Inside a label, a message or a comment it stays quiet.

The list never takes a key that you meant for the text:

- The arrow down goes into the list. There, `Enter` or `Tab` takes the suggestion.
- Without going in, `Enter` is a new line. `Tab` takes the first suggestion when it begins with what you typed, and indents otherwise.
- `Esc` closes the list until the next word. `Ctrl+Space` opens it anywhere, also before the first letter.

## Rename an id

Put the cursor on an id in the code, such as `Shop` in `Shop[Our shop]`, and press `F2`. Write the new name and press `Enter`: it changes wherever the id
is used, and in no label or message. A name that would make another diagram of it, such as one that is taken, is refused. Undo takes it back in one step.

Without an `F2`, on a phone, select the element in the drawing: its panel has the field **Id in the code**, in the types with shapes and links.

In C#, `DiagramEditor.Complete(source, position)` gives the suggestions, `FindId(source, position)` an id with all its uses, and
`Apply(source, DiagramEdit.RenameId(position, id))` renames it.

## Theme, layout and other settings

Theme, layout and direction are in the panel on the right while nothing is selected; in a narrow editor they are under **Style**. They offer what the
type at hand can have.

**Settings** below them lists every setting that changes a diagram of this type: write in the search field to find one, such as `spacing`, and change
it. The drawing beside the list shows the change at once. The arrow behind a setting gives it its default again, and
**Only those that are set** shows what the diagram sets itself. A value that a setting can't have is refused, with what it takes.

The settings stand in the diagram's own text, in the front matter, so they go wherever the diagram goes. Undo takes a change back. A setting that
Mermaid 13 removed, such as `look`, or a layout that Diagramma does not have, such as `elk`, stays in your text until you change it, with a message.

In C#, `DiagramEditor.GetSettings(source)` gives the settings with their values, and `Apply(source, DiagramEdit.SetSetting(key, value))` changes one.

### Light and dark

The editor is light or dark as the system is, and so is a diagram that names no theme. That is for the screen alone: an export, a copy and a link are of
the diagram as its text says, so such a diagram is exported light. Choose the theme **Dark** for a dark picture.

## Arrange the editor

The button beside **Code** opens a menu: one choice for drawing with the mouse and one for writing with a live preview, the code left, right, below or hidden, the shapes and the panel on either side, each of them shown or not, and
**Reset layout**. Or drag a pane by its head to where it should stand, and the border of the code to make it larger. Without the panel, its row opens under
the drawing from the small toolbar at a selected part, and theme and layout are under **Style** in the bar.

The page on the site remembers it in the browser, and VS Code for all files. In VS Code the designer is also a tab like any other: drag it to another group
or into a window of its own. An editor narrower than 760 pixels has tabs for the code and the drawing instead.

## Change a diagram in the drawing

**Code** in the bar shows the text beside the drawing, or puts it away. [Where everything stands](#arrange-the-editor) is yours to choose.

- **Begin** on an empty page with one of the shapes in the middle, or drag one from the left.
- **+** at the side of a box adds a connected one: before it on the side where links come in, after it on the others. Drag the **+** to another box to
  connect the two. In a sequence diagram it sends a message.
- **+** on a line puts a step in between (flowchart, swimlane and state diagrams). The first half keeps the label.
- **Drag a box** into a group or out of it, in the same types where the panel has the field **Group**. Mermaid chooses the places of the boxes, so a box
  can't be put just anywhere.


Click a part to select it. Its text and what you can do with it are in the panel beside the drawing, and in the small toolbar at the part.

| | Mouse | Keyboard |
|---|---|---|
| Rename | Double-click | `F2`, or `Enter` where it adds nothing |
| Delete | The bin | `Delete` |
| Add | The shapes on the left; in a chart, tree or plan the **+** adds one after the selection | `N`; `Tab` adds one that is connected, or after the selection. In a tree, a board or a plan: `Tab` in the selection, `Enter` beside it |
| Move, in a chart, tree or plan | Drag the selected part to another beside it, or use the arrows | `Alt` with the up or down arrow |
| Put in another, in 13 types | Drag it there: a line or a frame shows where it lands. Or **Move into** in the panel | `Alt` with the left or right arrow |
| Change the shape, icon or kind, in 16 types | The first button above the selection, or the list in the panel | In the panel |
| Connect, in the types with boxes and links | Drag the **+** of a box to another | `C` |

What goes into what: topics, entries, parts and causes into each other (mindmap, tree view, treemap, Ishikawa), cards into columns (Kanban), events into periods
and periods into sections (timeline), tasks into sections (journey, Gantt), items into domains (Cynefin), and blocks, services, C4 elements and use cases into
groups and boundaries. It takes along what is in it. A treemap orders its parts by size and an architecture by its links, so there only what a thing is in can
be chosen. In C4 the last element of a boundary stays, as Mermaid reads no empty one.

Each change is one step to undo. A change that Mermaid could not read is refused, with the reason.

Flowchart, swimlane, sequence, class, state and entity relationship diagrams also have shapes or kinds, groups, line styles and colours. The other types have
these changes:

| Type | Rename, delete, add and move | Only some of these |
|---|---|---|
| Agent flow | Flows | Steps: rename, move, also into another flow; its links then stand behind the flows. Texts on links: rename |
| Architecture | Services, groups | Junctions: no text. Links: no add |
| Block | Blocks, groups with an id | Spaces, groups without an id: no text. Links: delete |
| C4 | Elements, boundaries | Relations: no add |
| Cynefin | Items | Domains, which have fixed names: delete, add. Transitions: no add |
| Event modeling | | Frames: no move, as their numbers give the order |
| Gantt | Tasks, sections | |
| Git graph | Commits, with their tags | Branches: no move; deleted with their commits. Merges, cherry-picks: delete. Checkouts: only add after |
| Ishikawa, mindmap, tree view, treemap | Every node, with what is under it | |
| Journey | Tasks, sections | |
| JSON and YAML | Keys, values in lists | Values of keys: rename |
| Kanban | Cards, columns | |
| Packet | Fields: the bits after it move along | Fields written as places do not move |
| Pie | Slices | |
| Quadrant | Points | Axes, quadrants: rename, delete |
| Radar | Curves | Axes, values: rename |
| Railroad | Rules | Symbols: rename |
| Requirement | Requirements, elements | Relations: delete, move |
| Sankey | | Nodes: no move. Values: no add |
| Timeline | Periods, events, sections | |
| Use case | Actors, use cases, boundaries | Relations: delete, move |
| Venn | Sets, unions | Names in a union: rename. Texts: no add |
| Wardley map | Components | Links: delete, move. Evolutions: delete |
| XY chart | Series | Axes, categories, values: rename |
| ZenUML | Participants | Messages: no add |

A new one takes the value of the one before it, or one in the middle. Axes, Gantt sections and some other lines are not parts of the drawing: put the cursor
on them in the code, and the panel shows them.

### Build one from nothing

The bar beside the drawing has what the type is made of: services, groups and junctions for an architecture, people and systems for C4, commits, branches
and merges for Git, tasks, milestones and sections for a Gantt chart. Click one, or drag it onto the drawing. It goes into what is selected, or into what
you drop it on, when that can hold it. An empty drawing says what to begin with.

Architecture, block, requirement, C4, use case, agent flow, event model, Wardley, Sankey, Cynefin and ZenUML diagrams have links too. Point at an element
and drag from one of the round handles to another element. The panel has the link's kind and its text, and turns it around. Let go beside every element
to add a new one that is linked already; in a Cynefin diagram a link has to end at another domain. By keyboard, Tab adds a linked element, and C goes to
**Connect to** in the panel.

What an element is changes without writing it anew: the shape of a flowchart node, a block, an agent flow step or a mindmap topic, the icon of an
architecture service or group, the macro of a C4 element or boundary, the kind of a requirement or an event model frame, bars or a line in an XY chart, the
state of a Gantt task (active, done, critical, milestone) and the type of a Git commit. Participants, classes and states have kinds too. What would lose
something is refused with the reason: a C4 container with a technology becomes no system until that is taken out.

### Change numbers and dates

Where a place or a size in the drawing is a value, drag it: the ends of a Gantt bar or the bar itself, the top of a bar in an XY chart, the edge of a pie
slice, a point in a quadrant or radar chart, a component of a Wardley map, a face in a journey, the edge of a Sankey link, a packet field, a treemap tile or a
circle in a Venn diagram. The orange handles show what moves. The drawing follows, and the value is beside the pointer. Escape puts it back, and one undo
takes back the whole drag. Numbers go by steps of about a pixel, and stay whole when all the diagram's numbers are.

The panel has the same values as fields, and **All values** lists them for the whole diagram. The up and down arrows in a field change a number by a step, with Shift by ten.
By keyboard in the drawing, V goes to the handle of what is selected, and the arrow keys move it.

Some values have only a field: a Gantt task that starts after another has no start of its own, and a length in months has no fixed size. The size of a union
in a Venn diagram, the ends of an axis and the target of `evolve` in a Wardley map are not dragged either. A pie with more than 12 slices has fields only.

## Open a file or a picture

Press **Open**, or drop files on the editor: `.mmd`, `.mermaid`, `.txt` and `.md` files, and `.svg` and `.png` pictures that hold their Mermaid text. The browser
reads them itself; nothing is sent. A Markdown file with several diagrams gives a list to choose from.

The export window has the box **Keep the Mermaid text in the picture** for SVG and PNG. It is on at first. A picture that you saved with it opens again as the
diagram it was drawn from. Whoever gets the picture can read the text, comments included, so take the tick away when that should not be. Then, and for any other
picture, the editor says that it holds no Mermaid text: it does not guess a diagram from what it sees.

| How the picture travels | Is the text still in it? |
|---|---|
| Saved as SVG or PNG | Yes |
| **Copy the markup** (SVG), pasted here or into a file | Yes |
| **Copy the picture** (PNG) | No. The browser writes a copied picture anew and leaves the text out (tested in Chromium). Send the saved file instead |
| Uploaded to a website or a chat | Often not: many of them make pictures smaller and remove it |

## See the diagram as C#

Above the code, choose **C#** to see the program that builds the diagram with the [builders](builders.md), or **Both** for Mermaid above and C# below.
In a narrow editor C# has a tab. It follows every change of the text and of the drawing, and what you select in the drawing is marked in it. This works for every type.

The program is a file that runs as it is, with the [.NET 10 SDK](https://dotnet.microsoft.com/download). Save it, then:

```shell
dotnet run --file diagram.cs
```

It writes `diagram.svg`. The two lines at the top name the framework and the Diagramma package. In a project of your own, add the package
there and leave them out.

What the builders have no call for stays Mermaid text in a `Raw` call. Those lines are marked, and a note above the code says what they are.

The C# is read only: change the text or the drawing, not the program.

## Share a diagram

**Share** copies, and sends nothing:

| | What you get |
|---|---|
| **Copy link** (`Ctrl+S`) | A link that holds the whole diagram and opens it in the editor |
| **Copy picture with link** | The picture. A click on it opens the diagram, where the program you paste it into keeps links on pictures; one that takes only text gets the link |
| **Copy as a picture** | An HTML `<img>` that holds the drawing itself, for your own page. It has the Mermaid text too, unless you switched that off at the export |
| **Copy as an editor** | A `<diagramma-editor>` with this diagram, for a page [that has the editor's files](#on-your-own-page) |

A page whose content policy has no `data:` for `img-src` does not show the `<img>`: save the SVG as a file there.

## Your diagrams and their versions

The editor on the Diagramma site keeps your diagrams in your browser and nowhere else. Its menu with the name of the diagram has all of them.

**Earlier versions** in that menu shows what the diagram at hand was before. While you change it, a version is kept at most once a minute; the last 20 of a diagram
stay, and the oldest go first. Give a version a name to keep it until you delete it. Going back to one is a change like any other: Undo takes it back, and
the text you had is in the list too.

- When the browser has no room left, versions without a name give up theirs first. If that is not enough, the editor says that the diagram is not saved. It is
  in the editor until you close the page.
- A diagram that you opened from a link and did not change makes room for later ones: the last 20 stay. The link still has it. One that you changed or renamed is yours and stays.

Your own page decides itself what it keeps: the element stores nothing.

## On your own page

Download `diagramma-editor-<version>.zip` from the [releases](https://github.com/trackd/diagramma/releases) and put its folder on your
web server. Then:

```html
<script type="module" src="/diagramma-editor/diagramma-editor.mjs"></script>

<diagramma-editor id="editor" file-name="My plan" value="flowchart LR
  A --> B"></diagramma-editor>
```

Your style sheet says how high it is; without that it is 600 pixels:

```css
diagramma-editor { height: 80vh; --diagramma-accent: #7a1fa2; }
```

Your page keeps the text. The element stores nothing in the browser:

```js
const editor = document.getElementById('editor');
editor.value = await loadPlan();
editor.addEventListener('change', event => savePlan(event.detail.value));
```

It needs a browser from the middle of 2025 or later: Chrome or Edge 137, Firefox 131, or Safari 18.4. The WebAssembly file is about 12 MB, and
compresses well: let your server send it compressed, as `application/wasm`, and `.mjs` files as `text/javascript`. A second one of 2 MB, for changes, suggestions
and exports, loads when it is first needed.

### Attributes

Each has a property too, named in brackets where the name differs.

| Attribute | What it does |
|---|---|
| `value` | The Mermaid text. |
| `file-name` (`fileName`) | The name for exported files. |
| `theme` | `light` or `dark`, for the editor and for a diagram that names no theme. Without it, both follow the system. Exports are of the diagram as its text says. |
| `panels` | What to show beside the drawing: `code csharp designer templates open export`. Without it, all six. |
| `readonly` (`readOnly`) | The diagram can be looked at and exported, not changed. |
| `no-undo` (`noUndo`) | Turns the editor's own undo off, for a page that has its own. |
| `code-width` (`codeWidth`) | The code's part of the width, or of the height when it is below, in percent. |
| `code-view` (`codeView`) | What stands in the code's place: `mermaid`, `csharp` or `both`. |
| `arrangement` | Where things stand, as words: `code-right`, `code-below`, `no-code`, `swapped` (the panel left, the shapes right), `no-shapes`, `no-panel`. Without it: code, shapes, drawing, panel. |
| `base` | The address of the editor's files, when they are not beside `diagramma-editor.mjs`. |

Only as properties:

- `toLink`: your function that takes the text and gives a link to it, now or as a promise. With it the editor has the **Share** menu.
- `engine`: an `Engine` to share between several editors on one page, so that WebAssembly starts only once. Make it with
  `new Engine()`; `diagramma-editor.mjs` exports it. Call its `close()` when you no longer need it.
- `openCSharp`: your function that takes the C# program, to open it in an editor of your own. With it the C# view has a button for that.
- `includeSource`: whether the box **Keep the Mermaid text in the picture** in the export window is ticked. It is `true` at first.
- `canUndo` and `canRedo`, to read.

### Events

| Event | When | `event.detail` |
|---|---|---|
| `change` | The reader changed the text | `value`, the new text; `start`, `length` and `text`, the smallest part of the old text that was replaced and what stands there now; `from` and `to`, the same part as `line` and `character`; `isTyped`, whether it was typed in the code pane |
| `diagnostics` | The text was read | `value`, and `diagnostics`: a list with `severity`, `code` (a name), `id` (its number, such as `DGM102`), `message`, `start`, `length`, `line` and `column` |
| `elementselect` | The reader selected something in the drawing | `kind` (`element`, `group` or `link`), `id`, `start` and `length` in the text; only `kind`, which is null, when nothing is selected |
| `template` | The reader picked a template | `title`, `type` and `value`. After `preventDefault()` the editor leaves its text as it is |
| `open` | The reader opened a file or a picture, or a Mermaid Live link | `name`, `value` and `leftOut`, the names of the link's settings that were not taken over. After `preventDefault()` the editor leaves its text as it is |
| `save` | The reader saves an exported file | `name`, `type` and `data`. After `preventDefault()` there is no download |
| `codewidth` | The reader moved the border between code and drawing | `codeWidth`, in percent |
| `codeview` | The reader changed between Mermaid and C# | `codeView`: `mermaid`, `csharp` or `both` |
| `arrange` | The reader arranged the editor another way | `arrangement`, the new one; keep it to set it at the next visit |

Listen on the element itself: its events do not bubble. `start` and `length` count as JavaScript's strings do. `line` and `character` start at 0 in `change`; in `diagnostics`, `line` and
`column` start at 1.

### Methods

| Method | What it does |
|---|---|
| `load(text)` | Opens another diagram, with a new undo list |
| `undo()`, `redo()` | As the buttons |
| `showPosition(start, length)` | Selects this place in the text, and what it draws, without taking the focus |
| `open(file, …)`, `open(link)` | Opens files, pictures that hold their Mermaid text, or a Mermaid Live link (`#pako:…` or `#base64:…`, with or without what stands before it), as if the reader had; a promise that says whether a diagram was opened |
| `show(panel)` | Goes to `code` or `drawing`, or opens `templates` or `export` |
| `export(kind, options)` | Gives the diagram: `svg`, `text`, `terminal` or `mermaid` as a string, `png` as bytes, `csharp` as `code` and `notes` |
| `settled()` | Waits until the drawing is of the text as it is now |
| `finish()` | Takes the name that is being typed in the drawing, as before you save; a promise that resolves when `value` has it |
| `handleKey(event)` | Takes a key that was pressed outside the editor, such as Ctrl K |
| `handlePaste(event)` | Takes a paste outside the editor: a diagram, or the link or picture of one, is opened |

The options of `export` are `scale` (1 to 4) and `background` (`theme`, `transparent` or a colour as `#rrggbb`) for `png`, `includeSource` for `svg`
and `png` (`false` leaves the Mermaid text out of the picture; `true` when you don't say), `width` and `ascii` for `text`, and `protocol` (`sixel`, `kitty`
or `iterm2`) for `terminal`.

### When your page has the text in an editor of its own

Set `value` when the text changes on your side. The selection stays where it can, and there is no `change` event, so nothing goes round
in circles. Apply each `change` to your text as one small edit, and set `no-undo`, so that there is one undo list: yours.

The element uses `\n` as the end of a line. If your text has `\r\n`, use `from` and `to`, which are right for both.

### Colours

These CSS variables change the editor's colours: `--diagramma-bg`, `-panel`, `-panel2`, `-ink`, `-muted`, `-line`, `-accent`,
`-accent-ink`, `-code-bg` and `-code-ink`. A page's other styles don't reach into the element.

Two slots take your own buttons: `slot="start"` at the start of the bar, and `slot="code"` above the code.

### Content security policy

If your page has a policy, this is what the element needs when its files are on your own server:

```text
script-src 'self' 'wasm-unsafe-eval'; worker-src 'self'; connect-src 'self'; style-src 'self'; img-src blob:
```

It needs no `unsafe-inline`, no `unsafe-eval` and no `blob:` for scripts. When the files are at another address, name that address in
place of `'self'`. A browser starts no worker from another address. The element then runs on the page's own thread: it works the same,
but a large diagram can hold the page up while it is drawn. A page that forbids workers gets the same.

Diagrams are drawn under [`SecurityProfile.Strict`](limits-and-security.md), so a diagram from a stranger is safe to open.

## The library

```shell
dotnet add package Diagramma.Editor
```

A `DiagramEditor` reads a source, changes it, and writes C# for it. Read what is in a diagram:

```csharp
using Diagramma.Editor;

using var editor = new DiagramEditor();
DiagramModel model = editor.Read("flowchart LR\ncart[Cart] -->|check out| paid{Paid?}");

foreach (DiagramElement element in model.Elements)
    Console.WriteLine($"{element.Id}: {element.Label}, a {element.Kind}, at {element.Span.Start}");
foreach (DiagramLink link in model.Links)
    Console.WriteLine($"{link.From} to {link.To}: {link.Label}");
```

```text
cart: Cart, a rect, at 13
paid: Paid?, a diam, at 39
cart to paid: check out
```

Change it. The rest of the text stays as its author wrote it, comments too:

```csharp
string source = "flowchart LR\n%% Ask first\ncart[Cart] --> paid{Paid?}";

using var editor = new DiagramEditor();
EditResult renamed = editor.Apply(source, DiagramEdit.Rename("cart", "Basket"));
EditResult added = editor.Apply(renamed.Source, DiagramEdit.Add("Ship it", from: "paid"));
Console.WriteLine(added.Source);

EditResult wrong = editor.Apply(source, DiagramEdit.Delete("nobody"));
Console.WriteLine($"{wrong.IsApplied}: {wrong.Error}");
```

```text
flowchart LR
%% Ask first
cart["Basket"] --> paid{Paid?}
Shipit["Ship it"]
paid --> Shipit
False: The diagram has no such element.
```

An edit that can't be made leaves the source as it was and says why. No call throws because of what a source says.

Elements and links can be added, renamed, changed and deleted in flowchart, swimlane, sequence, class, state and entity relationship diagrams;
`HasLinks` tells it. In all other types the elements are the lines of the text: a slice, a task, a topic with what is under it, a service. Each can be
renamed, deleted, followed by a new one or moved, as far as its `Actions` say. A list of the types is in
[Change a diagram in the drawing](#change-a-diagram-in-the-drawing). `DiagramEdit.SetSetting`, for the theme and other settings, works for every type.

Find what stands at a place in the text, for example at the cursor:

```csharp
string source = "flowchart LR\ncart[Cart] --> paid{Paid?}";
using var editor = new DiagramEditor();
DiagramElement? found = editor.Read(source).FindElementAt(source.IndexOf("Paid?", StringComparison.Ordinal));
Console.WriteLine(found?.Id);
```

```text
paid
```

Get the C# that builds the same diagram with the [builders](builders.md):

```csharp
using var editor = new DiagramEditor();
CSharpProgram program = editor.WriteCSharp("pie\n\"Paid\" : 42\n\"Open\" : 8");
Console.WriteLine(program.Code);
```

```text
#:property TargetFramework=net10.0
#:package Diagramma@0.1.0

using Diagramma.Mermaid;

// Save as a .cs file and run with dotnet run --file <file.cs>.
var diagram = MermaidDiagram.PieChart()
    .Slice("Paid", 42)
    .Slice("Open", 8);

File.WriteAllText("diagram.svg", diagram.ToSvg());
```

`Notes` lists what the builders have no call for. Use one `DiagramEditor` per thread, and dispose it when you are done.

## From PowerShell

The [module](powershell.md) has `Edit-Diagram` and `Get-DiagramElement`. To use the editor itself, load both libraries:

```powershell
Add-Type -Path ./Diagramma.dll, ./Diagramma.Editor.dll
$editor = [Diagramma.Editor.DiagramEditor]::new()

$plan = "flowchart LR`ncart[Cart] --> paid{Paid?}"
$editor.Read($plan).Elements | ForEach-Object { "$($_.Id): $($_.Label)" }

$change = [Diagramma.Editor.DiagramEdit]::Rename('cart', 'Basket')
$editor.Apply($plan, $change).Source
$editor.Dispose()
```

```text
cart: Cart
paid: Paid?
flowchart LR
cart["Basket"] --> paid{Paid?}
```
