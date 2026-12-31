---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/show-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-29-2026
PlatyPS schema version: 2024-05-01
title: Show-Diagram
---

# Show-Diagram

## SYNOPSIS

Draws a diagram in the terminal.

## SYNTAX

### __AllParameterSets

```
Show-Diagram [-InputObject] <psobject> [-As <DiagramTerminalFormat>] [-Charset <CellCharset>]
 [-Theme <Object>] [-Width <int>] [-Scale <int>] [-Size <int>] [-Background <string>]
 [-Config <Object>] [-Option <Object>] [-Security <Object>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Draws a diagram as a picture in a terminal that shows one, and as characters everywhere else. The output is a string, so it can go into a variable or a file.

The terminal is asked once in a session what it shows. It is not asked in tmux and screen, over SSH, in jobs and remote sessions, and in VS Code on Windows. If yours shows sixel pictures and you get characters, say -As Sixel. If characters come out as question marks, set [Console]::OutputEncoding to UTF-8 first.

A chart has no form in characters, so it needs a terminal with pictures.

## EXAMPLES

### Example 1: Draw Mermaid text

```powershell
'flowchart LR; A[Start] --> B{Ready?}' | Show-Diagram
```

Draws two boxes and an arrow.

### Example 2: Draw the diagrams of a Markdown file

```powershell
Import-Diagram -Path ./readme.md | Show-Diagram -As Text
```

Draws every mermaid block of the file, as characters.

### Example 3: Draw a folder

```powershell
Get-Item -Path . | New-Diagram -Depth 1 | Show-Diagram -Charset Ascii
```

Draws what is in this folder, with characters that every terminal has.

## PARAMETERS

### -As

How to draw: Auto, Text, Sixel, Kitty or ITerm2. Auto is the default.

```yaml
Type: Diagramma.PowerShell.DiagramTerminalFormat
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Background

The colour behind the drawing, as CSS writes it: '#1e1e1e' or 'white'. 'transparent' leaves the page out.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Charset

The characters of a text drawing: Unicode has lines and corners, Ascii works everywhere.

```yaml
Type: Diagramma.CellCharset
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Config

Mermaid's configuration for what a diagram does not say itself: a hashtable, such as @{ flowchart = @{ curve = 'linear' } }, or the path of a JSON file, as mmdc takes one. What the text of a diagram says goes before it.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -InputObject

The diagram to draw: what Import-Diagram, New-Diagram or Edit-Diagram gives, Mermaid text, a builder of the library, or a chart. One string is one diagram, so read a file with Import-Diagram or with Get-Content -Raw.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: true
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Option

More of the library's settings, by their names: those of PixelLayoutOptions, ImageOptions, TextLayoutOptions and ChartOptions, such as @{ NodeSpacing = 80; Raster = @{ Scale = 2 } }. An object of one of these classes works too. An unknown name is an error that says which one is near.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Scale

How many times larger to make the pixels of a PNG or a terminal picture, from 1. An SVG and text have no pixels, so nothing changes there.

```yaml
Type: System.Int32
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Security

What a diagram may ask for. Give the name of a profile (Standard, Strict or Stricter), a hashtable of settings over the profile that its key Base names, such as @{ Base = 'Strict'; AllowedHosts = @('contoso.com') }, or a SecurityProfile of the library. Use Strict or Stricter for text from people you do not know. Without this parameter it is Standard.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Size

The longest side that a picture may have, in pixels. A wide diagram is made narrower where its type allows that, and a PNG is enlarged as long as it fits. With -Width or -Scale, those come first.

```yaml
Type: System.Int32
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Theme

The colours, sizes and fonts: a name such as Default, Dark, Forest, Neutral, Redux or Neo, or None for light lines without a page, for a dark terminal. A hashtable changes Mermaid's theme variables over the theme that its key Base names: @{ Base = 'Dark'; primaryColor = '#ffd8a8' }. A DiagramTheme of the library works too. This wins over a theme that the diagram names itself.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Width

The width to fit into: pixels for a picture, columns for text. A diagram that needs more is still drawn whole. Text that Show-Diagram draws fits the window by itself.

```yaml
Type: System.Int32
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### CommonParameters

This cmdlet supports the common parameters: -Debug, -ErrorAction, -ErrorVariable,
-InformationAction, -InformationVariable, -OutBuffer, -OutVariable, -PipelineVariable,
-ProgressAction, -Verbose, -WarningAction, and -WarningVariable. For more information, see
[about_CommonParameters](https://go.microsoft.com/fwlink/?LinkID=113216).

## INPUTS

### System.Management.Automation.PSObject

A diagram, Mermaid text, a builder, a chart, or what Compare-Diagram -AsDiagram gives.

## OUTPUTS

### System.String

The drawing, one string for each diagram.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Convert-Diagram](https://x64.se/Diagramma/cmdlets/convert-diagram/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
- [New-Diagram](https://x64.se/Diagramma/cmdlets/new-diagram/)
