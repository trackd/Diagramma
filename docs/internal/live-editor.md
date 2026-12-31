# The live editor

A page where people write a Mermaid diagram, see it at once, change it with the mouse, and take it away as a picture, text or C# code. It runs
the library itself, compiled to WebAssembly; nothing is sent anywhere. It lives in `src/Diagramma.Editor.Web`, outside the solution, and is published on x64.se at
`/diagramma/editor/`, the way the fullscreen Designer is at `/fullscreen/designer/`.

## Decisions

- **The source text is the only state.** The designer never keeps a model of its own: each change by mouse is an edit of the text, and the
  drawing follows from the text. So undo, sharing and saving have one thing to handle, and an author's comments, order and spelling stay.
- **C# decides, the page shows.** Reading the source, finding what was clicked, editing the text, and writing C# are plain C# in `src/Diagramma.Editor`, without
  anything of a browser, so that `tests/Diagramma.Editor.Tests` can run them on ordinary .NET. The page has the code pane, pointer, panels and files.
  It is a library with a small public API (`DiagramEditor`, `DiagramModel`, `DiagramEdit`), and `src/Diagramma.Editor.Web` uses that alone: the calls below
  and their JSON are in its `EditorEngine.cs`.
- **NetWasm 0.18.1**, as the site's other app: about a tenth of the time per drawing of the interpreted `browser-wasm` build. It is a build tool; the
  library still has no dependency.
  - **What a visitor fetches** (2026-12-30), all files of our page together:

    | | Raw | Brotli 11 | Gzip 9 |
    |---|---|---|---|
    | Until the first drawing | 12.42 MB | 2.74 MB | 3.76 MB |
    | of it `Editor.wasm` | 11.73 MB | 2.57 MB | 3.57 MB |
    | At the first typing, change or export: `Editor.later.lazy.wasm` | 2.00 MB | 0.40 MB | 0.57 MB |

  - **What `Editor.wasm` is made of**: what brotli saves without each group (in KB, so the sum is less than the whole). All of it is ours or .NET's own code,
    compiled ahead of time.

    | Group | Raw | Brotli |
    |---|---|---|
    | The 35 diagram types | 4,059 | 977 |
    | Layout and themes | 2,032 | 489 |
    | .NET: numbers, dates, strings, runtime | 966 | 220 |
    | Reading: syntax, labels, configuration | 1,025 | 193 |
    | Data: texts, tables, fonts | | 168 |
    | Charts | 432 | 117 |
    | .NET: collections and sorting | 939 | 115 |
    | Layout of drawings in letters | 356 | 91 |
    | The designer's model and settings | 337 | 68 |
    | SVG, pictures, measured text | 288 | 65 |
    | Static initialisers | 300 | 40 |
    | .NET: LINQ and JSON | 195 | 37 |

  - **The part that loads later** (`NetWasmCodeSplitting`): `Program.cs` calls edits, suggestions, corrections, the C# view, PNG, text and terminal pictures
    through `LazyModule.LoadAsync`. Such a call gives a promise, and its first use fetches the file. `Engine` lets the other calls go on meanwhile, so a drawing
    never waits for it. A file that does not come rejects the call with a message, and the next call asks for it again. In the extension the file is in the package.
    It is one part: the compiler's memory grows with their number (4.7 GB for one, 8.3 for two, more than 13 for five, which did not end).
  - What is cut off is what nothing else reaches. Drawings in letters stay for the most part: a type's `Read` goes on to pixels or to letters in the same
    method. Without them `Editor.wasm` would be 232 KB smaller (brotli).
  - `NetWasmTypeNames` is `ExceptionTypeNamesOnly`: the names of all types were 152 KB (brotli) at every start, and only a crash's report reads one.
    `NetWasmManagedKnownArgumentSpecialization` is off: its 2,164 copies of methods for constant arguments were 310 KB of brotli, and without them no input
    of the benchmark was slower by more than 1 %. The library has no `Regex`, which with its engine was 68 KB.
  - Left off, as they save raw bytes and nothing that is downloaded: `NetWasmOptimizerMergeSimilarFunctions` (-6 % raw, -0.2 % brotli, and it needs a browser
    with typed function references) and `NetWasmOptimizerLowMemoryUnused` (-1.6 % raw, +0.3 % brotli).
  - **A call out of the module is dear**, the clock's too: more than a microsecond, as NetWasm's host checks its objects each time. So `WorkWatch` reads it
    about twice in a millisecond. At every check it was a seventh of a drawing's time.
- **Plain ES modules and CSS**: no framework, no bundler, no script from another server. The page works under a strict content policy.
- **One element, `<diagramma-editor>`** (`wwwroot/element/diagramma-editor.mjs`), so that others can put the editor on their pages. It works in its
  shadow root, reads neither the page's address nor storage, has no state in its modules, and stops its worker and its listeners when it is removed.
  What a page may want to do itself is an option or an event: [the guide](../guide/editor.md) lists them. Our own page (`wwwroot/app.mjs`) is a thin
  user of it: drafts, links that hold a diagram, the site's colours, and `?dev`, which sends the calls to the development server.
- **The C# view** (`element/csharp.mjs`) asks C# only while it is in sight, after the drawing, and with the lowest urgency; a newer source takes the
  place of one that waits. The line of the selection is found by its label or id in quotes, so two of the same name mark the first.
- **Words as parts**: a statement that the library draws without a part (a gantt section, an axis, a category) is selected by its words in the picture.
- **The policy**: `script-src 'self' 'wasm-unsafe-eval'` is enough, also without a worker. NetWasm's own output imports `Editor.raw-adapter.mjs` from a
  `blob:` address after checking its hash; the project file rewrites that one import to the same file beside it (`PublishPageModule`), and
  fails when NetWasm writes the module in another shape. A worker with files from another address does not start; then the module runs on the page's thread.
- **The element's width decides, not the window's** (container queries): narrow, it has tabs as on a phone. Menus and messages are popovers, so nothing
  around the element cuts them off or moves them; dialogs follow the window.
- **Diagrams are from strangers**: a shared link carries a source, so the page draws under `SecurityProfile.Strict` and puts the SVG in a shadow root.

## What is on the page

- **Code**: line numbers, colours, the mistakes underlined with their message, find, undo.
- **Drawing**: pan, zoom, fit; hover and click show what an element is and select its text in the code, and the other way round.
- **Designer**, for flowchart, sequence, class, state and entity relationship: add an element, connect by dragging from one to another, rename
  by double click, change shape, line, arrowhead and colour, move into a group, delete. For every other type: add from the bar, rename, move, delete, and
  where the type has links, connect them the same way. A statement is dragged into another one (`landing.mjs` finds the place, `PlaceEdit.cs` writes it). Values are dragged in the drawing, or changed in the panel's fields and its table.
- **Templates**: several per type for all 34 types, with pictures, searchable, from a small start to a full example.
- **Look**: theme, look, layout, direction. They are written into the source's own front matter, so that the diagram looks the same in Mermaid.
- **Open**: a button, or a drop on the editor, for `.mmd`, `.mermaid`, `.txt` and `.md` files, of all 35 types (`open.mjs`), and for `.svg` and `.png` that hold their source: C# reads it, the page never looks into a picture. The browser reads them; nothing is sent. Of several diagrams
  the reader picks one from a list. The element raises `open`, and our page makes a draft of it. The panel `open` turns it off, as in VS Code.
- **Mermaid Live links** (`live.mjs`), of all types: `#pako:` and `#base64:`, pasted alone in the code or on the drawing, or behind our page's address. The link is read here and never
  visited. Whoever made it is a stranger: at most 2,000,000 bytes unpacked, own properties only, and the settings go to C# as text. `DiagramEditor.AddSettings` tries each in a
  small diagram and writes only those that Mermaid reads there without a remark; what the source says itself stays. The others are named in a message.
- **Take away**: SVG, PNG (1x to 4x), terminal text (Unicode or ASCII, any width), sixel, kitty and iTerm2, the Mermaid source, C# that
  builds the same diagram with the fluent API, a link that holds the diagram, and the same as a Mermaid Live link: that one is only copied, never opened.
- Drafts are kept in the browser (`drafts.mjs`), with a version of the text before a change, at most one a minute (`versions.mjs`). What is bounded: 20 versions without a name and 20
  with one for each draft, 500,000 characters for those of a draft and 1,500,000 for all, and 20 drafts or 500,000 characters that only came from links.
  Room is made for the present text only: automatic versions go first, the oldest of any draft; a link's text takes none away. What the browser does not take
  stays in the page's memory, which is read before the storage (`storage.mjs`), and the page says so. `tests/drafts.test.mjs` runs without a browser. Light and dark follow the site. Everything can be done by keyboard, and it works on a phone.

## Calls between the page and C#

Every call takes and gives strings (JSON) or bytes. Offsets are UTF-16, as in JavaScript. From the module, JSON and SVG come as UTF-8 bytes, which
`element/answer.mjs` decodes: a .NET string is copied letter by letter, 0.5 ms for 200 KB. `render`, `model`, `settings`, `findId` and `readSource` answer at
once, the others with a promise (the part that loads later).

| Call | Gives |
|---|---|
| `render(source, optionsJson)` | the SVG as it is (nothing when there is no drawing), and on the last line the JSON: `{type, width, height, ms, diagnostics: [{severity, code, id, start, length, line, column, message}], parts: [{id, kind, start, length, x, y, w, h}]}` |
| `model(source)` | `{type, editable, direction, groups, elements: [{id, label, kind, group, span, labelSpan}], links: [{index, from, to, label, kind, span}], kinds, linkKinds}` |
| `edit(source, editJson)` | `{source, select: {start, length}}`, or `{error}` when the edit cannot be made |
| `text(source, width, ascii)` | the terminal text |
| `terminal(source, protocol)` | the sixel, kitty or iTerm2 sequence |
| `png(source, scale, background, includeSource)` | the PNG's bytes |
| `readSource(bytes)` | `{source}`, the Mermaid text inside an SVG or PNG file, or `{}` |
| `fixes(source)` | `{fixes: [{code, start, length, title, changes: [{start, length, text}]}]}`: the corrections for the mistakes of `render`; several with the same `code` and `start` are a choice |
| `complete(source, position)` | `{start, length, choice, items: [{kind, text, name?, insert?}]}`: what may be written there in place of the word before the caret, the likeliest first. `choice`: one of a few has to stand there, so the list helps before a letter is typed |
| `findId(source, position)` | `{id, start, length, uses: [{start, length}]}`, or `{}` where there is no id |
| `settings(source)` | `{settings: [{key, type, values?, minimum?, maximum?, usual?, value?}]}`: the settings that change a diagram of this type. `type` is `choice`, `boolean`, `number` or `text`; `usual` the default, `value` what the source says. None for a source without a type |
| `csharp(source)` | `{code, notes}`: the program, and what the builders have no call for |

The edit `{op: 'settings', settings: {…}}` takes over the settings of a Mermaid Live link; its answer has `leftOut`, the names of those that were not.

Edits: `add`, `connect`, `rename`, `kind`, `linkLabel`, `linkKind`, `reverse`, `group`, `color`, `delete`, `deleteLink`, `direction`, `config` (a front matter
key and its value).

An edit is `{op, …}`, with these fields:

| `op` | Fields |
|---|---|
| `add` | `label?`, `kind?` (one of `kinds`, or `group`), `group?`, `id?`, `from?` (connects it from there too), `after?` |
| `connect` | `from`, `to`, `kind?` (one of `linkKinds`), `label?`, `after?` |
| `rename` | `id`, `label` |
| `kind` | `id`, `kind` |
| `linkLabel`, `linkKind`, `reverse`, `deleteLink` | `index`, and `label` or `kind` |
| `group` | `id`, `group` (null or empty: out of every group), `label?` (makes the group when there is none of that id) |
| `color` | `id`, `fill?`, `stroke?`, `color?`: `#rrggbb` or a name; an empty text takes the colour out |
| `delete` | `id`; a group's own boxes stay, but the starts and ends of a state go with it |
| `direction` | `direction`: TB, LR, RL or BT |
| `config` | `key` (dots for nested ones), `value` (null or empty takes it out) |
| `setting` | as `config`, but only a key and a value that `settings` has |

`model`, `edit` and `csharp` refuse a source longer than the 50,000 characters that are drawn. No call throws, whatever it gets.

`after` is for sequence diagrams: the index of the message to write behind, in its block, or -1 for before the first.
`config` works for every type. A key is one of `config:`, but `title` and `displayMode` stand beside it; a directive that has the key is what changes.

`csharp` gives a whole program, a file for `dotnet run --file`: `CSharpCode.Head` writes the `#:` lines at its top, with the version of the build. It
can only restore once that version of `Diagramma` is on nuget.org; until then `dotnet run --file tools/RunCSharp.cs -- <empty folder>` proves it with a package of
its own: it runs one program of every type and compares the pictures. A type without a builder gets one that draws the source. What a builder has no call for stands in `Raw` with the
builder's ids; what `Raw` cannot hold either is a comment at the top. `code` is empty for a source with errors. All names of the library that the programs
use are in `src/Diagramma.Editor/CSharp/CSharpNames.cs`. `CSharpTests` compiles and runs the programs of the corpus; what differs is listed there with its reason.

The names that `complete` offers come from the parsers, the shape and icon tables and Mermaid's config schema, through `MermaidNames` in the library; `Completer.cs` only
knows where each may stand. `{op: 'renameId', index, id}` gives the id at the place `index` another name wherever it is used: `IdEdit.cs` finds the uses by their letters, outside texts and
comments, and takes the new source only when it reads as the same diagram. The word lists beside the
parsers (`IDiagramParser.Values`, `Properties`) stand by hand; `MermaidNamesTests` asks each parser for every word, and for the words that would be missing.

In the page, `element/suggest.mjs` shows the list and `element/new-id.mjs` the field of F2. The focus stays in the code (`aria-activedescendant`), and `complete` is asked with the least
urgency, so a drawing goes first. VS Code asks by itself after a letter and `: - . > "`, never after a blank or a brace: Enter there means a new line, and VS Code would take the first
suggestion.

`element/settings.mjs` is the list of the settings. The bar's theme and layout take their choices from the same call, which the page makes once for each type and after every change
while the list is open. `MermaidNames.GetSettings` has only what a drawing of ours uses: `MermaidSettingsTests` draws with every setting of every type. The names of the
themes in the page (`themeNames`) are the page's own; every other value has Mermaid's word.

Labels in a model are as they are read, with line breaks for `<br>`; those in an edit are taken literally, and a line break becomes a `<br/>`.
Mermaid writes every start and end of a state diagram as `[*]`; in `model`, in the parts of `render` and in edits each has its own id: `[*]start`
and `[*]end` at the top, `[*]start@G` and `[*]end@G` in the state `G`, and `[*]start@G#2` in its second region (`#3` and so on). `connect` also takes
one that is not there yet. `model` has `theme`, `look` and `layout` as well, empty when the source does not say. A sequence diagram's box has the id
`box@` and its place in the source, so it is good for this source only. The types are `flowchart`, `swimlane`, `sequence`, `class`, `state`, `er`, `gantt`,
`pie`, `xychart` and so on: `src/Diagramma.Editor/Model/DiagramTypes.cs`. `render` takes `mermaid13`, `mermaid13-dark` and Mermaid's own names as its theme;
`png` takes `#rrggbb`, `theme` or `transparent` as the background; `includeSource` in the options of `render` keeps the source in the SVG; `terminal` takes `sixel`, `kitty` or `iterm2`.

`connect` takes `sides` in an architecture: the side it leaves and the one it enters, as `RL`; the page chooses those that face each other.

The types with `items: true` have no edit class of their own: their `elements` are the statements, each with `actions` (1 rename, 2 delete, 4 add after, 8 move up,
16 move down) and an id of its kind, `@` and its place, good for this source only. Edits: `rename`, `delete`, `addAfter`, `moveUp` and `moveDown`, with `id` and `label`.
`src/Diagramma.Editor/Model/Items.cs` is the one table of what is a statement and what it takes, `Offers.cs` the one of what the bar offers and how elements are linked (`linkKinds`, and 32 in `actions`). `ItemEdit.cs` writes an edit in each way the type may read, and takes the
first in which all else reads as it did. `ItemEditTests` lists every edit of the corpus that is refused.

A statement's `values` are its numbers, dates and lengths (`Values.cs` is the table), changed by `{op: 'values', id, values: {Start: '2026-01-31', Length: '86400s'}}`: dates
in ISO form and lengths in seconds are written in the source's own form. A part's `grips` (`Grips.cs`) say which edge of it can be dragged and what a pixel is worth
there. `values.mjs` on the page turns a drag into values. While it goes on the page draws the text that the edit would give and leaves the code alone; the edit itself is one, at the
end. In a treemap, a Venn diagram and a Sankey diagram everything moves with every value, so the page searches for the value whose drawn edge is at the pointer. Where there is none,
because the larger tile or circle comes first, it takes what a pixel was worth at the start. In a Gantt or XY chart whose axis follows its values the pointer also counts by the scale at the start.

Two rules hold for every edit, and tests run them over the whole corpus of examples: the text outside the edit stays as it was, and the
new source has no error that the old one had not.

What the designer still leaves to the code, on purpose for 0.1:

- Railroad: the order of the symbols of a rule. C4 in its beta form: a bar to add from.
- ZenUML: a message into or out of a block, and a participant's `@Actor`. JSON and YAML: a key into another object.
- Wardley map: a component made an anchor, and back.
- Agentflow: deleting a step, and moving one that a link names first or that stands in a `global` block. A step that goes into another flow takes the
  links that name it out of the flows, to the end of the source: a flow holds every step it names. Git: a commit's second tag and those after it.
- Block: the name of a group without an id.

## The extension for VS Code

`src/Diagramma.VSCode`, plain CommonJS without a bundler or npm packages, as the fullscreen Designer's is.

- **One module, in the extension host.** `src/Diagramma.Editor.Web` is published for Node.js (`NetWasmJavaScriptHosts=node`) and runs on a thread
  of its own (`engine.cjs`, `engine-worker.mjs`). So mistakes are found without a panel, and every panel shares it. A panel holds the element with
  an `Engine` whose `call` goes to the host by message; there is no WebAssembly in a panel, and its policy allows none.
- **The preview** is the element with `readOnly` and no panels. One panel follows the cursor, as the Markdown preview does. `diagrams.cjs` finds
  the blocks and moves places between a diagram and its document.
- **The designer** is a custom text editor with `noUndo`. Each `change` becomes one small `WorkspaceEdit` that says which version of the document it
  was made in; one for another version is refused, and the document's text wins.
- **Untrusted folders**: the extension works in them as in any other. Every drawing has the engine's own profile, `SecurityProfile.Strict`; nothing in
  a file or a setting chooses another, and a panel's policy lets a picture load nothing.
- **Themes**: the preview is drawn in `mermaid13-dark` in a dark VS Code, and so is the designer; an export has the diagram's own theme.
- **Tests**: `Build-Vsix.ps1` first (PowerShell 7, Node.js and a .NET 10.0.4xx SDK), then `node --test src/Diagramma.VSCode/tests/*.test.mjs`. They unpack
  the package and run it with a stand-in for VS Code (`tests/vscode.mjs`), its pages in Chromium. `tests/Run-ExtensionTest.ps1` runs the
  package in a real VS Code with a profile of its own, on Windows and Linux.

## On x64.se

`x64-site.patch` beside this page is the change to trackd/web, not published there. It gives the site a template for .NET libraries in the frame of its
modules (`src/components/library`, `src/lib/library.mjs`, `docs/add-library.md`): an overview, the guide in groups, and the API reference by task and by
namespace with a page for each public type. Diagramma is its first library, from `content/libraries/diagramma.json`: `/diagramma/`,
`/diagramma/reference/`, and the editor at `/diagramma/editor/` (the guide's page about it is `/diagramma/editor-guide/`). Its card is on the home page,
its pages in search and sitemap. The PowerShell module is not part of it: it goes the way of the site's other modules (`docs/add-module.md` there). It applies
to 4f28443.

The site makes the docs itself. The job `diagramma` in its `site.yml` checks this repository out at `DIAGRAMMA_REF`, copies `docs/guide`, writes the API
reference from the XML docs in `src` (`tools/reference/MakeReference.cs`), and publishes the editor. None of it is kept in trackd/web: a new version on
the site is a new `DIAGRAMMA_REF`. The job needs this repository to be public, and has not run on GitHub yet.

In a checkout of trackd/web:

1. `git apply x64-site.patch`.
2. Set `DIAGRAMMA_REF` in `.github/workflows/site.yml` to the commit of the release.
3. To look at it there: `node tools/sync-library.mjs diagramma <this checkout>` (needs the .NET 10 SDK), `npm test`, `npm run dev`.

A new page of the guide also goes into a group of `content/libraries/diagramma.json` there; the build names one that is missing. The patch goes away when
it is applied.

## Tests

- `dotnet test tests/Diagramma.Editor.Tests`: every call on ordinary .NET, over the whole corpus (about 35 s).
- `node --test src/Diagramma.Editor.Web/tests/*.test.mjs`: the page, and in `element.test.mjs` the element on another page, in Chromium. It starts
  `src/Diagramma.Editor.Web/DevServer` itself.
- The same on WebAssembly: publish the editor, serve its `wwwroot` with any static server that knows `.wasm` and `.mjs`, and set
  `EDITOR_WASM=1` and `EDITOR_URL` to its address. Only this run tries the policy without a worker and files at another address. On 2026-12-29 all 97 templates gave the same SVG, text, C# and model on both.
