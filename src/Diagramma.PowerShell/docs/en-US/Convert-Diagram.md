---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/convert-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Convert-Diagram
---

# Convert-Diagram

## SYNOPSIS

Turns a diagram into SVG, PNG, text, a terminal picture, Mermaid text or C#.

## SYNTAX

### __AllParameterSets

```
Convert-Diagram [-To] <DiagramFormat> -InputObject <psobject> [-Charset <CellCharset>]
 [-Theme <Object>] [-Width <int>] [-Scale <int>] [-Size <int>] [-Background <string>]
 [-Config <Object>] [-Option <Object>] [-Security <Object>] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Gives the result as an object: a byte array for PNG and a string for everything else. Use Export-Diagram to write files.

An SVG or PNG holds the Mermaid text it was drawn from, with its comments. -Option @{ IncludeSource = $false } leaves it out.

A diagram with a mistake is an error with the code of the mistake as its id, and the next diagram goes on.

## EXAMPLES

### Example 1: Make an SVG

```powershell
$svg = "pie`n'Paid' : 3`n'Open' : 1" | Convert-Diagram -To Svg -Theme Dark
```

Puts the SVG document of a pie into a variable, in dark colours.

### Example 2: Get the bytes of a PNG

```powershell
$bytes = 'flowchart LR; A --> B' | Convert-Diagram -To Png -Scale 2
$bytes.Length
```

The picture is one byte array, with twice as many pixels each way.

### Example 3: Change colours and spacing

```powershell
'flowchart LR; A --> B' | Convert-Diagram -To Svg -Theme @{ Base = 'Forest'; lineColor = '#c92a2a' } -Option @{ RankSpacing = 90 }
```

Takes Mermaid's forest theme with red lines, and more room between the boxes.

### Example 4: See the C# for a diagram

```powershell
'flowchart LR; A --> B' | Convert-Diagram -To CSharp
```

Outputs a program that builds the same diagram with the library.

## PARAMETERS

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
  Position: Named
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

### -To

What to make: Svg, Png, Text, Sixel, Kitty, ITerm2, Mermaid, or CSharp for a C# program that builds the diagram.

```yaml
Type: Diagramma.PowerShell.DiagramFormat
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: true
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

A string for each diagram.

### System.Byte[]

For PNG, one byte array for each diagram.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
- [Show-Diagram](https://x64.se/Diagramma/cmdlets/show-diagram/)
