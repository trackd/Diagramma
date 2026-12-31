---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/update-diagrampicture/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: Update-DiagramPicture
---

# Update-DiagramPicture

## SYNOPSIS

Keeps the pictures in Markdown files up to date with their diagrams.

## SYNTAX

### Path (Default)

```
Update-DiagramPicture [-Path] <string[]> [-Check] [-Force] [-Theme <Object>] [-Width <int>]
 [-Scale <int>] [-Size <int>] [-Background <string>] [-Config <Object>] [-Option <Object>]
 [-Security <Object>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

### LiteralPath

```
Update-DiagramPicture -LiteralPath <string[]> [-Check] [-Force] [-Theme <Object>] [-Width <int>]
 [-Scale <int>] [-Size <int>] [-Background <string>] [-Config <Object>] [-Option <Object>]
 [-Security <Object>] [-WhatIf] [-Confirm] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

For places that do not draw Mermaid. Put the image right above the mermaid block, and this command draws the SVG or PNG that the image names. Between the two there may be blank lines and tags such as <details>, and nothing else. A block without an image above it is only checked.

It outputs an object for each picture that it wrote. With -Check it writes nothing, and outputs one for each picture that is missing, older than its diagram, or no longer above it. So a build can fail when there is any output.

A picture that something else made is an error, and -Force replaces it. A picture has to be in the folder of its page, in the folder that you named, or, for a page below the current folder, there. A mistake in a diagram is an error with its line. The command line's diagramma docs makes the same pictures.

## EXAMPLES

### Example 1: Draw the pictures of a file

```powershell
Set-Content -Path ./page.md -Value @'
![From A to B](images/flow.svg)
~~~mermaid
flowchart LR
    A --> B
~~~
'@
Update-DiagramPicture -Path ./page.md
```

Writes images/flow.svg. Run it again and it writes nothing.

### Example 2: Look at a folder without writing

```powershell
Update-DiagramPicture -Path . -WhatIf
```

Names the pictures that it would write.

### Example 3: Check in a build

```powershell
if (Update-DiagramPicture -Path . -Check) {
    throw 'Pictures are out of date. Run Update-DiagramPicture.'
}
```

With $ErrorActionPreference set to Stop, a mistake in a diagram ends the build too.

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

### -Check

Writes nothing, and outputs the pictures that are missing or out of date.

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

Replaces pictures that something else made.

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

### -LiteralPath

The files or folders, with every character as it is.

```yaml
Type: System.String[]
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
  ValueFromPipelineByPropertyName: true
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

### -Path

The Markdown files, or folders of them. Wildcards are allowed. In a folder, bin, obj, node_modules and those that begin with a dot are left out.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
Aliases: []
ParameterSets:
- Name: Path
  Position: 0
  IsRequired: true
  ValueFromPipeline: true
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

### System.String

A path, or a file or folder from Get-Item or Get-ChildItem.

## OUTPUTS

### Diagramma.PowerShell.DiagramPicture

A picture that was written, or with -Check, one that has to be.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [Export-Diagram](https://x64.se/Diagramma/cmdlets/export-diagram/)
- [Test-Diagram](https://x64.se/Diagramma/cmdlets/test-diagram/)
