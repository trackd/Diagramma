# PowerShell

The module `Diagramma` draws Mermaid diagrams in the terminal and in files, makes them from your data, and checks and changes them.
It needs no browser, no Node.js and no network.

You need PowerShell 7.6 or later. The examples here were run on PowerShell 7.7 on Windows and 7.6 on Linux.

## Get the module

Build it from the source code. You need the .NET 10 SDK; `-Restore` downloads the PowerShell modules that the build uses and you
don't have:

```text
git clone https://github.com/trackd/diagramma
cd diagramma/src/Diagramma.PowerShell
./build.ps1 -Task Build -Restore
Import-Module ./output/Diagramma/Diagramma.psd1
```

In a new window, run the last line again, with the full path.

The module loads `Diagramma.dll` into the session, where your scripts can use it too ([More than the commands](#more-than-the-commands)). A session has one
version of it: to use another version, or another module that has its own, start a new window.

## Draw a diagram

```powershell
'flowchart LR; Cart --> Paid; Paid --> Sent' | Show-Diagram -As Text
```

It prints:

```text
┌──────┐      ┌──────┐      ┌──────┐
│ Cart │─────▶│ Paid │─────▶│ Sent │
└──────┘      └──────┘      └──────┘
```

Without `-As`, a terminal that shows pictures gets a picture, as Windows Terminal, kitty, Ghostty, WezTerm and iTerm2 do, and every other one gets
text. `-As Text` always gives text. In a job, in a remote session and where the output goes to a file or another program, it is text as well.

A diagram is one string. For a file, use `Import-Diagram`, or `Get-Content -Raw`: without `-Raw`, each line would be a diagram of its own.

This writes a picture, and `Invoke-Item ./cart.svg` opens it:

```powershell
'flowchart LR; Cart --> Paid; Paid --> Sent' | Export-Diagram -Path ./cart.svg
```

## The commands

| Command | What it does |
|---|---|
| `Show-Diagram` | draws a diagram in the terminal |
| `Export-Diagram` | writes diagrams to files |
| `Convert-Diagram` | gives you SVG, PNG, text, Mermaid text or C# |
| `Import-Diagram` | reads diagrams from Mermaid and Markdown files, and from pictures |
| `New-Diagram` | makes a diagram of objects, types, files or processes |
| `New-DiagramChart` | makes a chart of numbers |
| `Get-DiagramElement` | lists the boxes and links of a diagram |
| `Edit-Diagram` | outputs a changed copy of a diagram |
| `Test-Diagram` | says what is wrong with a diagram |
| `Compare-Diagram` | says or draws what changed between two versions |
| `Update-DiagramPicture` | keeps the pictures of Markdown files up to date |
| `Start-DiagramServer` | lets an AI assistant check and draw diagrams |

`Get-Help New-Diagram -Full` has all parameters and more examples.

## Write files

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./flow.svg
'flowchart LR; A --> B' | Export-Diagram -Path ./flow.png -Scale 2
```

The end of the name says what is written. This makes a picture of each `mermaid` block in your Markdown files:

```powershell
Get-ChildItem -Path . -Filter *.md | Import-Diagram | Export-Diagram -Path ./pictures/ -Force
```

`-Force` makes the folder. Try it with `-WhatIf` first: that names the files and writes none.

For a place that doesn't draw Mermaid, this writes a copy of a Markdown file with pictures in place of its diagrams:

```powershell
Import-Diagram -Path ./readme.md | Export-Diagram -Path ./readme-pictures.md
```

## Keep the pictures of your documents up to date

Or keep both, the picture and its diagram. Put an image right above a `mermaid` block, and `Update-DiagramPicture` draws the file that it names:

```powershell
Set-Content -Path ./page.md -Value @'
![Order flow](images/order-flow.svg)

~~~mermaid
flowchart LR
    Cart --> Paid
~~~
'@
Update-DiagramPicture -Path ./page.md | ForEach-Object { "$($_.Status), line $($_.Line)" }
```

It prints:

```text
Written, line 1
```

Give it a folder for all the Markdown files in it. With `-Check` it writes nothing and outputs the pictures that are missing or old, so a build can fail
if there are any. It has the same rules as [`diagramma docs`](command-line.md#keep-the-pictures-of-your-documents-up-to-date), and each
accepts the pictures of the other.

## Open a picture again

An SVG or PNG holds the [Mermaid text it was drawn from](output-formats.md#a-picture-that-holds-its-diagram), so you can change it without the first file:

```powershell
'flowchart LR; A[Cart] --> B[Paid]' | Export-Diagram -Path ./shop.png
Import-Diagram -Path ./shop.png | Edit-Diagram -Element B -Label 'Sent' | Convert-Diagram -To Mermaid
```

It prints:

```text
flowchart LR; A[Cart] --> B["Sent"]
```

The comments in the text travel with the picture too. `-NoSource` leaves the text out, for a picture that you give away:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./shared.svg -NoSource
```

`Convert-Diagram` puts the text in as well; there it is `-Option @{ IncludeSource = $false }`.

## See what an object looks like

Pipe any objects to `New-Diagram`. You get a class for each kind of object, with its properties, their types and what they hold:

```powershell
$order = [pscustomobject] @{
    Id       = 7
    Customer = [pscustomobject] @{ Name = 'Ann'; City = 'Oslo' }
    Lines    = [pscustomobject] @{ Text = 'pen'; Price = 1.5 }, [pscustomobject] @{ Text = 'ink'; Price = 3.5; Note = 'blue' }
}
$order | New-Diagram | Show-Diagram -As Text
```

It prints:

```text
       ┌──────────────────────┐
       │        Object        │
       ├──────────────────────┤
       │ +Id : int            │
       │ +Customer : Customer │
       │ +Lines : Lines[]     │
       ├──────────────────────┤
       │                      │
       └─────────┬─┬──────────┘
                 │ │
                 │ │
         ┌───────┘ └─────────┐ *
         ▼                   ▼
┌────────┴───────┐  ┌────────┴────────┐
│    Customer    │  │      Lines      │
├────────────────┤  ├─────────────────┤
│ +Name : string │  │ +Text : string  │
│ +City : string │  │ +Price : double │
├────────────────┤  │ +Note : string? │
│                │  ├─────────────────┤
└────────────────┘  │                 │
                    └─────────────────┘

─► association
```

`Note` has a `?` since only one of the lines has it. The same works for hashtables, for what `ConvertFrom-Json` and `Import-Csv` give
you, for objects from `Import-Clixml` or another computer, and for the output of a command, such as `Get-Service | New-Diagram`. Of
.NET objects you see the properties that PowerShell shows. `-Member *` shows all.

To see the values, ask for a tree:

```powershell
'{ "shop": "Main street", "orders": [ { "id": 1, "paid": true }, { "id": 2 } ] }' |
    ConvertFrom-Json |
    New-Diagram -Type TreeView |
    Show-Diagram -As Text
```

It prints:

```text
shop: Main street
orders
├── id: 1
│   └── paid: True
└── id: 2
```

`-Type Mindmap` and `-Type Json` show the values too. For these the properties are read, which runs the code of a script property.
Methods are never called.

## Draw classes

A type leads to the types that it holds and those it is based on:

```powershell
class Being { [int] $Id }
class Pet : Being { [string] $Name; [Owner] $Owner }
class Owner { [string] $Name; [Pet[]] $Pets }
[Owner] | New-Diagram | Convert-Diagram -To Mermaid
```

It prints:

```text
classDiagram
direction TB
class Owner {
  +Name : string
  +Pets : Pet[]
}
class Pet {
  +Name : string
  +Owner : Owner
}
class Being {
  +Id : int
}
Pet --> Owner
Owner --> "#42;" Pet
Being <|-- Pet
```

An object of such a class gives the same diagram. `-Type EntityDiagram` makes an entity relationship diagram of it. `hidden` members are shown
with `-Force`.

Types of .NET are drawn if you name them, as in `[System.IO.FileInfo] | New-Diagram`, or with `-Depth 1`, which goes one step from your
types, into .NET too. `-Depth 0` draws only what you name.

## Make a diagram of your data

```powershell
$steps = @(
    [pscustomobject] @{ Name = 'Build'; Needs = @() }
    [pscustomobject] @{ Name = 'Test'; Needs = 'Build' }
    [pscustomobject] @{ Name = 'Publish'; Needs = 'Build', 'Test' }
)
$steps | New-Diagram -Type Flowchart -To Needs -Direction LeftToRight | Convert-Diagram -To Mermaid
```

It prints:

```text
flowchart LR
Build
Test
Publish
Test --> Build
Publish --> Build
Publish --> Test
```

`-Name`, `-To`, `-Value` and the others take the name of a property, a script block, or a calculated property as
`Select-Object` does. Where the property has the name that the diagram needs, you can leave the parameter out, as for the groups here:

```powershell
'open', 'open', 'paid' | Group-Object | New-Diagram -Type PieChart -Title Orders | Convert-Diagram -To Mermaid
```

It prints:

```text
---
title: "Orders"
---
pie
"open" : 2
"paid" : 1
```

Services, modules and objects with an `Id` and a `ParentId` say themselves where the lines go. `-Verbose` tells you what was used:

```powershell
$staff = @(
    [pscustomobject] @{ Id = 1; Name = 'Ann' }
    [pscustomobject] @{ Id = 2; Name = 'Bo'; ParentId = 1 }
    [pscustomobject] @{ Id = 3; Name = 'Cy'; ParentId = 1 }
)
$staff | New-Diagram -Type Flowchart | Show-Diagram -As Text
```

It prints:

```text
    ┌─────┐
    │ Ann │
    └─────┘
      │ │
      │ │
   ┌──┘ └──┐
   ▼       ▼
┌────┐  ┌────┐
│ Bo │  │ Cy │
└────┘  └────┘
```

Files and processes need no parameters at all:

```powershell
Get-Item -Path . | New-Diagram -Depth 1 | Export-Diagram -Path ./folder.svg
Get-ChildItem -Path . -File | New-Diagram -Type Treemap | Export-Diagram -Path ./sizes.svg
Get-Process -Id $PID | New-Diagram | Export-Diagram -Path ./processes.svg
```

`New-Diagram` takes the first 200 files, processes or classes and warns if there are more. `-First` changes the number.

A solution or a project file becomes a diagram of the projects and what they refer to. `-Package` adds the NuGet packages:

```text
Get-Item ./My.slnx | New-Diagram | Export-Diagram -Path ./projects.svg
Get-Item . | New-Diagram -Type Flowchart -Package | Show-Diagram
```

The second takes all projects in the folder. [What is read](command-line.md#draw-your-projects) is the same as on the command line.

To write the diagram yourself, use `-Process`. `$diagram` is the library's [builder](builders.md) for that type, and `$_` is the object
from the pipeline:

```powershell
New-Diagram -Type Sequence -Process {
    $diagram.Participants('Shop', 'Bank')
    $diagram.Message('Shop', 'Bank', 'Pay 20')
} | Convert-Diagram -To Mermaid
```

It prints:

```text
sequenceDiagram
participant Shop
participant Bank
Shop->>Bank: Pay 20
```

Names from your data can hold any characters. They stay names and never become Mermaid code.

## Draw a chart

```powershell
Get-ChildItem -Path . -File |
    New-DiagramChart -Kind Bar -X Name -Y { $_.Length / 1KB } -Unit KB -Horizontal |
    Export-Diagram -Path ./files.png
```

Without `-Y`, the first property that is a number is drawn, and for processes the memory that they use.

A chart is a picture, SVG or PNG, and has no text form. [Charts](charts.md) shows what the library can do beyond this.

## Change a diagram

```powershell
'flowchart LR; A[Start] --> B' |
    Edit-Diagram -Add 'Send the bill' -Id bill |
    Edit-Diagram -Connect B -To bill -Label paid |
    Convert-Diagram -To Mermaid
```

It prints:

```text
flowchart LR; A[Start] --> B
bill["Send the bill"]
B -->|"paid"| bill
```

In types without links, such as a pie or a timeline, `-Behind` says where the new one goes, and `-Move Up` or `-Move Down` moves one:
`Edit-Diagram -Add 'Late' -Behind 'Paid'`. An element is found by its id, or by its text.

`-Value` changes numbers, dates and durations. `Get-DiagramElement` shows their names in `Values`:

```powershell
"pie`n'Paid' : 3`n'Open' : 1" | Edit-Diagram -Element Open -Value @{ Value = 2 } | Convert-Diagram -To Mermaid
```

It prints:

```text
pie
'Paid' : 3
'Open' : 2
```

`Edit-Diagram` outputs a new diagram. The old one stays as it is, and so does the file it came from: write it back with
`Export-Diagram`.

## See what changed

```powershell
$old = 'flowchart LR; A[Cart] --> B[Paid]; B --> C[Gone]'
$new = 'flowchart LR; A[Cart] --> B[Paid by card]; B --> D[Sent]'
Compare-Diagram $old $new | ForEach-Object { "$_" }
Compare-Diagram $old $new -AsDiagram | Show-Diagram -As Text
```

It prints:

```text
Changed Element Paid by card
Removed Element Gone
Removed Link Paid --> Gone
Added Element Sent
Added Link Paid by card --> Sent
                                           ┌────────┐
              ┌────────────────┐       ┌──▶│ + Sent │
┌──────┐      │ ~ Paid by card │─── + ─┘   └────────┘
│ Cart │─────▶│   was: Paid    │
└──────┘      │                │──┐
              └────────────────┘  │        ┌────────┐
                                  └─ − ───▶│ − Gone │
                                           └────────┘
```

Each change is an object with a `Kind`, a `Part`, a `Name` and its place. With `-AsDiagram` you get both versions in one object, which `Show-Diagram`,
`Export-Diagram` and `Convert-Diagram` draw. For files, write `Compare-Diagram (Get-Item ./old.mmd) (Get-Item ./new.mmd)`.
[What changed between two versions](compare.md) explains the marks.

## Find mistakes

```powershell
"flowchart LR`nA[Start --> B" | Test-Diagram -Detailed | ForEach-Object { "Line $($_.Line): $($_.Message) ($($_.Code))" }
```

It prints:

```text
Line 2: Unbalanced bracket. (DGM102)
```

Without `-Detailed` it answers `True` or `False`. For a file, the line is the line in that file.

## Themes and options

`-Theme` takes a [theme's](themes.md) name, or a hashtable with Mermaid's own names for the colours:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./dark.svg -Theme Dark
'flowchart LR; A --> B' | Export-Diagram -Path ./orange.svg -Theme @{ Base = 'Base'; primaryColor = '#ffd8a8' }
```

`-Option` takes the library's layout options in the same way:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./wide.svg -Option @{ RankSpacing = 90 }
```

A wrong name is an error that says which names there are.

`-Config` takes Mermaid's own configuration, as a hashtable or as the JSON file that `mmdc` reads. What a diagram says itself wins over it:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./far.svg -Config @{ flowchart = @{ nodeSpacing = 90; curve = 'linear' } }
```

## Diagrams from strangers

Use a [security profile](limits-and-security.md) when the text comes from outside:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./safe.svg -Security Strict
'flowchart LR; A --> B' | Export-Diagram -Path ./small.svg -Security @{ Base = 'Strict'; MaxSourceLength = 10000; AllowedTypes = 'Flowchart', 'Sequence' }
```

## For AI assistants

`Start-DiagramServer` is a server for the Model Context Protocol, the same as [`diagramma mcp`](command-line.md#for-ai-assistants). An assistant that has it can check the
diagrams that it writes, and see them. Most assistants take a setting like this one:

```json
{
  "mcpServers": {
    "diagramma": { "command": "pwsh", "args": ["-NoProfile", "-NonInteractive", "-Command", "Start-DiagramServer"] }
  }
}
```

It needs the module where PowerShell finds it. For one that you built, write `Import-Module <full path>/Diagramma.psd1; Start-DiagramServer` as the last
argument. `-NoProfile` matters: a profile that prints something would disturb the talk.

Something doesn't work? See [Troubleshooting](troubleshooting.md).

## More than the commands

The module loads the library too, so a script can also call it directly: see [the library in PowerShell](powershell-library.md).
