---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md
Locale: en-US
Module Name: Diagramma
ms.date: 12-29-2026
PlatyPS schema version: 2024-05-01
title: New-Diagram
---

# New-Diagram

## SYNOPSIS

Makes a diagram of objects, files, processes or .NET types.

## SYNTAX

### Auto (Default)

```
New-Diagram [[-Type] <DiagramType>] [-InputObject <psobject>] [-Title <string>]
 [-Direction <DiagramDirection>] [-Setting <Object>] [-Depth <int>] [-First <int>]
 [-Member <string[]>] [-Force] [<CommonParameters>]
```

### Script

```
New-Diagram [[-Type] <DiagramType>] [-Process] <scriptblock> [-InputObject <psobject>]
 [-Begin <scriptblock>] [-End <scriptblock>] [-Title <string>] [-Direction <DiagramDirection>]
 [-Setting <Object>] [-Depth <int>] [-First <int>] [-Member <string[]>] [-Force]
 [<CommonParameters>]
```

### Map

```
New-Diagram [[-Type] <DiagramType>] [-InputObject <psobject>] [-Name <Object>] [-Label <Object>]
 [-From <Object>] [-To <Object>] [-Value <Object>] [-Group <Object>] [-Start <Object>]
 [-Finish <Object>] [-Title <string>] [-Direction <DiagramDirection>] [-Setting <Object>]
 [-Depth <int>] [-First <int>] [-Member <string[]>] [-Force] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

There are three ways. Objects of a known kind need nothing more: files and folders become a tree view, processes a flowchart of which started which, and .NET types a class diagram.

For all other objects, say the type and which properties hold the names, links and values. If you name none, properties that are called Name, Label, From, To, Value, Group, Start and Finish are used. This works for the types that are lists of things; the others say that they need -Process.

With -Process you write to the diagram yourself: $diagram is the builder of the library for that type, and $_ is the object. Without objects from the pipeline, the script block runs once. Variables are shared between -Begin, -Process and -End, and are gone afterwards.

Names are always written so that they stay text, whatever they contain.

Links in the file system are shown but not followed. If objects are left out because of -First, a warning says how many.

## EXAMPLES

### Example 1: Count things in a pie

```powershell
'open', 'open', 'paid' | Group-Object | New-Diagram -Type Pie -Title Orders | Convert-Diagram -To Text
```

Group-Object outputs Name and Count, which are used for the names and values.

### Example 2: Draw what needs what

```powershell
$steps = [pscustomobject] @{ Name = 'Build'; Needs = @() }, [pscustomobject] @{ Name = 'Test'; Needs = 'Build' }, [pscustomobject] @{ Name = 'Publish'; Needs = 'Build', 'Test' }
$steps | New-Diagram -Type Flowchart -To Needs -Direction LeftToRight | Show-Diagram -As Text
```

Each value of Needs is a link.

### Example 3: See where the space of a folder goes

```powershell
Get-Item -Path . | New-Diagram -Type Treemap -Depth 2 | Export-Diagram -Path ./sizes.svg
```

Draws boxes as large as the files are.

### Example 4: Draw .NET types

```powershell
[System.IO.FileInfo], [System.IO.DirectoryInfo], [System.IO.FileSystemInfo] | New-Diagram -Member *Name*, Exists
```

Shows how the types belong together, with some of their members.

### Example 5: Write a sequence yourself

```powershell
New-Diagram -Type Sequence -Process {
    $diagram.Participants('Shop', 'Bank')
    $diagram.Message('Shop', 'Bank', 'Pay 20')
    $diagram.Message('Bank', 'Shop', 'Done')
} | Show-Diagram -As Text
```

$diagram has all methods of the SequenceDiagramBuilder of the library.

## PARAMETERS

### -Begin

A script block that runs before the first object. Without -Type, it has to output the builder to use.

```yaml
Type: System.Management.Automation.ScriptBlock
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Script
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Depth

How many levels of the folders to read. Without it, a single folder is read 3 levels deep, and of several objects only they are shown.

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

### -Direction

Where the diagram flows.

```yaml
Type: Diagramma.Mermaid.Syntax.DiagramDirection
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

### -End

A script block that runs after the last object.

```yaml
Type: System.Management.Automation.ScriptBlock
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Script
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Finish

When a task ends: a date, or a time span for how long it takes. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -First

How many objects to draw at most. Without it, 200 for files, processes and types, and no limit for other objects.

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

### -Force

Shows what is hidden: files and folders that are hidden, and members of .NET types that are not public. It does nothing else.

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

### -From

The element that a link starts at. Without it, that is the object itself, by its name. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Group

The group, section or column to put it in; in a mindmap and a tree view, the name of the element above. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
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

The objects to draw.

```yaml
Type: System.Management.Automation.PSObject
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: Named
  IsRequired: false
  ValueFromPipeline: true
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Label

The text on an element, or on the link if there is one; in a timeline what happened, in a tree view the description. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Member

The members of .NET types to show, by name. Wildcards are allowed.

```yaml
Type: System.String[]
DefaultValue: ''
SupportsWildcards: true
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

### -Name

What an element, slice, task or card is called. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Process

A script block that runs for each object, which is $_. The builder of the type is $diagram. What the script block outputs is not used.

```yaml
Type: System.Management.Automation.ScriptBlock
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Script
  Position: 1
  IsRequired: true
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Setting

Settings of Mermaid to write into the diagram's text, such as @{ Theme = 'Dark' }, or MermaidSettings of the library.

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

### -Start

When a task starts. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Title

The heading. A mindmap and an Ishikawa diagram need it, for what stands in the middle.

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

### -To

The element that a link ends at; several values make several links. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
  Position: Named
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Type

The type of diagram, such as Flowchart, Sequence, Pie or Gantt. Files can also be a Treemap of their sizes.

```yaml
Type: Diagramma.Mermaid.Syntax.DiagramType
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: (All)
  Position: 0
  IsRequired: false
  ValueFromPipeline: false
  ValueFromPipelineByPropertyName: false
  ValueFromRemainingArguments: false
DontShow: false
AcceptedValues: []
HelpMessage: ''
```

### -Value

The size of a slice, bar, box or flow: a number. Give a property's name or a script block in which $_ is the object.

```yaml
Type: System.Object
DefaultValue: ''
SupportsWildcards: false
Aliases: []
ParameterSets:
- Name: Map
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

Any objects.

## OUTPUTS

### Diagramma.PowerShell.Diagram

One diagram of all objects.

## NOTES

PowerShell 7.6 or later.

## RELATED LINKS

- [PowerShell guide](https://github.com/trackd/diagramma/blob/main/docs/guide/powershell.md)
- [New-DiagramChart](New-DiagramChart.md)
- [Show-Diagram](Show-Diagram.md)
- [Edit-Diagram](Edit-Diagram.md)
