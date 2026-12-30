# Troubleshooting

Find the message, or what you see, and what to do about it. A mistake in a diagram comes with its line and column, so look there first.

## See every message

A drawing can have warnings too, which don't stop it. This lists all of them:

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

using var context = new MermaidParserContext();
MermaidDocument document = context.Parse("flowchart LR\nA[\"$$x^2$$\"] --> B");
MermaidDiagram.TryArrange(document, out _);

foreach (Diagnostic message in document.Diagnostics)
    Console.WriteLine($"{message.Severity}: {message.Message}");
```

It prints:

```text
Warning: Math syntax is not rendered; its source is shown as text.
```

In PowerShell, `Test-Diagram -Detailed` lists the messages of a text. On the command line, `diagramma flow.mmd` writes them after the drawing.

## The diagram has a mistake

### `Expected a diagram header such as 'flowchart TD'.`

The text doesn't start with a type of diagram that Mermaid has.

- When the first word is near one that Mermaid has, the message names that:
  `Expected a diagram header such as 'flowchart TD'. Did you mean 'flowchart'?`
- The text is still in its Markdown fence. Leave out the lines with ```` ``` ````. The command line reads a whole Markdown file by itself.
- The text is empty, or a file name was given in place of the text that is in the file.
- In PowerShell, `Get-Content flow.mmd` gives each line as a text of its own. Use `Import-Diagram flow.mmd` or `Get-Content -Raw flow.mmd`.

### `This is drawn as 'flowchart'. Mermaid 13 tells large and small letters apart here, so other Mermaid tools will not draw this diagram.`

A warning. Large and small letters don't matter to Diagramma in the type of a diagram or the name of a theme, so `Flowchart`, `gitgraph` and
`theme: Dark` work. Write them as Mermaid does if the text is for other tools too; `MermaidDiagram.GetFixes` has the correction.

### `Direction must be TD, TB, BT, LR or RL.`

The direction is in capital letters: `flowchart LR`. If the text comes from C#, look at the string too: in `@"flowchart LR\nA --> B"` the `\n`
is not a new line. Leave out the `@`, or use a raw string with `"""`.

### `Unquoted node labels cannot contain brackets.`

Put the text in quotes: `A["Pay (card)"]`.

### `Unbalanced bracket.`

A box was opened and not closed, as in `A[Start --> B`.

### `A keyword cannot be used as an identifier here.`

`end` closes a group, so no box can have that name. Give the box another name and the text you want: `done["end"]`.

### `Expected a slice such as '"label" : value' with a value of zero or more.`

The names of a pie stand in quotes: `"Open": 2`.

### A setting does nothing

Names of settings and themes are in small letters or `camelCase`, as Mermaid writes them. A name that isn't known gives
a warning, such as `Unknown config key "flowchart.rankSpacng"; ignored.` or `Theme "drak" is not available; using default.`, which goes on with the
name that was probably meant and all there are. Names of classes have to be the same as well: `class A Red` doesn't
find `classDef red`, and the warning is `No classDef defines the class "Red". Did you mean "red"? Large and small letters count.` Nothing tells you
of a class that is like none of yours, since the style sheet of your page may define it.

## Something is missing in the picture

### Boxes in place of letters

A PNG, or a picture in the terminal, shows a small empty box for a letter that the built-in font doesn't have, such as Chinese or emoji. Use an SVG,
which is drawn with the fonts of the computer that shows it. For a PNG, give the library a font from your program, with
[`FontResolver`](csharp-api.md).

### The font is not the one I named

A `fontFamily` goes into an SVG as it is, and the browser takes the next font if that one isn't installed on the computer that
shows it. In a PNG it has no effect without a `FontResolver`: the built-in font is used.

### `Math syntax is not rendered; its source is shown as text.`

Math in labels isn't supported yet.

### `HTML in labels is not drawn (for <img>, set imageLabels: true): tags are shown as written.`

Labels are text. For bold and italic, use Markdown inside `` "`…`" ``: ``A["`**Paid**`"]``.

### `Markdown is read only in "`…`" or with markdownAlwaysOn: true.`

`A["**Paid**"]` shows the stars. Write ``A["`**Paid**`"]``.

## The drawing is too wide

A width is a wish: letters are never made smaller, and nothing is cut off. A long row of boxes from left to right stays wide when it has no other way.

- Let it go down in place of right: `flowchart TB`, not `flowchart LR`.
- Ask for a width: `MermaidDiagram.ToSvg(source, width: 600)`. A flowchart then turns by itself if that makes it fit.
- Break long labels sooner, with `WrapWidth` in the [`PixelLayoutOptions`](csharp-api.md).
- On a web page, let the picture shrink: `svg { max-width: 100%; height: auto; }` in the style sheet.

[A picture that should fit a width](diagram-types.md#a-picture-that-should-fit-a-width) says what each type does.

In a terminal, text that is too wide breaks into loose pieces, and the message is `The drawing is 178 columns wide; the width asked for is 60.`, with
your numbers. Make the window wider or the font smaller, or write a picture to a file.

## The terminal

### I get text and no picture

The terminal is asked which pictures it shows, and has a fifth of a second to answer. It isn't asked, and you get text, in these places:

- in tmux and screen, and in VS Code's terminal on Windows, whose answers say nothing about the pictures you would see
- over SSH, except in kitty and Ghostty
- in a job or a remote session of PowerShell, and in a build
- when the output goes to a file or another program

Newer versions of Windows Terminal show pictures; older ones and the plain console window of Windows don't. If you know that yours does, say so:

- PowerShell: `Show-Diagram -As Sixel`, `Kitty` or `ITerm2`.
- The command line: `diagramma flow.mmd -e sixel`, `kitty` or `iterm2`.
- C#: `MermaidDiagram.ToTerminal(source, protocol: ImageProtocol.Sixel)`.

### A lot of random characters, or nothing

The terminal doesn't know the protocol you asked for. Try another one, or ask for text: `-As Text`, `-e txt` or `ToText`. VS Code's terminal
shows pictures only with its setting `terminal.integrated.enableImages`, whose text says what else it needs.

### Question marks or strange letters in place of the lines

The output isn't in UTF-8.

- C#: `Console.OutputEncoding = System.Text.Encoding.UTF8;` before you print.
- PowerShell, when you keep the output of `diagramma` in a variable: `[Console]::OutputEncoding = [System.Text.Encoding]::UTF8` before it.
- Windows' old command prompt: `chcp 65001`.
- Or draw with `+`, `-` and `|`: `CellCharset.Ascii`, `-Charset Ascii` or `--charset ascii`.

## The diagram is refused

These are limits, and not mistakes. [Limits and security](limits-and-security.md) has them all.

| Message | What to do |
|---|---|
| `At most 5,000 links are drawn (MaxEdges).`, or `nodes` and `MaxNodes` | Split the diagram, or raise that setting in `PixelLayoutOptions` |
| `A source drawn as text has at most 50,000 characters; this one has 60,013.` | Make a picture: this limit is only for text |
| `Diagram raster exceeds 16 megapixels, or the security profile's pixel cap.` | Use a smaller `scale`, or an SVG |
| `A source has at most 50,000 characters (SecurityProfile.MaxSourceLength); this one has 60,013.` | Raise it in the profile, if you trust the text |
| `The security profile does not allow diagrams of the type PieChart (SecurityProfile.AllowedTypes).` | Add the type to `AllowedTypes` |
| `The SVG is longer than the security profile allows.` | Raise `MaxOutputLength` |
| `Arranging took longer than the security profile allows; nothing is drawn.` | Raise `Deadline`, or split the diagram |

To change one value of a profile and keep the rest:

```csharp
using Diagramma.Layout;
using Diagramma.Mermaid;

var profile = SecurityProfile.Strict with { MaxSourceLength = 200_000 };
string svg = MermaidDiagram.ToSvg("flowchart LR\nCart --> Paid", layout: new PixelLayoutOptions { Security = profile });
```

In PowerShell: `Export-Diagram -Path flow.svg -Security @{ Base = 'Strict'; MaxSourceLength = 200000 }`.

A type in `AllowedTypes` has the name of the call that starts such a diagram in C#: `PieChart` and not `Pie`, `ClassDiagram` and not `Class`.

## A web page

The console of the browser (F12) says when the page's `Content-Security-Policy` blocks something.

### `Applying inline style violates the following Content Security Policy directive`

The page forbids inline styles. The diagram is drawn with its colours, but one from [Markdown](markdown.md) or [Blazor](blazor.md) no longer shrinks to fit. Put
this into the page's own style sheet:

```css
svg { max-width: 100%; height: auto; }
```

Where shapes lie over each other, as in a Sankey diagram, their colours don't mix. For that you need `style-src 'unsafe-inline'`.

### `Loading the image … violates the following Content Security Policy directive`

For a picture from your own server, the policy needs `img-src 'self'`. For one that is written into the page as `data:`, it needs `img-src data:`. An `<svg>`
that stands in the page needs neither.

### The editor stays empty

`<diagramma-editor>` runs WebAssembly, which a policy has to allow. [The editor](editor.md#content-security-policy) has the line to copy.

### The page shows the SVG as text

The HTML was encoded. In Razor, write `@Html.Raw(svg)`, or use [the Blazor component](blazor.md).

## C#

### `The name 'MermaidDiagram' does not exist in the current context`

The line `using Diagramma.Mermaid;` is missing, or the package is: `dotnet add package Diagramma`. The compiler says the same of a name with
other capital letters, such as `mermaidDiagram`.

### `The scale is a number above 0 and at most 8.`

`scale` makes a PNG larger. For a drawing that fits a number of pixels, use `width`.

### It still doesn't work

Try the diagram in Mermaid's own [live editor](https://mermaid.live). If it is drawn there and not here, please
[tell us](https://github.com/trackd/diagramma/issues), with the text of the diagram and the message.
