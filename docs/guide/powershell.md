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

| Command | What it does |
|---|---|
| `Show-Diagram` | draws a diagram in the terminal |
| `Export-Diagram` | writes diagrams to files |
| `Convert-Diagram` | gives you SVG, PNG, text, Mermaid text or C# |
| `Import-Diagram` | reads diagrams from Mermaid and Markdown files |
| `New-Diagram` | makes a diagram of objects, files, processes or .NET types |
| `New-DiagramChart` | makes a chart of numbers |
| `Get-DiagramElement` | lists the boxes and links of a diagram |
| `Edit-Diagram` | outputs a changed copy of a diagram |
| `Test-Diagram` | says what is wrong with a diagram |

`Get-Help New-Diagram -Full` has all parameters and more examples.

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

Without `-As`, kitty, Ghostty, WezTerm and iTerm2 get a picture, and every other terminal gets text. If yours shows sixel images, as
Windows Terminal does, ask for them with `-As Sixel`.

A diagram is one string. For a file, use `Import-Diagram`, or `Get-Content -Raw`.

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

`-Name`, `-To`, `-Value` and the others take the name of a property or a script block. Where the property has the name that the
diagram needs, you can leave the parameter out, as for the groups here:

```powershell
'open', 'open', 'paid' | Group-Object | New-Diagram -Type Pie -Title Orders | Convert-Diagram -To Mermaid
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

Files, processes and .NET types need no parameters at all:

```powershell
Get-Item -Path . | New-Diagram -Depth 1 | Export-Diagram -Path ./folder.svg
Get-ChildItem -Path . -File | New-Diagram -Type Treemap | Export-Diagram -Path ./sizes.svg
[System.IO.FileInfo], [System.IO.FileSystemInfo] | New-Diagram -Member *Name* | Export-Diagram -Path ./types.svg
```

`New-Diagram` takes the first 200 files, processes or types and warns if there are more. `-First` changes the number.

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
    New-DiagramChart -Kind Bars -X Name -Y { $_.Length / 1KB } -Unit KB -Horizontal |
    Export-Diagram -Path ./files.png
```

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

`Edit-Diagram` outputs a new diagram. The old one stays as it is, and so does the file it came from: write it back with
`Export-Diagram`.

## Find mistakes

```powershell
"flowchart LR`nA[Start --> B" | Test-Diagram -Detailed | ForEach-Object { "Line $($_.Line): $($_.Message) ($($_.Code))" }
```

It prints:

```text
Line 2: Unbalanced bracket. (MD102)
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

## Diagrams from strangers

Use a [security profile](limits-and-security.md) when the text comes from outside:

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./safe.svg -Security Strict
'flowchart LR; A --> B' | Export-Diagram -Path ./small.svg -Security @{ Base = 'Strict'; MaxSourceLength = 10000; AllowedTypes = 'Flowchart', 'Sequence' }
```

## More than the commands

The module loads the library too, so a script can also call it directly: see [the library in PowerShell](powershell-library.md).
