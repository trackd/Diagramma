---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/export-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Export-Diagram
---

# Export-Diagram

## SYNOPSIS

Writes diagrams to files.

## SYNTAX

### Path (Default)

```
Export-Diagram [-Path] <string> -InputObject <psobject> [-Format <DiagramFileFormat>]
 [-PictureFolder <string>] [-Force] [-NoClobber] [-NoSource] [-PassThru] [-Theme <Object>]
 [-Width <int>] [-Scale <int>] [-Size <int>] [-Background <string>] [-Config <Object>]
 [-Option <Object>] [-Security <Object>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

### LiteralPath

```
Export-Diagram -InputObject <psobject> -LiteralPath <string> [-Format <DiagramFileFormat>]
 [-PictureFolder <string>] [-Force] [-NoClobber] [-NoSource] [-PassThru] [-Theme <Object>]
 [-Width <int>] [-Scale <int>] [-Size <int>] [-Background <string>] [-Config <Object>]
 [-Option <Object>] [-Security <Object>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

The file's extension says what to write: .svg, .png, .txt, .mmd or .cs. Without an extension that is known, -Format has to say it.

Give a folder to write a file for each diagram. It gets the name of the diagram, which is the name of its file or its title, and otherwise its type. A number is added where a name comes twice in one run, so no diagram writes over another one. A folder that is not there yet needs a slash at its end, and -Force.

Give a Markdown file, such as out.md, to write a copy of the one that the diagrams are from, with a picture in the place of each of them. The pictures are called out-1.svg, out-2.svg and so on. -Format Png makes PNG pictures, and -PictureFolder says where they go. If one of the diagrams has a mistake, or was changed in the file since it was read, nothing is written. -Confirm asks once for the copy and all its pictures.

A diagram is drawn before its file is opened, so one with a mistake leaves an older file as it is.

An SVG or PNG holds the Mermaid text it was drawn from, with its comments, and Import-Diagram reads it back. Whoever gets the picture can read that text: -NoSource leaves it out. With a hashtable for -Theme, the theme is written into that text too.

## EXAMPLES

### Example 1: Write one picture

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./flow.png -Scale 2
```

Writes a PNG, because the name ends in .png.

### Example 2: Write every diagram of your documents

```powershell
Get-ChildItem -Path . -Filter *.md | Import-Diagram | Export-Diagram -Path ./pictures/ -Force -PassThru
```

Makes the folder pictures, writes an SVG for each mermaid block, and lists the files.

### Example 3: See what would be written

```powershell
Import-Diagram -Path ./readme.md | Export-Diagram -Path . -Format Png -WhatIf
```

Names the files and writes none.

### Example 4: Write a picture without its text

```powershell
'flowchart LR; A --> B' | Export-Diagram -Path ./shared.svg -NoSource
```

Nobody can read the text, or the comments in it, from the picture.

### Example 5: Copy a Markdown file with pictures

```powershell
Import-Diagram -Path ./readme.md | Export-Diagram -Path ./readme-pictures.md -PictureFolder ./images -Force
```

For a place that does not draw Mermaid. The text around the diagrams stays as it is.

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

### -Confirm

Asks before each file.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- cf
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

### -Force

Makes folders that are missing, and writes over files that are read-only.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -Format

What to write: Svg, Png, Text, Mermaid or CSharp. Without it, the extension decides, and a folder gets SVG files. For a copy of a Markdown file, Svg or Png.

```yaml
Type: Diagramma.PowerShell.DiagramFileFormat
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

### -LiteralPath

The file or folder, with every character as it is.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases:
- PSPath
- LP
ParameterSets:
- Name: LiteralPath
  Position: Named
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -NoClobber

Leaves files alone that are there already; each is an error.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -NoSource

Leaves the Mermaid text out of an SVG or PNG, whatever -Option says. Import-Diagram cannot read such a picture. Other files and charts never have it, so nothing changes there.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -PassThru

Outputs the files that were written.

```yaml
Type: System.Management.Automation.SwitchParameter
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

### -Path

The file, or the folder for a file per diagram. A Markdown file is a copy of the one that the diagrams are from.

```yaml
Type: System.String
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Path
  Position: 0
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -PictureFolder

For a copy of a Markdown file, the folder that its pictures go to. Without it they are beside the copy.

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

### -WhatIf

Says what would be written, and writes nothing.

```yaml
Type: System.Management.Automation.SwitchParameter
DefaultValue: ''
SupportsWildcards: false
Aliases:
- wi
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

### System.IO.FileInfo

With -PassThru, each file. Otherwise nothing.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Convert-Diagram](https://x64.se/Diagramma/cmdlets/convert-diagram/)
- [Import-Diagram](https://x64.se/Diagramma/cmdlets/import-diagram/)
