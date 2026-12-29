# What the C# writer has no call for

"Copy as C#" writes a program for any diagram, and `CSharpTests` runs the program of every source in the test corpus and compares what
the two diagrams mean. Where the builder has no call, the program says so in a comment: `Raw` then has the Mermaid lines, or, if it can't,
the comment names what the program leaves out.

The corpus is made to have every feature of each type once, so rare ones weigh as much as common ones here. A type's own line has the programs that do
without any such comment. The lines below it have how many programs have each. `CSharpTests.FallbackPage_IsCurrent` checks and writes the table.

Left out on purpose: `classDef` and `class` (`Style` gives the same colours, and C# has variables for a style used twice), callbacks (they run a page's
script), and tags, icons and formulas in labels (a builder's text is never syntax). YAML has no builder because it is written from data as JSON.

| Type | Programs | Comment |
|---|---|---|
| **agentflow** | 11 of 24 | |
| | 4 | MermaidSettings has no place for some settings (agentflow): Raw has them. |
| | 4 | The builders have no call for classDef and class: Raw has them. |
| | 3 | A builder writes a label as text: Raw has those with tags, icons and formulas. |
| | 3 | Edge has no id: Raw has the edges with one. |
| | 2 | Metadata has only texts: Raw has the lists. |
| | 2 | The builders have no call for accTitle and accDescr: Raw has them. |
| | 1 | A link of a step with classes stands in Raw, behind the classes, because it adds one. |
| | 1 | An edge has no place for some of linkStyle: Raw has it, with the numbers that the edges have here. |
| | 1 | Nothing can be called 'connectors' in an agentflow, and Mermaid draws no edge to it. |
| | 1 | The metadata 'payload' has several lines, which the program leaves out. |
| **architecture** | 7 of 7 | |
| **block** | 7 of 9 | |
| | 2 | A builder writes a label as text: Raw has those with tags, icons and formulas. |
| | 2 | MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles. |
| | 2 | The builders have no call for classDef and class: Raw has them. |
| **c4** | 8 of 12 | |
| | 2 | A builder writes a label as text: Raw has those with tags, icons and formulas. |
| | 2 | The builder's styles have only colours: Raw has the other parts. |
| **class** | 10 of 16 | |
| | 4 | ClassRelationKind has not every arrow, such as a dashed line or one with two ends: Raw has those. |
| | 4 | The builders have no call for classDef and class: Raw has them. |
| | 2 | Note needs a class and plain text: Raw has the other notes. |
| | 2 | The builder has no namespaces in others, and a dot in a name stands for that: Raw has them. |
| | 2 | The builder writes some relations from the other end: they mean the same, but the two classes can change places. |
| | 2 | The builders have no call for click with a function: Raw has it. |
| **cynefin** | 5 of 5 | |
| **er** | 10 of 13 | |
| | 3 | The builder has no label for an entity beside its name: Raw has it. |
| | 2 | The builder has no groups of entities: Raw has them. |
| | 2 | The builders have no call for classDef and class: Raw has them. |
| | 2 | This type's builder has no call for style: Raw has it. |
| **eventmodeling** | 6 of 7 | |
| | 1 | The arrow from 05 to 05: a step can only come from an earlier one. |
| | 1 | The builder has no call for entity, note and gwt, which Mermaid does not draw: Raw has them. |
| **flowchart** | 13 of 24 | |
| | 7 | An edge has no place for some of linkStyle: Raw has it, with the numbers that the edges have here. |
| | 6 | The builders have no call for classDef and class: Raw has them. |
| | 3 | Edge has no id: Raw has the edges with one. |
| | 3 | MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles. |
| | 2 | A builder writes a label as text: Raw has those with tags, icons and formulas. |
| | 2 | MermaidSettings has no place for some settings (look): Raw has them. |
| | 2 | Node has only a label and a shape: Raw has what else @{ } says of it. |
| | 2 | The builders have no call for accTitle and accDescr: Raw has them. |
| | 2 | The builders have no call for click with a function: Raw has it. |
| **gantt** | 3 of 13 | |
| | 8 | The builder has no call for some settings, such as tickInterval and todayMarker: Raw has them. |
| | 2 | A task cannot last until another one starts in the builder: the program has the time that is. |
| | 2 | Exclude takes weekends and dates: Raw has days of the week and what is included. |
| | 2 | The builders have no call for click with a function: Raw has it. |
| **git** | 8 of 10 | |
| | 2 | MermaidSettings has no place for some settings (gitGraph): Raw has them. |
| **info** | 0 of 3 | |
| | 3 | There is no builder for this type (info), so the program draws the Mermaid source. |
| **ishikawa** | 5 of 5 | |
| **journey** | 8 of 8 | |
| **json** | 15 of 59 | |
| | 28 | There is no builder for this type (json), so the program draws the Mermaid source. |
| | 11 | The builder has no call for classDef, class and some styles: Raw has them. |
| | 6 | MermaidSettings has no place for some settings (json): Raw has them. |
| | 2 | The builder has no call to open what the settings close: Raw has it. |
| **kanban** | 6 of 8 | |
| | 2 | MermaidSettings has no place for some settings (kanban): Raw has them. |
| **mindmap** | 7 of 9 | |
| | 2 | The classes urgent large of a topic, which only a style sheet of the page gives a look. |
| **packet** | 7 of 7 | |
| **pie** | 8 of 12 | |
| | 2 | MermaidSettings has no place for some settings (pie): Raw has them. |
| | 2 | Slice takes each label once, as plain text: Raw has the others. |
| **quadrant** | 9 of 9 | |
| **radar** | 10 of 10 | |
| **railroad** | 9 of 9 | |
| **requirement** | 4 of 6 | |
| | 2 | MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles. |
| | 2 | The builders have no call for classDef and class: Raw has them. |
| **sankey** | 4 of 7 | |
| | 3 | MermaidSettings has no place for some settings (sankey): Raw has them. |
| **sequence** | 14 of 22 | |
| | 6 | Messages and notes have no line wrapping (wrap:, nowrap:) in the builder: Raw has them. |
| | 3 | MermaidSettings has no place for some settings (sequence): Raw has them. |
| | 2 | A builder writes a label as text: Raw has those with tags, icons and formulas. |
| | 1 | Destroy is for the arrows -x and ->> only: Raw has the others. |
| | 1 | The line wrapping (wrap:, nowrap:) of the name of API. |
| | 1 | The line wrapping (wrap:, nowrap:) of the name of Client. |
| **state** | 9 of 14 | |
| | 4 | The builders have no call for classDef and class: Raw has them. |
| | 3 | State takes one text: Raw has the others. |
| | 2 | A note needs a state and plain text: Raw has the others. |
| | 2 | A transition from a start to an end, or with tags in its text, has no call: Raw has it. |
| **swimlane** | 6 of 6 | |
| **timeline** | 10 of 10 | |
| **treemap** | 6 of 7 | |
| | 1 | Styles of the class child that MermaidStyle has no place for. |
| | 1 | Styles of the class parent that MermaidStyle has no place for. |
| **treeview** | 5 of 5 | |
| **usecase** | 3 of 5 | |
| | 2 | MermaidStyle has only fill, stroke, colour, width, dashes and bold: Raw has the other styles. |
| | 2 | The builders have no call for classDef and class: Raw has them. |
| **venn** | 3 of 8 | |
| | 3 | A set has only fill, stroke, colour and width in the builder, and a union only fill and colour: Raw has the other styles. |
| | 2 | The builder has each set and union once, and gives a set a size above zero: Raw has the others. |
| **wardley** | 3 of 9 | |
| | 2 | A pipeline stands behind its component in the builder, once, and its components have names of their own: Raw has the others. |
| | 2 | Stages takes an end for each stage or none: Raw has others. |
| | 2 | The first of two components A, of which Mermaid draws only the last one. |
| | 2 | The line from Public to Nobody, one of which is no component. |
| **xychart** | 11 of 19 | |
| | 3 | MermaidSettings has no place for some settings (xyChart): Raw has them. |
| | 2 | A value has no label of its own in the builder: Raw has the series from the first one with labels on. |
| | 2 | The labels of the values in the first series. |
| | 1 | MermaidSettings has no place for some settings (themeVariables): Raw has them. |
| **zenuml** | 5 of 5 | |
