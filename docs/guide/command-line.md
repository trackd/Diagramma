# The command line

`diagramma` draws Mermaid diagrams from a terminal, a script or a build. It takes the options of Mermaid's own command, `mmdc`, and
needs no browser and no Node.js. It is a .NET tool and needs the .NET 10 SDK:

```text
dotnet tool install --global Diagramma.Cli
```

Then draw something, in PowerShell or a shell of Linux or macOS:

```sh
echo 'flowchart LR; Cart --> Paid' | diagramma -
```

```text
┌──────┐      ┌──────┐
│ Cart │─────▶│ Paid │
└──────┘      └──────┘
```

If `diagramma` is not found, open a new terminal window: the first .NET tool on a computer needs that. Without installing it, the SDK runs it
once: `dnx Diagramma.Cli flow.mmd`.

| Command | What it does |
|---|---|
| `diagramma flow.mmd` | draws a diagram in the terminal or to a file |
| `diagramma compare old.mmd new.mmd` | says or draws what changed between two versions |
| `diagramma docs docs/` | keeps the pictures of Markdown files up to date with their diagrams |
| `diagramma projects My.slnx` | draws the projects of a solution and what they refer to |
| `diagramma mcp` | lets an AI assistant check and draw diagrams |

`diagramma --help` and `diagramma docs --help` list the options.

A first word without an ending can be the name of a command, now or in a later version. Draw a file with such a name as `./docs` or with `-i docs`.

## Draw a diagram

With this in the file `flow.mmd`:

```text
flowchart LR
Cart --> Paid
```

```sh
diagramma flow.mmd
```

```text
┌──────┐      ┌──────┐
│ Cart │─────▶│ Paid │
└──────┘      └──────┘
```

In a terminal that shows pictures you get a picture, as in Windows Terminal, kitty, Ghostty, WezTerm and iTerm2: `diagramma` asks the terminal. `-e txt`
always gives text. [I get text and no picture](troubleshooting.md#i-get-text-and-no-picture) says where it doesn't ask. If the characters come out wrong on
Windows, run `chcp 65001` first, or add `--charset ascii`.

The ending of the output file says what to write: `.svg`, `.png` or `.txt`.

```sh
diagramma flow.mmd -o flow.svg
diagramma flow.mmd -o flow.png -s 2 -t dark
diagramma flow.mmd -o - -e svg -b transparent
```

`-` stands for what is piped in or out. PowerShell has no `<`: write `Get-Content -Raw flow.mmd | diagramma -`. A Markdown file gets a picture for each of its diagrams, and a copy of the text that shows
them:

```sh
diagramma readme.md -o out.md -a images
```

An SVG or PNG holds the Mermaid text that it was drawn from. So a picture can be drawn again, or turned back into text:

```sh
diagramma flow.mmd -o flow.png
diagramma flow.png -o dark.svg -t dark
diagramma flow.png -o flow.mmd
```

Everybody who gets the picture can read the text, comments too. Settings from `-c` are part of it. `--no-source` leaves it out.

## Compare two versions

```sh
diagramma compare old.mmd new.mmd
diagramma compare old.mmd new.mmd -o changes.svg
diagramma compare old.mmd new.mmd -e txt
```

The first prints a line for each change, with the place to look at: `new.mmd(2,10): Changed Element Paid by card`. The others draw the newer diagram
with the changes marked and the removed parts still in it. Some types, such as pie charts, can't show what was removed. Then a warning
names it. [What changed between two versions](compare.md) explains the marks.

The exit code is 0 whether something changed or not. For a script, `--exit-code` makes it 1 when something changed:

```text
diagramma compare old.mmd new.mmd --exit-code
```

With git, compare a file with its last commit:

```text
git show HEAD:flow.mmd | diagramma compare - flow.mmd -o changes.svg
```

## Mistakes

A mistake is written in the form that build tools and editors know, with the file, the line and the column:

```text
flow.mmd(2,2): error DGM102: Unbalanced bracket.
```

| Exit code | Meaning |
|---|---|
| 0 | all is well |
| 1 | a diagram has a mistake, a check found something, or `compare --exit-code` found a change |
| 2 | the arguments are wrong, or a file can't be read or written |

A diagram with a mistake writes no file, so an older picture stays as it is.

## Keep the pictures of your documents up to date

GitHub draws a `mermaid` block itself. NuGet, a PDF or a wiki may not. Put a picture right above the block:

````markdown
![Order flow](images/order-flow.svg)

<details><summary>Source</summary>

```mermaid
flowchart LR
Cart --> Paid
```

</details>
````

```sh
diagramma docs readme.md docs
diagramma docs readme.md docs --check
```

The first draws every picture that is missing or old. The second writes nothing and ends with 1 if the first would have something to do, so
a build fails when somebody changes a diagram and forgets its picture.

- A block belongs to the image right above it. Only blank lines and the opening of a `<details>` may stand between them.
- The image is an `.svg` or `.png` in the folder that you named. For a single file that is the current folder if the file is in it, and
  else the file's own folder. Nothing is written anywhere else, and the Markdown is never changed.
- A block without an image is only checked for mistakes.
- A picture that `diagramma docs` didn't make is not replaced, unless you say `--force`.
- If you write something between a picture and its diagram, the picture is no longer drawn. You get a warning, and `--check` fails.
- The pictures are the same every day, and on Windows and Linux with an x64 processor. macOS and ARM are not tested. A PNG
  can be packed differently, but its pixels are the same, and that is what `--check` compares. A Gantt chart has no line for today here.
- The pictures hold their Mermaid text, so a changed comment in a diagram makes its picture old too. `diagramma docs` has no option to leave it out.
- Give `--check` the same options for the look as you gave the first command, such as `-t` and `-b`.

## Draw your projects

```sh
diagramma projects My.slnx -o projects.svg
diagramma projects . --packages --direction LR
diagramma projects My.slnx -o projects.mmd
```

It takes a `.slnx`, a `.sln`, a project or a folder. The folders of the solution become groups. `--packages` adds the NuGet packages with their
versions, and `-o projects.mmd` writes the Mermaid text.

The files are read as they are, without MSBuild. Conditions, properties and imported files are not looked at. A reference that can't
be followed is drawn with a dashed line, and a warning names it.

## For AI assistants

`diagramma mcp` is a server for the Model Context Protocol. An assistant can use it to check the diagrams that it writes, and to see them.
Most assistants take a setting like this one:

```json
{
  "mcpServers": {
    "diagramma": { "command": "diagramma", "args": ["mcp"] }
  }
}
```

| Tool | What it does |
|---|---|
| `check_diagram` | lists the mistakes with their lines |
| `draw_diagram` | gives a PNG or an SVG |
| `diagram_types` | lists the types, with an example of each |

It reads and writes no files and loads nothing from the network. Diagrams are drawn with the `Strict`
[security profile](limits-and-security.md) and get ten seconds.

## Coming from mmdc

Most command lines work as they are, also `diagramma -i flow.mmd`, which writes `flow.mmd.svg`. These things differ:

- **The page has the colour of the theme.** `mmdc` makes it white. `-b white` gives you that.
- **`-s` takes whole numbers from 1 to 8.**
- **`-w` is the width to fit into.** It is not the size of a browser window, and there is no height, so `-H` only gives a warning.
- **There is no PDF.** Print the SVG from a browser.
- **There are no style sheets and icon packs.** `--cssFile` and `--iconPacks` are errors. Use a [theme](themes.md) and its variables.
- **`-p`, the browser's settings, only gives a warning.**
- **A diagram with a mistake gives no picture.** The message has its place.

`-c` takes the same configuration file. What a diagram says itself wins over it, as in `mmdc`.

`--security Strict` is for [diagrams from strangers](limits-and-security.md).
