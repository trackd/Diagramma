---
document type: cmdlet
external help file: Diagramma.PowerShell.dll-Help.xml
HelpUri: https://x64.se/Diagramma/cmdlets/new-diagram/
Locale: en-US
Module Name: Diagramma
ms.date: 12-30-2026
PlatyPS schema version: 2024-05-01
title: New-Diagram
---

# New-Diagram

## SYNOPSIS

Makes a diagram of objects, types, files or processes.

## SYNTAX

### Auto (Default)

```
New-Diagram [[-Type] <DiagramType>] [-InputObject <psobject>] [-Title <string>]
 [-Direction <DiagramDirection>] [-Setting <Object>] [-Depth <int>] [-First <int>]
 [-Member <string[]>] [-Package] [-Force] [<CommonParameters>]
```

### Script

```
New-Diagram [[-Type] <DiagramType>] [-Process] <scriptblock> [-InputObject <psobject>]
 [-Begin <scriptblock>] [-End <scriptblock>] [-Title <string>] [-Direction <DiagramDirection>]
 [-Setting <Object>] [-Depth <int>] [-First <int>] [-Member <string[]>] [-Package] [-Force]
 [<CommonParameters>]
```

### Map

```
New-Diagram [[-Type] <DiagramType>] [-InputObject <psobject>] [-Name <Object>] [-Label <Object>]
 [-From <Object>] [-To <Object>] [-Value <Object>] [-Group <Object>] [-Start <Object>]
 [-Finish <Object>] [-Title <string>] [-Direction <DiagramDirection>] [-Setting <Object>]
 [-Depth <int>] [-First <int>] [-Member <string[]>] [-Package] [-Force] [<CommonParameters>]
```

## ALIASES

This cmdlet has no aliases.

## DESCRIPTION

Without parameters, objects and types become a class diagram of their properties, with lines to what those hold. Files and folders become a tree view, and processes a flowchart of which started which.

A solution or a project file becomes a flowchart of the projects and what they refer to, and with -Package their NuGet packages. With -Type Flowchart, a folder gives the projects that are in it. The files are read without MSBuild, so conditions and properties are not looked at.

With -Type EntityDiagram, objects and types become an entity relationship diagram. With -Type TreeView, Mindmap or Json you see the values of the objects.

For a class diagram, an object of your own class is drawn like the class. One of .NET shows the properties that PowerShell shows of it, and -Member * shows all. Objects made in PowerShell, hashtables, imported JSON and CSV, and objects from Import-Clixml or another computer show the types of their values: a ? marks what some of them do not have.

To show values, their properties are read. That runs the code behind a property, also a script property. Methods are never called. A class diagram reads only what the type does not say. In a tree, (circle) marks an object that holds itself, (deeper) what is below -Depth, and (error) a property that could not be read; -Verbose says why.

The other types draw a row for each object. Say which properties hold the names, links and values, or use properties that are called Name, Label, From, To, Value, Group, Start and Finish. If objects say themselves what they belong to, a flowchart has these lines without a parameter: ServicesDependedOn, RequiredModules, and ParentId or ParentProcessId where another object has that Id. -Verbose says which was used. Types that are no list of things say that they need -Process.

With -Process you write to the diagram yourself: $diagram is the builder of the library for that type, and $_ is the object. Without objects from the pipeline, the script block runs once. Variables are shared between -Begin, -Process and -End, and are gone afterwards.

Names are always written so that they stay text, whatever they contain.

Links in the file system are shown but not followed. If objects are left out because of -First, a warning says how many.

## EXAMPLES

### Example 1: Count things in a pie

```powershell
'open', 'open', 'paid' | Group-Object | New-Diagram -Type PieChart -Title Orders | Convert-Diagram -To Text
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

### Example 4: See what a command outputs

```powershell
Get-Service | New-Diagram -Member * | Show-Diagram -As Text
```

Draws one class for all services, with all properties and their types.

### Example 5: See what is in a JSON file

```powershell
'{ "shop": "Main street", "orders": [ { "id": 1, "paid": true }, { "id": 2 } ] }' | ConvertFrom-Json | New-Diagram -Type TreeView | Show-Diagram -As Text
```

Leave -Type out to see the types of the properties in place of the values.

### Example 6: Draw your classes

```powershell
class Owner { [string] $Name; [Pet[]] $Pets }
class Pet { [string] $Name; [Owner] $Owner }
[Owner] | New-Diagram -Type EntityDiagram | Show-Diagram -As Text
```

Owner leads to Pet, so both are drawn, with a line between them.

### Example 7: Draw .NET types

```powershell
[System.IO.FileInfo], [System.IO.DirectoryInfo], [System.IO.FileSystemInfo] | New-Diagram -Member *Name*, Exists
```

Shows how the types belong together, with some of their members.

### Example 8: Write a sequence yourself

```powershell
New-Diagram -Type Sequence -Process {
    $diagram.Participants('Shop', 'Bank')
    $diagram.Message('Shop', 'Bank', 'Pay 20')
    $diagram.Message('Bank', 'Shop', 'Done')
} | Show-Diagram -As Text
```

$diagram has all methods of the SequenceDiagramBuilder of the library.

### Example 9: Draw the projects of a solution

```powershell
Get-ChildItem -Path . -Filter *.slnx | New-Diagram -Package -Direction LeftToRight | Export-Diagram -Path ./projects.svg
```

Use *.sln or *.csproj in the same way.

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

How many levels to go down. In folders it is 3 without this parameter, and 0 for several files. In the values of a tree or JSON it is 5. Types lead to the types that they hold, are based on or implement: without -Depth to all but those of .NET, with it as many steps as you say, those of .NET too, and with 0 only the types themselves are drawn.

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
Type: Diagramma.Mermaid.DiagramDirection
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

When a task ends: a date, or a time span for how long it takes. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

How many objects to draw at most. Without it, 200 files, processes, classes or objects with their values, and no limit for rows.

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

The element that a link starts at. Without it, that is the object itself, by its name. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

The group, section or column to put it in; in a mindmap and a tree view, the name of the element above. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

The text on an element, or on the link if there is one; in a timeline what happened, in a tree view the description. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

The members or properties to show, by name. Wildcards are allowed, and * shows all.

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

What an element, slice, task or card is called. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

### -Package

For a solution or projects: shows the NuGet packages too, with their versions.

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

When a task starts. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

The element that a link ends at; several values make several links. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

The type of diagram, such as Flowchart, Sequence, PieChart or Gantt. Files can also be a Treemap of their sizes. Without it, the objects decide.

```yaml
Type: Diagramma.Mermaid.DiagramType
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

The size of a slice, bar, box or flow: a number. Give a property's name, a script block in which $_ is the object, or a calculated property as Select-Object takes it: @{ Name = 'KB'; Expression = { $_.Length / 1KB } }.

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

- [PowerShell guide](https://x64.se/lib/diagramma/powershell/)
- [New-DiagramChart](https://x64.se/Diagramma/cmdlets/new-diagramchart/)
- [Show-Diagram](https://x64.se/Diagramma/cmdlets/show-diagram/)
- [Edit-Diagram](https://x64.se/Diagramma/cmdlets/edit-diagram/)
