# Diagramma for Mermaid

See your [Mermaid](https://mermaid.js.org/) diagrams in VS Code while you write them, in `.mmd` files and in Markdown. Change them by mouse if
you like, and take them away as a picture, text or C#. VS Code's own Markdown preview shows them too.

![A file with a flowchart, and its preview beside it](images/vscode.png)

Everything is drawn on your own computer by [Diagramma](https://github.com/trackd/diagramma), a library that reads Mermaid 13 without a browser.
The extension sends nothing anywhere, and works without a network.

[Documentation](https://x64.se/lib/diagramma/) · [Live editor](https://x64.se/lib/diagramma/editor/)

## Preview

In VS Code, open **Extensions** (`Ctrl+Shift+X`, or `Cmd+Shift+X` on a Mac), look for `Diagramma`, and press **Install**. Then make a file `flow.mmd`
with a first diagram:

```text
flowchart LR
Cart --> Paid
```

Open a `.mmd` or `.mermaid` file and press the preview button at the top right, or run **Diagramma: Preview Diagram** from the command palette
(`Ctrl+Shift+P`, or `Cmd+Shift+P` on a Mac).

In a Markdown file, press **Preview diagram** above a `mermaid` block.

The preview is drawn again as you type. It shows the diagram that your cursor is in, so it goes along when you move to another block or another
file. The cursor and the drawing point at each other: put the cursor in a box's line and the box gets an outline; click a box and its text is
selected. Use the mouse wheel or the buttons to zoom, and drag to move.

The drawing is light or dark, as VS Code is. A diagram that names a [theme](themes.md) of its own keeps it.

## In the Markdown preview

Open VS Code's Markdown preview (`Ctrl+Shift+V`, or `Ctrl+K V` beside the text). Each `mermaid` block is drawn in its place, and drawn again as you
type. While a block has a mistake, the last good drawing stays, with the mistake and its line below it.

![A Markdown file, and its preview with the diagrams in place](images/vscode-markdown.png)

- **Buttons** come up over a drawing: smaller, larger, fit to width, and open large. The last one has the designer, copy and export. A size that you
  pick lasts until the preview is closed.
- **Click a drawing** to see it larger, over the preview, at the place that you clicked. A shaded side means that the drawing goes on there: drag or use
  the arrow keys to move, turn the mouse wheel to zoom, and press `0` for the whole. Page Up and Page Down go to the other diagrams, and `Esc` goes back. It fills the preview's own part of the window, not more: VS Code does not let a preview draw outside it.
- **In the text**, hold the mouse over a block to see its drawing there.

| Setting | What it does |
|---|---|
| `diagramma.markdown.enabled` | Turn it off to get VS Code's own drawings back |
| `diagramma.markdown.hover` | The drawing over a block in the text |
| `diagramma.markdown.theme` | `auto` is light or dark as VS Code is; or `light`, or `dark` |
| `diagramma.markdown.defaultSize` | `fit` is never wider than the page; `natural` is the diagram's own size |
| `diagramma.markdown.clickToOpen` | A click on a drawing shows it large |

## Mistakes

Mistakes and warnings are underlined in the text and listed in the Problems panel, for Markdown blocks too. You don't need to open a preview for
that. Each has a number, such as `DGM102`, that stays the same between versions.

Many have a correction: put the cursor on the underlined text and press Ctrl+. (⌘. on a Mac), or click the light bulb. The menu says what each
one does, such as **Add 'end'**.

## Suggestions and renaming

VS Code's own list of suggestions knows Mermaid in `.mmd` files and `mermaid` blocks: keywords, arrows, shapes, icons, settings with their values, and the
ids of the diagram. VS Code doesn't suggest while you type in Markdown unless you turn that on, so press `Ctrl+Space` there, or set
`"[markdown]": { "editor.quickSuggestions": true }`.

`F2` on an id renames it wherever that diagram uses it, and in no label. A name that would make another diagram of it is refused with the reason.

## Designer

Press the pencil at the top right of a `.mmd` file, or run **Diagramma: Open in the Designer**. You get the code and the drawing side by side, and
in flowchart, sequence, class, state and entity relationship diagrams you can work in the drawing: add boxes, drag from one to another to
connect them, double-click to rename, and change shapes and colours. The rest of your text stays as you wrote it, comments too.

Like the preview, it is light or dark as VS Code is. What you export from it is the diagram without that: light, or in the theme that it names.

It is the same file as in the text editor. Undo, save and source control work as you are used to. What you type in the designer's code is
undone word by word. To go back, use **View: Reopen Editor With…**.

For one block of a Markdown file, pick **Open in the Designer** from the buttons on its drawing, or run the command with the cursor in the block. The
rest of the file stays as it is.

If you want the designer to open every `.mmd` file, put this in your settings:

```json
"workbench.editorAssociations": { "*.mmd": "diagramma.designer" }
```

## Take it away

These commands take the diagram at your cursor, or the one in the designer or the preview when that is in front:

| Command | What you get |
|---|---|
| **Export Diagram as SVG…** | A picture that is sharp at every size |
| **Export Diagram as PNG…** | A picture in one to four times its size |
| **Copy Diagram as SVG** | The same picture, on the clipboard |
| **Copy Diagram Link** | A link to the current diagram in the [live editor](https://x64.se/lib/diagramma/editor/) |
| **Copy Diagram as Terminal Text** | Boxes and lines made of characters, for a terminal or a comment in code |
| **Copy Diagram as C#** | A program that builds the same diagram with Diagramma's [builders](builders.md). Save it and run it: `dotnet run --file diagram.cs`, with the .NET 10 SDK |
| **Open Diagram as C#** | The same program in a new C# editor. The designer's C# view has a button for it |

In the designer, choose **Share → Copy link**. The extension builds the link locally. Anyone with the link can read the entire diagram, including comments.
The setting for embedding source in pictures does not apply to links.

An SVG or PNG that you export or copy as SVG holds the Mermaid text it was drawn from, comments included, and whoever gets it can read that. [The live
editor](editor.md#open-a-file-or-a-picture) and the [command line](command-line.md) open such a picture as its diagram. The designer's export window has a box for it;
for these commands, and for the box at first, there is a setting:

```json
"diagramma.export.includeSource": false
```

**New Diagram from a Template…** starts a new text from one of about a hundred examples, for every type of diagram.

## Good to know

- All [diagram types](diagram-types.md) of Mermaid 13 are drawn. Math in labels and the hand-drawn look are not supported yet.
- The drawing has Mermaid's meaning but is not the same to the pixel. GitHub and others use other versions of Mermaid, so a new type or
  setting may not work there.
- Diagrams are drawn with [strict limits](limits-and-security.md), so files from strangers are safe to open, also in a folder that you don't trust.
- `.mmd` files get simple colours. When another extension has colours for Mermaid, those are used.
- It needs VS Code 1.104 or later on a computer. It does not run in VS Code for the Web.

Something wrong, or missing? [Tell us](https://github.com/trackd/diagramma/issues).
