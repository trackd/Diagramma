# Limits and security

A diagram is text, and that text can come from somebody you don't know. This page says how large a diagram may get, what a
diagram can and can't do, and what to set when you draw diagrams from strangers.

Diagramma never runs anything that a diagram says, and it never opens a file or a web address that a diagram names.

## Diagrams from strangers

Set `Security` when the text comes from outside. `SecurityProfile.Strict` is a good start:

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

string source = "flowchart LR\nA[Read me] --> B";
var options = new PixelLayoutOptions { Theme = DiagramTheme.Default, Security = SecurityProfile.Strict };

var renderer = new ImageRenderer();
if (MermaidDiagram.TryArrange(source, out PixelScene? scene, options) && renderer.TryRenderSvg(scene, out string? svg))
    File.WriteAllText("diagram.svg", svg);
```

`TryArrange` gives `false` when the diagram has a mistake or is too large. `TryRenderSvg` and `TryRenderPng` give `false` when the
picture is too large. `RenderSvg` and `RenderPng` throw an exception instead.

For terminal text, set it in the `TextLayoutOptions`:

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

string longText = "flowchart LR\n" + new string('A', 60_000);

if (!MermaidDiagram.TryArrangeText(longText, out TextScene? drawing, new TextLayoutOptions { Security = SecurityProfile.Strict }))
    Console.WriteLine("This diagram can't be drawn.");
```

It prints:

```text
This diagram can't be drawn.
```

## The three profiles

If you set no profile, you get `Standard`.

| Setting | What it limits | `Standard` | `Strict` | `Stricter` |
|---|---|---|---|---|
| `MaxSourceLength` | characters of Mermaid text | no limit | 50,000 | 50,000 |
| `AllowedTypes` | the types of diagram that are drawn | all | all | all |
| `MaxOutputLength` | bytes of an SVG | no limit | 10,000,000 | 2,000,000 |
| `MaxRasterPixels` | pixels of a PNG or terminal image | 16,777,216 | 16,777,216 | 4,194,304 |
| `Deadline` | seconds that a layout may take | no limit | 2 | 1 |
| `Links` | links in an SVG | `Default` | `Default` | `RelativeOnly` |
| `AllowedHosts` | the hosts that links and images may name | all | all | all |
| `KeepUncheckedLinks` | whether your program is given links that an SVG leaves out | yes | no | no |
| `KeepCallbacks` | whether your program is given the functions that a click names | yes | no | no |
| `References` | which icons and images your program is asked for | `Any` | `Checked` | `None` |
| `UseSourceConfig` | whether the diagram may set its own theme and settings | yes | yes | no |
| `Bidi` | hidden characters that change the reading direction | `Default` | `Isolate` | `Strip` |

- **Links:** `Default` keeps `http`, `https`, `mailto` and relative links. `RelativeOnly` keeps relative links alone. An SVG
  never has a `javascript:` link, with or without a profile.
- **Hosts:** see [Links to your own hosts only](#links-to-your-own-hosts-only).
- **References:** `Checked` asks for an icon only by a plain name. It asks for an image only if the address is a web address
  without `..` and without a bare IP address, or a picture written into the diagram itself. `None` never asks.
  With `ImageLabels` on, an SVG names the images of labels, and whoever opens it loads them. The same rules hold there: an image
  that isn't allowed is left out, and under `None` only pictures written into the diagram stay.
- **Reading direction:** such characters can make a text look like something else. `Isolate` keeps their effect inside their own
  label, and `Strip` removes them.
- **Deadline:** a layout that takes longer is stopped, and nothing is drawn. It counts the layout alone, not reading the text
  before it or writing the image after it. A profile with a deadline also gives the search for good lines less work to spend,
  which keeps the time short. To stop the writing too, see [Stop a drawing yourself](#stop-a-drawing-yourself).

A diagram can't change its profile. A profile only takes away: it never raises another limit.

You can change a profile to fit:

```csharp
using Diagramma;

SecurityProfile mine = SecurityProfile.Strict with { MaxSourceLength = 10_000, References = ReferencePolicy.None };
```

PowerShell has no `with`. Call [`With`](powershell-library.md#diagrams-from-strangers) there, with the settings in a hashtable.

### Links to your own hosts only

`AllowedHosts` keeps the links and images of the hosts that you list, and drops all others:

```csharp
using Diagramma;
using Diagramma.Mermaid;

SecurityProfile mine = SecurityProfile.Strict with { AllowedHosts = ["contoso.com", "*.contoso.com"] };

string source = """
    flowchart LR
    A[Ours] --> B[Theirs]
    click A href "https://www.contoso.com/start"
    click B href "https://contoso.com.example.net/start"
    """;
string svg = MermaidDiagram.ToSvg(source, layout: new PixelLayoutOptions { Security = mine });
Console.WriteLine(svg.Contains("href=\"https://www.contoso.com"));
Console.WriteLine(svg.Contains("href=\"https://contoso.com.example.net"));
```

It prints:

```text
True
False
```

- `contoso.com` is that host alone. `*.contoso.com` is every host below it, but not `contoso.com` itself.
- Any port will do. Write an entry without `https://`, a port or a path; another entry is an error.
- Relative links stay, unless `Links` is `None`. So do pictures that are written into the diagram.
- `mailto` links are dropped. Add `mailto:` to the list to keep them.
- A link that hides its host is dropped even when the host is in the list, such as one with a user name (`https://me@contoso.com`).
  So is an IPv6 address, and a name with letters outside a-z: put its `xn--` form in the list and in the link.
- An empty list leaves relative links only.

### Some types of diagram only

`AllowedTypes` lists the types that you want to draw. Any other is refused before it is read:

```csharp
using Diagramma;
using Diagramma.Mermaid;

SecurityProfile mine = SecurityProfile.Strict with { AllowedTypes = [DiagramType.Flowchart, DiagramType.Sequence] };

try {
    MermaidDiagram.Arrange("pie\n\"open\" : 2", new PixelLayoutOptions { Security = mine });
}
catch (MermaidException error) {
    Console.WriteLine($"{error.Code}: {error.ShortMessage}");
}
```

It prints:

```text
LIMIT: The security profile does not allow diagrams of the type PieChart (SecurityProfile.AllowedTypes).
```

`Code` has Mermaid's own word. To choose by it, use `error.Kind`: a web site can answer `MermaidErrorKind.Limit` with 413 and
`MermaidErrorKind.Syntax` with 400.

- All names of a type count: `Flowchart` is `flowchart` and `graph`. A swimlane diagram has a type of its own, `Swimlane`.
- It holds for a diagram inside another one too.
- An empty list refuses every diagram.
- A document that you parsed yourself has been read by then. It is refused when you draw it.

## Stop a drawing yourself

Every call that lays out or draws takes a `CancellationToken` as its last argument. Cancel it, and the call stops where it is,
within about a tenth of a second for the largest diagrams, and throws an `OperationCanceledException`:

```csharp
using Diagramma.Mermaid;

using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try {
    string svg = MermaidDiagram.ToSvg("flowchart LR\nA --> B", cancellationToken: stop.Token);
    Console.WriteLine("drawn");
}
catch (OperationCanceledException) {
    Console.WriteLine("stopped");
}
```

It prints:

```text
drawn
```

In a web server, pass the token of the request, so that nothing is drawn for a visitor who has left. If the call was writing into
your own buffer, throw that away.

## The headers of a web response

An SVG at an address of its own is a document that a visitor can open, so send these with it, as in
[this program for ASP.NET Core](aspnet-core.md#diagrams-from-strangers):

| Header | Value | Why |
|---|---|---|
| `Content-Type` | `image/svg+xml`, or `image/png` | |
| `X-Content-Type-Options` | `nosniff` | the browser takes it for nothing else |
| `Content-Security-Policy` | `default-src 'none'; style-src 'unsafe-inline'; img-src data:` | nothing in it runs or loads. Name the hosts of your images behind `data:` if labels show any |

Draw into a buffer first and send it when it is whole: an SVG that turns out too long throws halfway, and what a response has sent can't be taken back.

## How large a diagram may get

Every diagram has limits, with or without a profile. For pictures, these are settings of `PixelLayoutOptions` that you can raise
or lower:

| Setting | What it counts | Limit |
|---|---|---|
| `MaxNodes` | boxes | 2,000 or 10,000 |
| `MaxEdges` | lines between boxes | 4,000 or 5,000 |
| `MaxDepth` | groups inside groups | 32 or 100 |
| `MaxLabelLength` | characters in one label | 16,384 |
| `MaxStyleEntries` | styles, and classes on one box | 4,096 |

The larger numbers are Mermaid's own, and most types have them. C4, ZenUML and swimlane diagrams have the smaller ones, and so do
some types when a diagram asks for another layout than their usual one. Agent flow, ER and requirement diagrams have the smaller
number of lines. A number that you set yourself counts for every type.

Some types also have limits of their own that you can't raise.

Text in the terminal has fixed limits:

- The Mermaid text has at most 50,000 characters.
- A drawing has at most 240 columns and 512 rows. Diagrams made of boxes and lines may take up to 512 columns and 2,048 rows, and
  sequence and ZenUML diagrams up to 2,048 rows.

For anything larger, make a picture.

A PNG has at most 16,777,216 pixels, which is 4,096 by 4,096. An SVG has no limit of its own unless you set a profile.

When an SVG is longer than the profile allows, `TryRenderSvg` gives `false`, and `RenderSvg` and `WriteSvg` throw an exception.
`WriteSvg` writes into your own buffer as it goes, so the buffer may then hold the first part of the document: throw it away.

A PNG or a terminal image is also refused when it needs too much painting, as with many very wide lines: `TryRenderPng` then gives
`false`, the other calls for such an image throw an exception, and you can still make an SVG.

## When a limit is passed

Nothing is drawn, and a message says which limit it was. Every limit, also that on the length of an SVG or the pixels of a PNG, is a `MermaidException` with the
`Code` `LIMIT`. The [C# API page](csharp-api.md#messages) shows how to read messages.
`IsLimit` tells a limit from a mistake in the diagram:

```csharp
using Diagramma;
using Diagramma.Mermaid;

using MermaidDocument document = MermaidDocument.Parse("flowchart LR\nA --> B --> C --> D");

if (!MermaidDiagram.TryArrange(document, out _, new PixelLayoutOptions { MaxNodes = 3 }))
    foreach (Diagnostic message in document.Diagnostics)
        Console.WriteLine($"{(message.Code.IsLimit() ? "Too large" : "Mistake")}: {message.Message}");
```

It prints:

```text
Too large: At most 3 nodes are drawn (MaxNodes).
```

`MermaidDiagram.Arrange` and `ArrangeText` throw a `MermaidException` instead. Its `Code` is then `LIMIT`.

A few limits only give a warning, and the diagram is still drawn. For example, a line is drawn straight when finding a way round
the boxes takes too long.

**Groups inside groups** also need room on the thread's stack. When there is too little, the diagram is refused, and your program
goes on. A thread that you start with a small stack refuses sooner. To allow more than the usual depth, raise `MaxDepth` and give
the thread a larger stack: `new Thread(work, maxStackSize)`.

**A thread keeps the memory** of the largest diagram it has drawn, for the next one, until it ends. After a flowchart with 1,500 boxes that is
about 6.5 MB for each thread. On a server with many threads, `MaxNodes` keeps it small.

## What a picture gives away

An SVG or PNG has [the Mermaid text inside it](output-formats.md#a-picture-that-holds-its-diagram). The comments and everything else
that isn't drawn travel with it, and whoever gets the picture can read them. Set `IncludeSource = false` in the `PixelLayoutOptions` to
leave the text out. No security profile does that for you. [Diagrams in Markdown](markdown.md) never have it.

`TryReadSource` is safe for files from strangers. The text it finds is a stranger's too, so draw it with a `Security` profile.

## What a diagram can't do by itself

- **Links and clicks:** a click never runs anything. Your program is given the link or the name of the function, and decides.
  Check a link with `TryGetSafeUrl` before you put it in a web page or a terminal. Without a strict profile it can be a
  `javascript:` link.
- **Icons and images:** Diagramma asks your program for them, through `IconResolver` and `ImageResolver`. Without these, the
  diagram is drawn without the icon or image. If your program loads what it is asked for, check the address first: the diagram
  chose it.
- **Fonts:** a sans-serif and a monospace font are built in, with Latin, Greek and Cyrillic letters and common symbols. For other
  letters, give a [font file](csharp-api.md#a-font-of-your-own). A damaged file is refused or draws wrong letters, and can't harm the program.
- **Control characters:** text drawings, terminal images and messages never contain the ones that a diagram brings, so a diagram
  can't send commands to your terminal. `MermaidDocument.Source` is the text as it was written: don't print it to a terminal.
- **The clock:** only Gantt charts read it. Give them a time of your own with `Now` in the options.
