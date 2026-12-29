# Changes before the first preview

Every change up to the first package, kept as it was written. Nobody outside had these builds, so the [changelog](../../../CHANGELOG.md) starts at
the preview itself.

## Unreleased: 1.0.0-preview.1

The first preview. Mermaid 13.0.0 is the only reference: the goal is the same
meaning as Mermaid (elements, text, relationships, grouping, order, values,
styling and which sources are valid), not pixel-identical output.
[docs/internal/support-matrix.md](../support-matrix.md) gives the status of each
diagram type feature by feature.

### Added

- Cynefin: a transition's arrow starts and ends beside the text and items of its two domains, no longer in a gap between them.
- Mindmap: with three branches alike, and wherever two ways to split the branches are equally even, each branch is on the side Mermaid 13 puts it.
- Treemap in terminal text: outlined boxes with the name and value inside, as Mermaid 13 draws them, in place of filled ones that ran together without
  colour. An item whose box is too small is numbered and listed below with the sections it is in. A treemap of values past 1e150 keeps its proportions.
- `c4-beta`: on a page too narrow for the drawing the gaps close up, and a sideways drawing turns down under 640 px, as in Mermaid 13, before any text wraps.
- Block: an arrowhead stands clear of its line's last turn and of a second arrowhead: the gutter it lies in is widened for it. In Mermaid's 8 px the head lay
  on the line, and the two heads of `a <--> b` pointed the same way. So does the head of a labelled line, unless the wider gutter would send that
  line another way.
- Block: a link of a slanted block or a trapezoid to itself goes round a corner of the block, as at every other shape; it was drawn across the block.
- Sequence: a message label is centred on its line as Mermaid 13 measures it, up to 3 px nearer the sender, and wraps to that line, as
  the captions of fragments do; a note beside a wide participant is as wide as the participant.
- Styles: a `font-size` in `em`, `ex`, `ch` or `%` that comes to 1,000 px or more is reported, as one in pixels is.
- C4: a long label between elements of two boundaries no longer pushes the boundaries apart, as in Mermaid 13; it stands where there is room.
- A blank line made with written breaks (`one\n\ntwo`, or a label that starts with `\n`) stays in flowcharts, swimlanes, agentflow and sankey, as one made with
  `<br>` does, and goes in kanban, mindmap, requirement and architecture, whose labels are markdown, as in Mermaid 13.
- Sequence: a message from a participant to itself with a head at each end starts 3 px further out in the redux themes, and a title wider than the drawing
  widens the page to its own ends, as in Mermaid 13.
- Block: a composite with nothing in it is its title's band, in a composite's colours, and without a title nothing, as in Mermaid 13. An arrow written again with
  another shape takes that shape, and a later mention no longer changes how many columns a block spans. A link of a block to itself without a name behind one
  with a name is drawn; it stopped the drawing with an error. A slanted block, a hexagon or a flag in a very tall row stays in its cell, and its sides don't cross.
- Terminal text: Mermaid 13's setting `ascii.padding: roomy` gives boxes a blank row above and below their words and widens the gaps, in graphs, mind maps, tree
  views, architecture and event models. Where the drawing would be too wide or refused with the room, it is drawn without. Boxes with rows of their own keep their height.
- Requirement: relations that meet one side of a box keep their arrowheads and `contains` marks apart, and several relations, loops and long relations have the
  places and pages of Mermaid 13.
- Flowchart, swimlane and agentflow: a statement behind a style with a `#` colour on the same line is read (`style a fill:#f96;b-->c`); it was left out without a
  word, or the line was refused, as by Mermaid 13.
- Flowchart and swimlane: a node's name may hold `#`, a backtick and an `&` without blanks (`C#-->F#`, `R&D[Research]`), as in Mermaid 13. The first two were refused,
  and `R&D` was drawn as two boxes.
- The title above a drawing has `textColor`, as in Mermaid 13: black in the neutral and forest themes. `titleColor` paints subgraphs' titles and those of gantt,
  treemap and Venn diagrams. A `DiagramTheme.Title` that a host sets still paints both.
- Outlines and lines turn square corners, as in Mermaid 13, in SVG and PNG; `stroke-linejoin:round` rounds them. Only links of JSON and YAML, open ZenUML
  arrowheads and ZenUML's icons are round of themselves.
- A link wider than a thick one runs up to the box of its label, as in Mermaid 13. A dashed line of no length has no dot in PNG any more.
- State: a blank line in a name, description or transition label goes, as in Mermaid 13.
- ZenUML: a participant group is painted in its own colour, however dark, and the words, numbers, arrows and lifelines on it are black or
  white where theirs would not be read, as in Mermaid 13. It was a pale tint.
- Treemap: a leaf's authored `font-size` is rounded down to whole pixels, as in Mermaid 13.
- Terminal text: the diagram's `ascii.maxWidth` narrows the drawing where it is less than the width asked for. A composite state with an empty title has no
  blank row for it. C4 elements and boundaries that no relation ranks stand in rows of four and two, or as `UpdateLayoutConfig` and the configuration
  say, as in Mermaid 13; they were all in one.
- Flowchart and agentflow: a class named `node` (`classDef node color:red`) counts for every node, over `default` and under the node's own classes, as in Mermaid 13.
- Flowchart and swimlanes: subgraphs take the palette's colours in the order of their nesting, an outer one before those in it, also where the source lists the inner one first;
  the bold and italic words of a turned lane title are drawn so.
- YAML: a dashed line that has to go round the boxes is led by Mermaid 13's own search. It counts every crossing, which Mermaid's search
  misses where a line of its grid lies on the line crossed. The dashes go on round a corner instead of starting anew.
- Labels with styles break inside words where plain ones do, as after a hyphen or before a bracket, and all labels break around currency
  signs, as in Mermaid 13.
- ER: a diagram of subgraphs alone draws them as one with entities does, with the shadow and the room of Mermaid 13.
- Use case: a diagram with a JSON table keeps its plain outlines in the neo themes, as in Mermaid 13, and its nodes and links count against the limits again.
- Flowchart: a fork or join bar lies across the direction of its own subgraph, as in Mermaid 13, not the chart's.
- Gantt: a schedule shorter than a second fills the plot, as any other does; its bars were squeezed at the left.
- ER and state: with `groupTitlePosition: auto` the title keeps off the frame's own links too, as in Mermaid 13.
- Flowchart: `groupTitlePosition: auto` puts a title at the bottom of its frame where a line would run through it at every place at the top, as in Mermaid 13.
- Treemap: a section name too wide for its header is cut with `...`, and the total stands beside it, as in Mermaid 13; both were left out. `nodeWidth: 0` and `nodeHeight: 0` give Mermaid's canvas of 960 by 500.
- Sankey: a page wider than the diagram no longer stretches it; `width` sets its width, and a narrower page still narrows it.
- Packet: a short label that fits its field stays in it when the bit numbers above are crowded; it was replaced by a letter and a legend.
- Theme variables: of a flat name (`treeViewLabelColor`) and the nested key of the same variable, the flat one counts, wherever each stands.
- Architecture: a long label on a level line breaks a word wider than the line instead of running over both services, and an empty text icon (`""`) is no icon.
- Wardley maps: the caption under an accelerator is centred by its bold width, as in Mermaid 13, and on a narrow page it stays whole: it was cut at the map's
  side. A link's label that would leave the map moves along its line.
- C4: the words of a queue stand beside its open end and the end is as deep as in Mermaid 13, and a relation no longer runs along the side of an element.
- Sequence: a fragment holds the activation bars that end in it, as in Mermaid 13.
- Treemap: on a page that narrows the map, a value has at least 8 px where its tile has the room.
- Styles: a `font-size` that no label can have (`0`, `10vw`, `1000px` and more) is reported as a dropped value; the words keep the size they had, as before.
- Messages: a diagram with too many styles is told the limit, what it counts, and the option that raises it: "At most 4,096 class definitions are drawn (MaxStyleEntries)".
- Titles over a drawing stand where Mermaid 13 puts them, and the page is as high as there: a title of two lines no longer makes a flowchart, C4 or ZenUML diagram
  higher, a class diagram's or a swimlane's title has the room it has there, and the first line of a packet's or Wardley map's title keeps its place. From the third line on
  the band above a graph grows, so that no line runs over the boxes.
- JSON, YAML and `c4-beta`: `MaxStyleEntries` counts classes, styled paths, and kinds or tags, as in every other type, and no longer each declaration. A `c4-beta`
  diagram reads its `style` lines once, not for every element.
- Titles from front matter are read as labels, as in Mermaid 13: `<i>`, `<sub>` and the other tags are drawn in every type that has such a title, and markdown under
  `markdownAlwaysOn: true` (state and ER diagrams set it themselves); the tags were dropped and the marks drawn. The accessible title and terminal text have the words alone,
  and a plain title with markdown in it warns with `MarkdownNotRead`. Use case, git graph, JSON and YAML titles stay plain text, as there.
- Theme variables: the base colours (`primaryColor`, `secondaryColor`, `tertiaryColor`, `primaryTextColor`, `textColor`, `lineColor`, `primaryBorderColor`,
  `nodeBorder`, `mainBkg`) reach every colour that Mermaid 13 works out from them under each of the thirteen named themes, in every type outside the flowchart family:
  a gantt's bands and bars, the scale of a timeline, mindmap, kanban and radar, slices, venn sets, notes and activations. The classic themes keep the slices, guide lines and
  arrows they write themselves, as there.
- XY charts, sankey, C4 and titles from front matter: a blank line inside a quoted label in the source is left out, as in Mermaid 13; it was drawn as an empty line.
- Git graphs: a line break inside a commit's id or tag is a blank, as a browser shows it; the diagram was refused.
- ER: a comment with `<br/>` or a line break is drawn on as many lines, and its row is as high as they are, as in Mermaid 13; it was one line. Terminal text keeps one line.
- Block: a label of spaces alone (`arrow<[" "]>(right)`) takes no room in its shape, as in Mermaid 13; arrows, hexagons, stadiums and cylinders with one were larger.
- The guide has a page on limits and security: how large a diagram may get, the three security profiles, and diagrams from strangers.
- Messages: a wrong link in a use case diagram or a Wardley map is told that type's own links, not a sankey row, and the warning on `look`
  says that there is no hand-drawn look rather than naming an npm package. The same goes for `htmlLabels`, `layout: elk`, callbacks
  and HTML in labels.
- `ImageRenderer.RenderSvg` and `RenderPng` take an arranged diagram without options, and `MermaidDocument.GetDiagnostics()` gives the
  messages as an array, for PowerShell, which cannot read the span, and for LINQ.
- `layout: compass`: a group's title stands at the left of its frame, or past the lines that come down there, as in Mermaid 13, in every type; it was in the middle, where a line could run through it.
- State: in the classic themes, text on an author's dark `stateBkg`, and a composite's title on a dark `mainBkg` or `compositeTitleBackground`, turns light so that it reads; a composite's title keeps `primaryTextColor` elsewhere, as in Mermaid 13.
- PNG: the gradient bands of a sankey diagram are filled two to three and a half times as fast, with the same pixels.
- PNG and sixel: very thick solid lines and outlines, such as `stroke-width: 1000px` in a source, take time by the pixels painted, with the
  same pixels: 40 such links take 0.2 s instead of over twelve.
- PNG and sixel: dashed lines 47 painted pixels wide or more are as quick, and look different at bends: the gaps stay open there, nearer to a browser's.
- A drawing whose shapes would take too long to paint, such as dozens of dashed links a thousand pixels wide, is refused as a PNG, sixel, kitty or
  iTerm2 image in the same way as one over 16 megapixels: `CanRasterize` and `TryRenderPng` return false. Its SVG is drawn.
- C4: a long label on a relation from an element to itself goes under the row, as in Mermaid 13, and no longer pushes the rest of the row away.
- Wardley maps at a narrow width: the annotations' texts wrap into the map (their box began left of it and was cut), names keep off the axis name and
  the bars of inertia, and a name its author moved gives way to another where the two only meet as the map is narrow.
- Sankey at a narrow width: a label of the first columns stays right of its node when a long label moves the plot; it stood left of it and was cut.
- XY charts: a point's label stands beside its bars or past their ends, and on the page's colour where bars leave no clear place, so no bar's edge runs through its words.
- Every type takes up to `MaxStyleEntries` (4,096) `classDef`s, styled boxes and classes on one box, in SVG, PNG and text. ER, block, treemap
  and use case diagrams, and the text output of every type, refused the 33rd `classDef`, the 65th styled box and the ninth class of a box.
  Past it each reports `StyleLimitExceeded`, which replaces `TooManyClasses`; `UpdateElementStyle` and `UpdateRelStyle` of C4 count too.
- Styles: the classes of a box count in the order they were written in every type, whichever form gives them: `A:::hot` after `class A cold`
  is hot, as in Mermaid 13 (flowcharts, swimlanes, state, class, ER and use case diagrams).
- Styles: a text colour is drawn as written in JSON and YAML too, also where it reads badly; one that paints nothing (`none`, `transparent`)
  keeps the words' ink in every type, with a notice. `stroke-linecap` ends lines without dashes. JSON and YAML rows are filled to the box's
  outline, a treemap's `font-size` reaches its leaves and a section's value, a lane's title takes `letter-spacing` and light weights, a C4
  colour of `none` paints nothing, and a Venn set takes `none`, units, per cent and `opacity`.
- A dark theme's entities take an author's `rowOdd` and `rowEven`, and `mainBkg` no longer fills the tags and commit insets of a git graph in the classic themes, as in Mermaid 13.0.0.
- A theme variable reaches what the theme draws from it: `mainBkg`, `nodeBorder` and `actorBorder` colour the participants of a sequence diagram, `textColor` the text of classes, and notes keep a readable ink; `usecase.colorScheme: rotate` colours nothing in a theme without an item palette, as in Mermaid 13.0.0.
- ZenUML as text: the result of a typed assignment says its type (`r:Record`), as in the SVG.
- Sankey as text: a network drawn as bands lists its flows with their values under the node totals, and the totals are rounded and take the prefix and suffix, as in the SVG.
- Sequence and ZenUML diagrams as text: where the drawing does not fit the width, each header is as wide as its own name, so a diagram of short names with one long one is a third narrower.
- **ER**: under `compass` and `tidy-tree` an entity no longer grows for its marks, so pages take 11 and 5 % less area.
- Of three lines that each need to go over the next between two ranks, one slides along its box, so that none runs on another.
- A use case boundary casts no shadow beside a JSON table either, as in Mermaid 13.
- Hollow, awesome, icon and business actors have Mermaid 13's figures and size, actor names wrap at 120 px, and actors come before use cases in the layout whichever was written first.
- A use case package has its title in a tab on top of its frame, as in Mermaid 13, in every layout engine.
- With `AvailableWidth` set, state, requirement, ER and JSON drawings that are wider stand closer together, and under 640 px a sideways one
  turns downward, as in Mermaid 13; they kept their full size.
- A class relation's multiplicities stand past its mark and on the side the line does not turn to, as in Mermaid 13, clear of the lines and
  marks beside them, on curved relations too; a class diagram's title has Mermaid 13's distance to the classes.
- An agentflow link between a frame and its own member runs straight along the ranks to the frame's first side; it went around to the left.
- An ellipse, an icon and an image without pixels in a flowchart have Mermaid 13's size, and an icon's frame has no outline.
- A link in a group no longer meets its box off the middle because a link of the group itself lies on its line.
- A link's own curve (`e1@{ curve: natural }`) is drawn over the link's route, as in Mermaid 13: it leaves and enters on the side of the
  flow, and its arrowhead is no longer half under the box. `stepBefore` and `stepAfter` turn near the first and the last box, and a
  step curve in a chart of curved links turns along the flow.
- A long label on an agentflow link wraps at 200 px, as in Mermaid 13, no longer at a box's width. A `wrappingWidth` over 200 takes effect
  in flowcharts, swimlanes and agentflow; where the host sets `WrapWidth`, the smaller of the two holds.
- An entity with attributes is as wide as its columns or its name, as in Mermaid 13; it was at least 100 px wide.
- `transitionColor` also draws the line of a state's note, and `mainBkg` leaves the title band of a composite as it is under the
  `classic` theme, as in Mermaid 13.
- A composite state without a `direction` of its own runs from top to bottom, whichever way the diagram runs, as in Mermaid 12 and 13;
  under `direction LR` its regions stand side by side. One that a transition crosses still runs as the diagram does.
- A use case note stands after its use case where the actor inside the same boundary is before it, as in Mermaid 13; it was left on
  the far side of the actor, with a long line. Bold and italic words also stay in a boundary whose own title is Markdown.
- The label of a link between a group and its own member stands clear of every line beside it, of its arrowhead and of the group's title.
- `c4-beta`: the words of a relation stay on one line unless the source asks for wrapping (`wrap`), the host sets `WrapWidth`, or the page is
  narrower; a run of spaces in a name is one space; and an arrowhead beside a line that turns has 12 px of room. All as in Mermaid 13.
- `c4-beta`: a boundary's title and description stand beside a relation that would run through them; the line and the frame were cut there. The
  boundary is wider for it only where it has to be, no longer for a relation that leaves at the bottom.
- A state with a title and a description has 8 px between the two and wraps neither, as in Mermaid 13.
- A composite state with a blank title, `state " " as A { … }`, has none; it showed its id. An empty first description of a state takes no
  line: the box was 16 px too high.
ZenUML: a participant group has Mermaid 13's dashed outline and square corners
ZenUML: calls and returns to oneself, collections and queues with a long name or a stereotype, and a fragment that names nobody have Mermaid 13's sizes
Flowcharts: a filled circle, fork or framed circle shows no label on two lines either
ER diagrams: the second line of an entity's name is no longer drawn as an attribute when the entity has none
Class diagrams: `<b>`, `<i>` and other tags in a note style its words
Radar charts: an axis label with an emoji stays inside the drawing when the reader's font draws it wider
Wardley maps: a component's name no longer lies under the box with the annotations' texts
Use case diagrams: notes and JSON tables take the default class's dashes and font size
Flowcharts, swimlanes and agentflows: a `linkStyle`'s `font-weight`, `font-style` and `text-decoration` reach the link's label
State diagram: the title is 18 px and not bold, 25 px above the drawing, as in Mermaid 13
- `rx`, `ry`, `fill-opacity`, `stroke-opacity`, `letter-spacing`, `font-family`, every `font-weight` and `stroke-width` in any absolute unit are drawn from a `style`, `classDef` or `linkStyle` in SVG and PNG, as in Mermaid 13; they were dropped without a word.
- `opacity` fades a shape with its outline and shadow once, as a whole, in SVG and PNG: the shadow and the inner half of the outline showed through the fill. A block's words fade with it.
- A thick line reaches the box of its label.
- `stroke-linejoin`, `text-decoration:overline`, `letter-spacing` in per cent and `stroke-linecap` on a dashed outline are drawn in SVG and PNG. `LabelDecoration` has `Overline`.
- `mix-blend-mode`, which is not drawn, gives a notice from `style` and `classDef` too.
- State diagrams, c4-beta: the theme's ink stays on an authored fill that it reads on; the text turned black or white. A state diagram's start and end take dashes.
- c4-beta: translucent colours stay translucent, and `line:dashed` and `line:dotted` are drawn on relations.
- JSON and YAML: a row or box takes `opacity`, `rx`, `letter-spacing`, any font family and weight, sizes in every unit and `!important`.
- Treemap: a section's and a leaf's words take font, weight, spacing and lines, a section's also its size.
- ZenUML: a coloured group is filled in full where the words on it read.
- Flowcharts and swimlanes: `class e1 hot` styles the line written as `e1@-->` and its label.
- `opacity` in a `style`, `classDef` or `linkStyle` fades the node, group or link with its text in SVG and PNG, as in Mermaid 13; it was dropped. Terminal text ignores it.
- `classDef default` leaves the groups of agentflow, class and ER diagrams (flows, namespaces, subgraphs) as they are, as Mermaid 13 does and a flowchart's subgraphs did.
- **C4**: the label of a relation to oneself does not stand on its own loop.
- **Wardley**: in a host wider than the map, the names at its right end stand beside their points and the map grows for them, as without a host's width.
- **ZenUML**: lifelines stop short of the words of a message to oneself and of a comment, and a frame's side of a number at a narrow width.
- **Class, pie, quadrant, tree view, Venn, Wardley, ZenUML**: labels are read by Mermaid 13's one rule. Bare backticks are text and stay; they were dropped, and the
  words in them drawn bold or italic. `` "`…`" `` is markdown, in a ZenUML message too. `markdownAlwaysOn`, also under the type's own section, makes every label
  markdown, a class's members and the terminal text included; a ZenUML condition stays the expression it is.
- **Agentflow, packet, radar, Cynefin**: the bold, italic and code words of a markdown string are drawn so in SVG and PNG, and `markdownAlwaysOn` makes every label
  markdown; in terminal text also for C4, gantt and treemap.
- **Tree view, sankey, sequence**: a name such as `__init__` keeps its underscores under `markdownAlwaysOn`.
- **Sankey, sequence, xychart**: `markdownAlwaysOn` makes every label markdown, participants' names, axis titles, categories, series and point labels too, in terminal text as well.
- **Icons in labels**: `fa:fa-user Person` is drawn as written in every type, with one `IconNotRendered` warning, as in Mermaid 13. Most types drew an emoji in its place, without a warning.
- **Warnings**: the terminal text of class diagrams, treemaps, C4, gantt and ZenUML warns about markdown drawn as written, as their SVG does; class notes and ZenUML titles warn too.
- **Kanban**: every line of a card starts at its left, in SVG and PNG where a word of it is styled, and in terminal text; it was centred.
- **Gantt**: the lines of a name beside its bar start at one place, as in Mermaid 13.
- **Treemap, packet**: a name of two lines is one line in the list below the terminal text. **Tree view**: a quoted folder's slash stays inside the quotes there.
- **Kanban**: a column's title wraps 10 px inside the column, as in Mermaid 13; it was 7.5 px.
- **XY chart**: a long point label without a blank is broken into lines; it was left out, or the whole chart was refused.
- **XY chart**: a chart with long names is drawn as text; it was refused when bars with such names shared a cell. Two categories that read alike but are written differently each keep
  their place there.
- **XY chart, railroad, gantt, requirement, ER**: tags and markdown strings are drawn in bold, italic, code or as a subscript in the chart's labels, a rail's description
  and a gantt's vertical marker; each line of a requirement's name is bold, and code in an ER comment has the code font.
- **Wardley**: a stage's and a link's label break at `\n`, and the lines of an annotation all start at the edge of its box.
- **ER, class**: `` `code` `` in a table cell or a class member is drawn in the code font.
- **ZenUML**: a `<br>` in a message breaks its line in terminal text; it was shown as written.
- Labels of thousands of unclosed marks are read, warned about and laid out in time that grows with their length, not its square.
- **Use case**: a label in bare backticks keeps them, as in Mermaid 13, `markdownAlwaysOn` (also under `usecase`) makes every label markdown, and a boundary's title
  is wrapped at 200 px.
- **Use case**: Markdown labels keep their bold and italic words on actors, use cases, boundaries, relations and notes; a JSON table's lines are 1 px, as in Mermaid 13, and `classDef default` styles a note.
- **Requirement**: the cross in the circle of `contains` reaches the circle, as in Mermaid 13.
- **Mindmap**: a directive inside an unknown icon's name is no longer drawn.
- **Treemap**: a value in a leaf at a narrow width is never smaller than 8 px: where the leaf is too low for two lines it follows the name.
- **Gantt**: the name of a clickable task can be read in the dark themes: it is light blue there, where Mermaid 13's dark blue is lost on the page.
- **Quadrant**, **packet**: a label with a glyph that a reader's font may draw wider (an arrow, an emoji) is held where Mermaid 13 holds it; a point's ring is as wide as its author wrote it (it was a quarter wider).
- **Wardley**: in a page narrower than the map the names of components, anchors and notes and the labels of links keep clear of each other, of links and of a pipeline's frame.
- **Cynefin**: a transition's caption no longer lies on the outline of the area of confusion at a narrow width.
- **Sequence**: in a page narrower than the drawing a message's label stands between two lifelines, not over one, and a queue's name stays clear of its open end.
- Subgraphs, composite states and boundaries nested in each other end as text: 17 composite states with two regions each, 60 levels of two
  subgraphs or 72 of plain states ran on without an end. 17 states with regions are drawn in a few seconds at most, and what takes more
  work than one render may is refused (`DrawingTooLarge`) with a message that says so. A subgraph in others no longer loses its title.
- Nested railroad choices whose text is too large are refused at once; 24 levels took 3 s and 32 more than 5.
- `none` and `transparent` as a theme variable or a colour key paint nothing, in SVG and PNG, as in Mermaid 13; before, `none` was refused and `transparent` painted the page's colour.
- A written `useMaxWidth` of a wrong kind is Mermaid's default, `width="100%"`, and no longer ignored; it still warns.
- Flowchart and swimlane shapes take the theme's padding variables (`nodePaddingX`, `stadiumPaddingY`, `circlePadding`, `cylinderPaddingX` and the others).
- Flowchart, swimlane, agentflow, class, state, ER, requirement and use case diagrams compared with Mermaid 13.0.0 by generated sources: a use
  case `classDef a, b …` may have blanks behind its commas (it was refused), `classDef default` styles use case lines too, and an ER zero
  circle has the boxes' fill in the default and redux themes. A flowchart's `style` takes ids with dots (`style a.b fill:red`) and an
  `id>text]` label may hold a `;` or an entity; both were refused. A swimlane shows the label of an invisible link (`~~~|text|`),
  and so does the terminal text of flowcharts and swimlanes, where `~~~` now also places its boxes as any other link does: `A ~~~ B` from
  left to right stand side by side, as in Mermaid 13. A class's annotation is no longer bold, tags and markdown strings style a
  member's words, a lollipop's interface and a class diagram's title are 14 px, a use case diagram's title is not bold, and terminal text
  keeps the type of a labelled generic class (`class Box~T~["Mail"]` is `Mail<T>`).
- A railroad choice of 511 pieces draws in 0.1 s instead of 5 s, and its uprights are no longer thicker the more pieces it has (past 64).
- A Wardley map's pipelines of unknown names are read in time of their number: 20,000 in 0.2 s instead of 8 s.
- Sequence blocks, architecture groups, C4 boundaries, Ishikawa causes, treemaps and subgraphs under `layout: compass` nested deeper than the
  thread's stack holds are `NestingTooDeep`, and no longer end the process. A mindmap's depth takes no stack.
- So are nested blocks, and JSON and YAML on a thread with little stack, where about 100 levels ended the process.
- A small block diagram nested 32 deep with links between its blocks never came to an end in SVG and PNG: each level doubles the width,
  and past 2^34 pixels a lookup ran on forever. Block drawings wider or higher than 8,388,608 pixels, past which positions are no
  longer exact, are now refused with their size (`LayoutFailed`). Its text never ended either and is refused too.
  longer exact, are now refused with their size (`LayoutFailed`). Its text never ended
  either and is refused too.
- A board as text at a width within 1 of int's largest value drew its columns one under the other.
- Brackets or braces nested in thousands in a kanban card's `@{ … }` are an error with their place; before, they ended the process.
- The YAML escapes in a double-quoted key or value of `@{ … }` are decoded in flowcharts, swimlanes and kanban, as they were in agentflow:
  `label: "\x41"` is `A`, where the drawing showed it as written. An escape YAML does not have, such as `"x\qy"`, refuses a flowchart or
  swimlane too, at the position Mermaid 13.0.0 gives.
- A text drawing holds U+FFFD for half of a surrogate pair that stands alone in a label, as the SVG does, so that a strict encoding can write it.
- Settings compared with Mermaid 13.0.0 by generated sources: a colour every type shares (`mainBkg`, `lineColor`, `nodeBorder` and the
  like) that is no colour now leaves the theme's own, with `ThemeVariableDropped`, where it fell to the classic theme's; the `c4.*_bg_color`
  and `c4.*_border_color` keys take translucent colours; `usecase.rankSpacing: 0` draws instead of throwing; a `gitGraph.mainBranchName` that is a number or a boolean leaves `main`.
- Each theme's derived colours are Mermaid 13.0.0's in gantt, sequence, use case, pie, quadrant and C4 diagrams, and a colour that follows
  from one an author set follows it (`textColor`, `primaryTextColor`, `actorBkg`, `taskTextColor` and others).
- `hwb()`, `lab()`, `lch()`, `oklab()`, `oklch()`, `color()` and `color-mix()` are read as theme colours; only styles read them before.
- A theme variable of the wrong kind (`fontFamily: 14`, `fontSize: "abc"`) is refused with `ThemeVariableDropped` and the theme's own is kept.
- A text colour that paints nothing (`none`, `transparent`) keeps the theme's, with a warning; `TextColor.FromRgb` refuses values above `0xFFFFFF` again.
- A role's font family (`journey.taskFontFamily`, `c4.messageFontFamily`, `usecase.actorFontFamily`) without a table of widths is named in the SVG
  and measured by the default font, where it was refused with a warning; a message's number has the message's font.
- Mindmap squares and circles take `nodePaddingX`, `nodePaddingY` and `circlePadding`; `classDef default` styles a use case diagram's lines too.
- Dark theme: sequence messages and lifelines are white, frames, activations, gantt grid, done and critical tasks and use case boundaries have
  Mermaid 13.0.0's colours, and a gantt's days left out are a dark band on which labels can be read.
- A collapsed subgraph takes the next subgraph colour, as in Mermaid 13.0.0, and its rule and dots can be seen.
- A wardley map's dashed stage lines leave the labels free; a treemap leaf narrowed to its page keeps its value inside its border, and at 8 px where it fits.
- **ER**: an entity has Mermaid 13's size and grows only as far as the marks on its fuller side need to stay clear of each other; all its relations
  counted before, on whichever side, so a box could be three times as high as Mermaid's.
- Two lines that meet end to end between two ranks, less than 1 px apart, no longer run on each other there, as they do in Mermaid 13.
- **ER**: the name of an entity without attributes wraps at 120 px as in Mermaid 13, between words and after a hyphen, unless `er.wrappingWidth` or
  the host's `WrapWidth` says otherwise; it stood on one line.
- Terminal text of flowchart, class, state, ER, requirement, use case, agentflow and C4 diagrams is about as compact as Mermaid 13.0.0's: boxes stand 2 cells apart, each link has a
  track of its own between two ranks, and a link back runs beside the one down in place of round the drawing. Many graphs
  that were refused for their size are drawn.
- Terminal text: a subgraph's title stands in its top border, clear of the links that cross it; class notes are boxes in the ranks; use case
  shapes are `( name )` and `[ name ]`; a thin line across a thick one keeps its weight (`┿`).
- **Sequence text**: where one name is too long for every header to be as wide, each has its own width (the text refused the diagram), and a box round participants that stand apart is drawn with its title. In SVG a box without participants takes no room.
- **ZenUML text**: a character reference (`&amp;`, `&lt;`) in a label is its character.
- **C4 text**: a relation of an element to itself with a side (`Rel_L`) is a loop beside the element; several of them were refused.
- **Block text**: each column is as wide as its widest block needs and a composite's columns fill it, as in Mermaid 13's text; the blocks filled the width before, and a composite in one of many columns was refused.
- **Radar text**: a value such as 0.05 kept no zeros after its point in the table (it was written 5).
- **Wardley**: an `accelerator` at the right end of the map widens the drawing, where its tip was cut off.
- **Architecture**: the dashed outline of a service without an icon is rounded at its two upper corners alone, as in Mermaid 13.
- **C4**: a cylinder and a queue have Mermaid 13's room round their text, and in `c4-beta` a written `\n` at the start of a name, or two of them, makes no empty line.
- **ZenUML**: the braces of a call that hold nothing take no room, and a result at the end keeps Mermaid 13's room below it.
- **Sequence**: a fragment's caption wraps where Mermaid 13 wraps it, brackets and all; the title has the diagram's own font size and Mermaid 13's band; an activation too short to see is drawn 18 px long and its frame holds it; a frame round a created figure is as wide as the figure; and a name read back from a word broken over two lines has no blank in it.
- In a railroad choice a branch near the track moves out for its bend, so the way around an optional element no longer runs into the branch above
  it, and a `<br>` in a description breaks its line, as in Mermaid 13.0.0.
- Gantt task labels keep their line breaks and bold or italic text, stand inside a bar they fit as in Mermaid 13.0.0, and widen the canvas instead
  of being cut off; a task that ends before it starts keeps its label.
- A Gantt chart for a host narrower than 1,200 px keeps its names readable: a task's name goes in its bar, beside it, on two lines or in letters
  down to 8 px, its row grows for a longer one, section names keep to their column, the title wraps, and the grid stops at a name.
- Sankey labels read tags, entities, `<br>` and markdown strings, a link under a pixel wide is drawn as a line of one pixel, links keep their
  width on a slope, and the canvas grows for a label over the first node, all as in Mermaid 13.0.0.
- Sankey labels of two columns that would be written over each other part, and one over a bar of nearly its own colour has the page behind it.
- A radar curve with an empty name keeps its legend row, as in Mermaid 13.0.0.
- A pie legend entry that starts with a line break stands beside its swatch.
- A block composite whose blocks all stand elsewhere draws as a block instead of failing.
- A ZenUML `title` or comment beside a `%%{init}%%` line is read as one.
- A word wider than its quadrant breaks instead of running over the next label.
- The last xychart category's label stays inside the canvas.
- Two kanban columns with the same text and no id are one column, quoted or not, and an escape YAML does not know (`"\s"`) in a card's data is
  refused, as in Mermaid 13.0.0.
- Labels break inside words where Mermaid 13.0.0's do in every type: after `?`, at a hyphen, and between two Chinese or Japanese characters, which
  journeys, timelines and fishbones drew on one line however long.
- A cynefin item, transition or title keeps the line breaks written in it, and the canvas grows for a title of several lines.
- A PEG predicate in a railroad diagram reads through brackets around one element: `!("a")` is `!"a"`, not `!(...)`. A tree view
  description with a `<br>` stays on its row.
- Large graphs under `layout: compass` draw in under 2 s, where some of a few hundred nodes in groups took over 20: a render has a fixed number
  of search steps for its routes, past which an edge takes Mermaid's plain route with a warning. Agentflow, ER and requirement
  diagrams take Mermaid's 10,000 nodes and 5,000 edges there.
- Drawings with thousands of labels cut their lines at them with less work: 2,490 boxes with 4,978 labelled links take a third
  less time and 100 MB in place of 260, and one far wider than high no longer looks through most labels for each line.
- Under `layout: compass` a line that would run along another one, or close beside it, is moved aside, or its end moves along the side of its
  box, where that crosses no more lines: flowchart, state, class, ER, requirement, use case and agentflow diagrams. An end that
  has moved stays within the middle two thirds of the side, and one alone on its side goes back to the middle where that costs nothing.
- `c4-beta` relations run at right angles with rounded corners as in Mermaid 13.0.0, a C4 queue shows its open end, and a `c4-beta` diagram that
  names another `layout` says that it is ignored (`C4BetaLayoutIgnored`).
- A character the embedded font has no glyph for, such as `♥` or a box-drawing one, is measured as wide as Mermaid 13.0.0 measures it (0.489 em,
  bold 0.539).
- Architecture lines keep off each other as in Mermaid 13.0.0, whose router is now ported whole: a line that would run along an earlier
  one or through a service is moved aside, or its end moves along the service's side. Lines on one side of a service stand apart only
  where an arrowhead or a label would else be read on the wrong line, and in the order they turn off in.
- An architecture edge's label stands as in Mermaid 13.0.0: under a level line, turned to read up beside an upright one, and wrapped
  to the line, so that it no longer widens the gap between two services. Where it would cover something it goes to the line's other
  side, or stands on the line as before. Architecture lines have square corners.
- Architecture: a render has a fixed number of search steps for its routes, so 2,000 services with 4,000 random edges draw in about
  1.5 s instead of minutes; edges past it take Mermaid's plain route with a warning. The text drawing of a crowded one takes a quarter of the time.
- Theme variables beside a named theme: `primaryColor`, `primaryBorderColor` and `guideLineColor` reach a gantt chart's bars, bands and
  markers, `rowOdd` and `rowEven` an entity's rows and `actorBkg` a use case's actor in the dark, neo and redux themes; `nodeBorder` leaves
  participants alone in forest and neutral, `textColor` the title in the classic theme and neo, and `c4ElementAltTextColor` no longer
  whitens text on C4's own fills.
- Sankey networks at Mermaid's 5,000 links take a third to a tenth of the time, with the same drawing: a node with thousands of links no
  longer has them all sorted for each neighbour that moves, and in a chain of more than 600 nodes the labels stop parting at a fixed
  number of steps (5,000 links in a row took 6 s, now 0.5 s).
- Large gantt charts with many `vert` markers, crowded block diagrams and PNGs of many-sided or slanting fills (sankey, radar) take a
  half to a hundredth of the time, with the same drawing; a crowded block diagram keeps its first layout where a wider one would
  take too many search steps.
- Swimlanes (`swimlane-beta`, and a flowchart under `layout: swimlane`) are laid out as Mermaid 13.0.0 lays them out: ranks, places,
  lanes, titles, routes, labels and loops, checked against 712 recordings of its own layout. In the 141 of Mermaid's own
  examples that are flowcharts in lanes, without the one of 40 parallel links, no line runs through a box any more (17 did), lines cross
  171 times instead of 245 (175 in 13.0.0) and pairs of lines on one track fall from 111 to 5 (7 in 13.0.0). Titles of lanes have 13.0.0's band.
  Where the host gives less width than that needs, the gaps close up as far as it takes, and then the texts wrap. Two links that
  13.0.0 leaves on one line are drawn apart where there is room. Of up to 200 labelled links between two boxes, in one lane or in
  two, no label covers another; the room for them is between the boxes only, and closes up under a given width as far as they let it.
- In a swimlane, a link to or from a lane or a nested group ranks the boxes as in Mermaid 13.0.0: what follows the lane comes after
  what leads to it, where it stood at the start before. Such a link ends beside the lane's title, not on it, and one to a lane with
  nothing in it ends at that lane, not at one before it.
- Class, state, ER, requirement and use case diagrams under `layout: swimlane` are laid out as Mermaid 13.0.0 lays them out, by the
  layout of the flowchart's swimlanes. Of the 1,249 sources of the corpus that draw anything, 1,205 have every box where 13.0.0
  has it; the others have a text or a shape of another size, or are read differently. In the 320
  with links that can be counted alike, lines run through a box once instead of 32 times (23 in 13.0.0), cross 16 times instead of
  42 (24), and no drawing has more crossings than 13.0.0's. Where the host gives less width than a drawing needs, the gaps along it
  close up, as in a flowchart. 2,000 boxes with 4,000 links take about 2 s.
- So is a mindmap under `layout: swimlane`: one lane from the top down, in 13.0.0's order and to the pixel, its links curved round the nodes
  between their ends, where they ran straight through them.
- JSON and YAML under `layout: swimlane` have the order of 13.0.0, and their lines go round the boxes, from the row that holds the
  value: none of the 20 drawings of the corpus has a line behind a box now, 102 times before. 13.0.0 draws boxes over each other.
- In a flowchart drawn as swimlanes a link from a box to itself has rounded corners whatever `curve` says, as in 13.0.0.
- In a swimlane a link goes round the boxes in its way even where it crosses another link for it; in a flowchart only where it does not.
- In a swimlane no link goes back beside itself: a JSON row's line goes straight to its way down, and a link between two lanes that
  touch is a short arrow over their border, where 13.0.0 draws a long line with the arrowhead in its middle.
- Curves under `layout: swimlane` keep off the boxes they pass, a mindmap's and those of a use case, class, state or requirement
  diagram alike; 13.0.0's run on behind them.
- An architecture diagram under `layout: swimlane` has the lanes of 13.0.0, which touch, with the titles at their top. Lines go round
  services and titles and meet in the middle of a junction. In the 53 drawings of the corpus they cross 4 times instead of 47, and
  none shares a stretch with another, where 32 did.
- So has an agentflow diagram, with 13.0.0's order of boxes, its flows as lanes and its line ends on the outlines: 60 of the 76 drawings of the
  corpus stand as Mermaid's, 10 before, with as many crossings as there (48, before 118) and no line on another (33 before).
- In a swimlane of any type, a label no longer covers a box or a title, stands off its own link or hides a short one: it goes to a
  clear place on its link or beside it, where there is one. The link between two lanes that touch shows its line and head. The title
  of a use case system keeps clear of the curves as they are drawn, not only of their corners.
- Where a swimlane has no room for two links beside each other between its boxes, it opens by 8 px for each, where 13.0.0 lays up to
  four links on one line. A stretch of less than 16 px together stays.
- In a swimlane a label keeps off the borders of lanes and groups where its link has a place that does, a line takes no step aside and
  back without a reason, and an arrowhead has a straight piece of its line before it, where 13.0.0's could curl up under the box.
  No line runs along the border of a group or between two lanes, where it could not be told from the frame: a group reaches round the
  links between its own boxes, and any other line passes 10 px outside.
- In a swimlane of any type, a label no longer lies on the line of another link where its own link has a clear place on it or beside
  it, and where it has none the other link comes to another side of its box: 2 of the 323 labels of class, state, ER, requirement
  and use case drawings do now, 31 before and 23 in 13.0.0.
- In those types under `layout: swimlane`, a link that Mermaid 13.0.0 leads through a box goes round it, where that crosses nothing
  more: 1 of the 320 drawings has a line through a box now, 22 in 13.0.0. One at a group no longer runs 3 px beside another link, or
  far round to come back, and one from outside a group ends on its frame, no longer at the inside of its far side.
- So does a link of a flowchart in lanes, within its lanes: one from a lane to what is in it no longer runs behind the boxes there
  from the lane's top, and one whose way a box takes when the gaps close up for the host's width goes round that
  box. One at a lane with nothing in it, which 13.0.0 ends in another lane, takes a way to that lane that crosses less, where there is one.
- The concurrent regions of a state stay together under `layout: swimlane`, one after another as written, with a divider between
  them. Mermaid 13.0.0 mixes their states and draws no divider.
- In a swimlane of any type, no box stands in the frame of a group or lane that it is not in: a lane where Mermaid 13.0.0's places
  would have that keeps each of its groups together, and lanes whose contents would reach into each other lie further apart.
  Labelled links between a box and the group after it have room for their labels.
- A swimlane too large to search has its links routed within a budget of steps, by its size and never by a clock: the links that are
  left take a plain route, and one `StraightRoutes` (MD331) warning says how many. A profile with a `Deadline` has 4/13 of the
  steps. Drawings with more than 160 boxes, whose links all were straight lines through the boxes, are now routed too.
- The labels of such a swimlane are placed within its budget too: one of 660 steps with a label on each of its 1,317 links was refused, and
  is drawn now, with the warning (MD331). No swimlane is refused for its labels.
- A swimlane with many links allocates for the drawing, not for the routes tried: 1,000 labelled links between two lanes 32 MB instead
  of 170, Mermaid's example of 40 parallel links 0.2 MB instead of 1.3. It is quicker too, that example twice to three times.
- A swimlane drawing of several hundred links in many lanes takes a fraction of the work: an event model of 500 frames in 15 lanes no longer runs out of its steps, and its routes are tidied to the end.
- In a swimlane, a link from an oval or a choice to itself begins and ends on the shape, not in the air beside it.
- In a swimlane of any type, a label over a turn of its link, less than 3 px from a box, or beside its link goes to a straight stretch of
  the link that is clear, however far off; only where there is none does it stand beside the line. It rather crosses a lane's
  border than hide a turn, as in Mermaid 13.0.0.
- Groups, namespaces or states nested so deep under `layout: swimlane` that a small stack cannot hold them are an error at the innermost
  statement; they ended the process.
- A swimlane layout that is certain to run out of its work budget is refused at once instead of after all its steps, and thousands of
  groups in each other are laid out in seconds instead of minutes.
- A label in a flowchart's shape data that is a markdown string (`A@{ label: "`**bold**`" }`) is read as markdown, as one between brackets is and
  as Mermaid 13.0.0 reads it; it kept its backticks. A label written as a YAML block (`label: |`) that holds a tag, an entity or markdown no longer
  shows the block's `|` and its comment.
- Under `layout: swimlane`, more links of a box with a hundred links or more go round the other boxes: with 150 into one box of a flowchart,
  3 run through one other each instead of 27 through up to 149 (16 in Mermaid 13.0.0). None comes to lie on another for it, and it takes at most
  two more crossings for each box a link gets out of.
- In a swimlane, a link that turned so near its box that only the tip of its arrowhead showed turns further off, where that crosses nothing more.
- A line no longer hops over another that it only touches with its end, as two links from one box to itself on one track did in a swimlane.
- The title of a lane or group in a class, state, ER, use case or agentflow diagram under `layout: swimlane` is centred on it where a line or
  label stands out on the drawing's left: it lay as far left of the middle as that stood out, up to 83 px.
- An event model under `layout: swimlane` is drawn in lanes, as in Mermaid 13.0.0: a screen, its command and its event stand below each
  other in one column, time runs to the right, each lane has a colour and its title turned, and relations run at right angles.
- Theme `base` written in a source derives its colours as Mermaid 13.0.0 does: borders are mixed from their fills, sequence messages take the text
  colour, gantt section bands follow `mainBkg`, and node and title text takes the background's colour where its own does not read. The zero
  circle of an ER edge is white in the classic themes unless `erMarkerFill` is set.
- Venn circles, labels and text nodes stand where Mermaid 13.0.0 puts them: its solver is ported, a drawing keeps the canvas of 800 by
  450, a label is at most three lines high and clear of the others, and an area's text nodes stand in a grid below its label.
  `style` colours a text node by its id and keeps a colour's transparency, and `venn.useDebugLayout` is drawn.
- Git graphs keep Mermaid 13.0.0's 50 px between commits and 90 between lanes, and move apart only where two texts, or a text and a
  commit, would meet. A link past a commit on its way takes a track of its own between the lanes, branch colours go by the lane
  (`order:`), the title is 18 px, and `tag: ""` on a cherry-pick writes no tag.
- Kanban boards have Mermaid 13.0.0's height: an empty column is 50 px, a title has room under each of its lines, and a ticket and a
  person that do not fit beside each other stand on two lines. A linked ticket is underlined. `::ICON(` is read in any case.
- Ishikawa lines are 2 and 1 px wide, the spine ends at the leftmost label and sub-causes end at their bone, as in 13.0.0.
- Mindmap: nodes without a shape are ruled in the inverse of their slot's colour, and branches part between the sides as in 13.0.0.
- Wardley maps keep a component's label and a note beside their point and grow for them, as Mermaid 13.0.0 does, where the host sets
  no width; they were moved inside the frame.
- The named themes draw their own colours in more types, as in 13.0.0: journey sections in `dark` and `redux-dark-color`, kanban columns
  in the dark themes, quadrant and xychart text (`primaryTextColor`, a step darker per quadrant), railroad terminals, JSON and YAML
  borders, and venn sets in `neutral`, `redux` and `neo`.
- Text takes 13.0.0's colours in the named themes: treemap labels (`scaleLabelColor`, `cScaleLabel`), states and composite titles
  (`primaryTextColor` in the classic family), timeline boxes in `neo-dark` and tree view labels in the redux colour themes. `darkMode: true`
  gives JSON its lighter value colours and lightens borders, and a railroad terminal keeps the theme's fill beside an authored `clusterBkg`.
- A run of spaces inside a label is drawn as one space, and a blank line of the source inside a quoted label of a class, pie, radar or
  architecture diagram is no line, as in 13.0.0. Railroad strings, JSON data, git ids and tree view names keep theirs. A JSON row styled with a width or a dash
  pattern but no `stroke` is not outlined.
- Theme `base`: an agentflow frame's title takes the text colour, a treemap section's own outline colour keeps the theme's 0.4 opacity,
  and message numbers are the inverse of `lineColor` where that reads.
- `stroke-dasharray` and `stroke-dashoffset` take lengths in `%`, `vw` and `vh`, of the drawing's size.
- Keys in the items of a block list in front matter (`flowchart:` over `- curve: linear`) are checked like every other key, as Mermaid
  13.0.0 does, and are no longer read as options of the section itself.
- `themeVariables.radar.axisColor` and `graticuleColor` are read. The last of several `classDef` lines of one name wins in a
  quadrant chart.
- Derived theme colours are rounded as Mermaid 13.0.0 rounds them; some differ by one step in a channel.
- An xychart value inside its bar is written in the theme's text colour where that reads on the bar.
- A ZenUML queue's header shows the ellipse of its open right end, as Mermaid 13.0.0 draws it.
- Railroad: stacked EBNF loops (`a*+?`) are drawn one around the other, and a string over several lines is one line whose blanks take
  their room, as in Mermaid 13.0.0. A packet label leaves out blank lines.
- Gantt: `topAxis` writes its dates in the room over the rows, a section name of several lines no longer raises its rows, and
  `displayMode: compact` packs tasks in the order of their starts, all as Mermaid 13.0.0 does.
- A block wider than the rest of its row keeps its width, as in Mermaid 13.0.0, and its composite grows to hold it. Blank lines and
  closing line breaks in a label are left out, and a carriage return breaks its line, in block, cynefin, quadrant, tree view, Venn
  and Wardley drawings.
- Architecture diagrams are placed on Mermaid 13.0.0's grid: services in different groups stand in line, a service moves to where all its
  edges can hold, services without edges wrap into rows, and a group's title stands beside a line that comes down through its place.
- Timelines paint an authored `cScale<n>` and `cScaleLabel<n>` in every theme, break a word where Mermaid 13.0.0 does (after a hyphen,
  before a bracket), and end at the axis when no section has a period. Boxes of the `redux` theme are no longer dark under dark text.
- Sequence diagrams have Mermaid 13.0.0's rows and columns for participants created or destroyed on the way (more room before a created
  one, no extra room after either), `rect` blocks, frames without content, blank names and notes in frames; a message that creates a
  participant no longer cancels the `destroy` before it; runs of spaces are drawn as one; and message numbers have 13.0.0's colour.
- C4 follows Mermaid 13.0.0's spacing and label search: several relations between the same two boxes are drawn close together with
  their labels beside them, the boxes no longer grow for them, and an authored label offset moves the label along its line where it would
  cover an arrowhead. A `c4-beta` boundary leaves 50 px round its content (`c4ShapeMargin`), its elements have rounded corners and
  13.0.0's colours in the light theme, and a relation without a label no longer shows an empty tag.
- A tree view has Mermaid 13.0.0's size to the pixel: a name over several lines makes its row higher, an empty name's row is its
  padding only, an authored `treeView.lineThickness` is drawn at its width (it was a quarter wider), and the file and folder icons
  have Mermaid's outlines, the file's folded corner cut out and not painted.
- ZenUML drawings are laid out as Mermaid 13.0.0 lays them out: participants stand as far apart as the texts between them
  need, rows, occurrences, returns, creations and dividers have its heights, and a fragment has a tab with its number, icon and
  kind, its condition on a line below and its comment above, inside the frame. Text is the theme's size (14 px in the default theme,
  names in normal weight, messages 1 px larger, numbers 12 px). `zenuml.actorMargin` is the least distance between participants, as in 13.0.0:
  a longer text parts them. A diagram without a title still has no empty strip above it.
  A typed participant named as the starter (`@Actor Client`, `@Starter(Client)`) keeps its icon, `base` and `neo-dark` outline
  participants, frames, dividers and activations in 13.0.0's colours, and many short names in a narrow host stand closer together,
  so their text stays at 8 px or more.
- A packet label a little wider than its field is drawn smaller, down to the size of the bit numbers, as in Mermaid 13.0.0
  (`URG` in a one-bit field); it was moved to the legend.
- Block edge labels are in the theme's text size (14 px in the default theme), as in Mermaid 13.0.0; they were 16 px.
- Mindmap branches in the dark theme are tinted in their own colours, as in Mermaid 13.0.0; they were all the box colour.
- Under `layout: tidy-tree`, `compass` and `swimlane` a labelled link carries its label on a part of its own, not on a trunk
  it shares with other links, and links back and forth between two boxes run side by side. Mermaid 13.0.0's tidy-tree and
  compass put the label on the trunk.
- Under `layout: compass`, `tidy-tree`, `grid` and `swimlane` the line of a link from a box or a frame to itself is drawn;
  it was missing.
- A use case note that another element would set apart from its target stands after it, not before it, as in Mermaid 13.0.0.
- Under `layout: tidy-tree` a link from a box to itself stands beside the box across the flow, with its label, on a place of its own, and
  ends on the box's outline. Before, as in Mermaid 13.0.0's plugin, all of a box lay on one line, over the links that leave there.
- Under `layout: tidy-tree` and `grid` the frame of a group is wide enough for the links between the group and its own boxes: the line, its
  label and the marks at both ends, as of an ER relationship, stand apart. They lay on each other, and some labels off their line. The labels of
  many links from one box stand in rows, up to a limit, so that the page stays small.
- Under `layout: compass` the label of a link from a box to itself sits on its level line, as in Mermaid 13.0.0; that of a second one
  stands clear of the first, where 13.0.0 draws one over the other.
- Under `layout: compass` a frame is as wide as its links back and their labels need, so that both stay inside it, each label
  clear of the others. Mermaid 13.0.0 draws them over each other and out of the frame.
- A gap between two ranks leaves room for an arrowhead beside the line nearest its box, as in Mermaid 13.0.0, in flowcharts and
  class, state and ER diagrams: a line no longer runs through the head of the one beside it.
- Boxes of different heights in one rank stand on one line when they only send links, and hang from one when they only receive
  them, in every layered diagram type, as in Mermaid 13.0.0; they were centred.
- Layered diagrams place their boxes as Mermaid 13.0.0 does (Brandes and Köpf's method): fewer bends, long lines straighter, wide
  rows closer together, a gap with nothing in it no longer kept between two ranks.
- Lines with a d3 curve (`curve: basis` and the others) and a use case's lines turn in the gaps between ranks, wide ones on levels
  of their own, and `curve: linear` runs straight from rank to rank, as in Mermaid 13.0.0.
- A state's start, end and choice take all their lines at the middle of a side, and a choice is 28 px across, as in Mermaid 13.0.0.
- JSON and YAML boxes stand where Mermaid 13.0.0 puts them: in line with the row that leads to them, the boxes of a rank lined up on
  the side their lines come in by. In a drawing that runs down or up, the lines of a box leave by both its sides.
- A YAML alias takes part in the layout as in Mermaid 13.0.0: the box it names stands past the row that names it, its line leaves on the
  side that box is on and enters it beside the other lines. It runs along no other line, and crosses fewer than there.
- JSON and YAML under `layout: tidy-tree`, `compass` or `grid`: each line runs through the gap beside its own box; it ran
  out past the far side of the drawing and back through the boxes. A box beside its parent is entered at the side that faces it.
- YAML aliases are drawn among any number of boxes; a file with an alias and more than about 110 boxes was refused.
- Class notes have the theme's text size (14 px, not 16), their lines start at one edge and a markdown note keeps its bold and
  italic; a state note's text stands in the middle of its box. All as in Mermaid 13.0.0.
- Class diagrams: a note for a class whose name is in backticks (`` note for `A::B c` "…" ``) draws its line again, and a `cssClass`
  list reaches a name with blanks in it, as in Mermaid 13.0.0. A note that names no class is drawn without a line and gives a
  warning; Mermaid says nothing, and our terminal text lost the whole diagram.
- `<b>`, `<i>`, `<sub>` and the other tags style their words with `markdownAlwaysOn: false` too in architecture, requirement and ER
  diagrams, and in the messages, participants, boxes and blocks of a sequence diagram, which has that setting off by default.
  `<sub>` and `<sup>` are drawn small in the members of a class and the comments of an ER attribute. As in Mermaid 13.0.0.
- A second front matter block after the first, with or without a comment between them, no longer stops an architecture, cynefin,
  event modeling, git, info, packet, pie, radar, railroad or wardley diagram. As in Mermaid 13.0.0 its keys are not read; we warn.
  The other types refuse it, as Mermaid does, and now say why.
- Lines onto a flowchart's cylinder, slanted box, stack, bucket, person, cloud or bang end by the middle of its side, as in
  Mermaid 13.0.0; they spread over all of it. One that can run straight still does.
- In layered diagrams with groups, boxes, labels and the lines across a group's border stand in Mermaid 13.0.0's order in many more
  drawings.
- In layered diagrams a group turns round to keep its boxes as written, as in Mermaid 13.0.0, but not where the lines outside it
  would then cross more.
- An ER cardinality mark keeps its full size where its line bends close to the box, as in Mermaid 13.0.0; it was drawn small.
  The line turns past the mark, so its bar and circle always sit on the line, and another line runs past them; in Mermaid 13.0.0
  they can hang beside the bend or have a line run through them.
- Line widths in pixels, as Mermaid 13.0.0 draws them, in SVG, PNG and terminal images: boxes and the lines between them are
  1 px in the classic themes and 2 px in the others, subgraphs, lanes and label frames 1 px, a thick edge 3.5 px and classic
  requirement boxes 1.3 px; sequence, kanban, JSON, mindmap, timeline and treemap lines are drawn at Mermaid's widths too, where they
  were a quarter wider. `themeVariables.strokeWidth` sets the box and line width in the types that read it, a gitgraph's branch lines included. An authored
  `stroke-width` is drawn as written, fractions, widths above 8 px and 0 included.
- JSON and YAML boxes at Mermaid 13.0.0's sizes: its paddings and column gap with no rule between key and value, 24 px between
  boxes and 80 between ranks, the theme's corner radius and outline (5 and 1 px in the classic themes), values wrapped at
  300 px, and the front-matter title as the first box's header.
- Lines in journey, Wardley and ZenUML drawings are as wide as Mermaid 13.0.0's: they were up to 1.5 times too wide, and
  Wardley's market dots were too small. A journey face's smile is drawn as Mermaid's
  filled band. Wardley arrowheads are 5 px on a link and 6 px on a trend, a trend stops short of its target and slopes down
  to it from a pipeline's parent, and the annotation box has rounded corners and its lines where Mermaid sets them.
- A Cynefin canvas keeps its configured width where the middle domain shares no row with the others: 480 px was drawn 524.
- C4 relations as Mermaid 13.0.0 draws them: the technology is italic, a c4-beta description bold, arrowheads are 10 px and
  bent lines have rounded corners.
- Radar: a curve with too few values keeps its legend row and colour. Pie: spaces in a legend label collapse, as in 13.0.0.
- `timeline TD` as Mermaid 13.0.0 lays it out: 210 px periods left of the axis, 310 px events right of it behind dashed arrows,
  and a section over both, in the theme's tints and outlines. The compact drawing before it is kept for a narrow available width.
- Venn: a title is black in the default and redux themes, as Mermaid 13.0.0 inverts `tertiaryColor` for it, it stands as high
  with no set under it, and circle outlines are 2.5 px, not 3.1.
- A link from a node to the group it is in goes straight on to the group's last side instead of back round the group's content, and one
  from a group to its own node starts below the title it would run through, as in Mermaid 13, in
  flowcharts, states and `c4-beta`. Labelled ones run as before.
- Block diagrams: a link of a block to itself runs far enough out for its arrowhead where nothing stands beside the block, takes a corner
  with that room first, and enters apart from another on the same side.
- Block diagrams: the drawing holds every arrowhead, circle and cross at the end of a link; one outside the blocks was cut off at the edge.
- Block diagrams are drawn up to Mermaid's 10,000 blocks and 5,000 edges, and 100 levels deep; the limits were 1,000 blocks, 250 edges
  and 32 levels. Past what the search for ways round the blocks may take, an edge runs straight and a warning says how many do.
- Block diagrams: several links between the same two blocks that run outside the others have a track each, as have several links of a
  block to itself; they were drawn on top of each other.
- Block diagrams at Mermaid 13.0.0's sizes: a composite stands `block.padding` (8 px) from its blocks, where it was 16, every
  shape and block arrow has its size and outline, a block across several columns asks each for its share, and spaces round
  the blocks take no room. Block arrows cast the theme's shadow. An edge label widens only the gutter it stands in, not every one, and
  covers no block on a routed edge.
- Architecture services as Mermaid 13.0.0 draws them: one without an icon is an 80 px dashed outline over its title, where it
  was a box round it, an untitled one has no label, a text icon is written in white in the blue square, and edges and icons
  have Mermaid's line widths. An icon nothing resolves is the blue square with a `?` in tree view, kanban metadata
  (`@{ icon: … }`, on columns too) and architecture. The group border has its own colour in `dark`, `redux` and `redux-color`.
- Gitgraph branch names in `base`, `classic`, `classic-dark`, `forest` and `neutral` are in Mermaid's colour for the branch
  except where it cannot be read on the label (six of them, in `classic-dark` and `forest`), commit ids in `base` and
  `redux-dark` are in Mermaid's ink, and highlighted commits have Mermaid's inverse colour in every theme. `gitBranchLabel0` to
  `gitBranchLabel7` and `gitInv0` to `gitInv7` set them.
- Sizes and colours measured against Mermaid 13.0.0 over its whole corpus: a railroad terminal's text takes the theme's
  secondary text colour, gantt tick labels are drawn at 0.8 opacity like their grid lines, a radar with no axes draws its
  rings, a C4 cylinder has Mermaid's padding and an element with an empty name no blank line, and a kanban column with no
  cards is 50 px tall.
- The `redux`, `redux-dark`, `neo` and `neo-dark` themes draw the same sizes as the themes with a palette, as in Mermaid
  13.0.0: 14 px text in block, architecture, event modeling, ishikawa, journey, kanban, mindmap, sequence and timeline
  diagrams, where it was 16 (JSON and YAML too, in every theme outside the classic family), and sequence's glyph room, corner, frame tag and footer. The palette look of event modeling,
  kanban and XY chart bars and lines is the `default` and `dark` themes' alone. In the modern themes `block.padding` widens
  the gaps and no longer the blocks. Railroad text is 16 px in the classic themes, where it was 14.
- Flowchart nodes take every padding of Mermaid 13.0.0's theme: `flowchart.padding` no longer grows the boxes of `redux`,
  `redux-dark`, `neo` and `neo-dark`, whose paddings are pixels, and circles, double circles, `>text]`, bangs and bare text
  have its sizes in every theme (they were mostly smaller, and a double circle's rings stand 12 px apart in the modern
  themes). A gitgraph takes its look from the theme it is drawn in, the host's included. A bare text and a brace cast no
  shadow, and a subgraph inside a lane casts the theme's.
- Notes in the `dark` theme are dark ink on pale yellow (`#28253d` on `#fef9c3`) as in Mermaid 13.0.0, where they were pale
  ink on brown; a timeline's title takes `textColor`, and a `redux-dark` mindmap's labels `nodeBorder`.
- c4-beta elements stand 80 px apart and its ranks 60 px, and its legend takes Mermaid 13.0.0's sizes: 24 px under the
  drawing, a 14 px heading, 12 px rows and 12 px swatches.
- A treemap's view takes in half the outline of its outer cells, and a title keeps Mermaid 13.0.0's distance to the first section.
  A treemap without an area to draw (no rows, all values zero, or sections without leaves) is a small blank canvas with its title.
- Mindmaps take more of Mermaid 13.0.0's colours: under redux and redux-dark the links and the root's outline are the node
  border, not the line colour; the classic themes label branches in `cScaleLabel`, the root in `gitBranchLabel0` (an author's
  own `git0` keeps a label that reads on it) and rule plain nodes in `cScaleInv`. Under neo a plain node has square bottom
  corners and a rounded one the theme's 3 px radius.
- A flowchart subgraph's title stands midway down its band, as Mermaid 13.0.0 draws it, 5 px lower than before; a subgraph narrowed
  to the page width has Mermaid's 0.6 of its padding.
- State composites have Mermaid 13.0.0's shape and sizes: round corners at the top alone, in the theme's radius (12, 5 or 3 px),
  a title band of 28 px (30 in the classic themes), 20 px round their content, and concurrent regions that fill the body, 50 px
  apart, with the divider midway from the title to the foot.
- State composites under neo and neo-dark are filled with the canvas, and every other nested one with `#f0f0f0` or `#404040`,
  with their title band in the node fill, as Mermaid 13.0.0 draws them.
- Timeline boxes in the forest, neutral and base themes are ruled in their own `cScaleInv` colours, not the classic theme's.
- In a requirement diagram where a requirement and an element have one name, `style`, `class` and relations reach the
  requirement only, with one warning that names them, as in Mermaid 13.0.0; a style coloured both.
- JSON, timeline and requirement boxes cast the theme's drop shadow, as Mermaid 13.0.0 draws them; the timeline did so only
  with the colour palettes.
- Sequence diagrams cast the theme's drop shadow in the themes that have one, as Mermaid 13.0.0 draws them: boxes, a frame's
  tag, notes and every participant but the stick figure, in SVG (its filter), PNG and terminal images (unblurred).
  `themeVariables.dropShadow: none` takes it away.
- `themeVariables.fontSize` sets the text size of every type whose text follows it in Mermaid 13.0.0: flowchart, swimlane,
  state, ER, requirement, gitgraph, kanban, timeline, journey, mindmap, architecture, block, ishikawa, railroad and a radar's
  title too, with the sizes and gaps that follow from it. A class diagram in a modern theme draws the size as written, where
  it was an eighth smaller, and a radar's title is 16 px in the classic themes, where it was 14.
- The outline gradient of Mermaid 13.0.0's `neo` and `neo-dark` themes, and of any theme with `useGradient: true`, from
  `gradientStart` to `gradientStop`: flowchart and swimlane nodes and subgraphs, states, composites and state notes, class
  boxes and namespaces, entities, requirements, blocks, mindmap nodes and timeline boxes are stroked with it, in SVG (one
  `linearGradient`), PNG and terminal images alike. A palette slot, a `style` or a `classDef` stroke wins. `neo` timelines
  also take their classic geometry: rounded tops and a rule under each box.
- The palettes of Mermaid 13.0.0's `redux-color` and `redux-dark-color` themes in every graph type: class boxes, entities and
  composite states take their palette slot too, a dark theme's slots are filled in `mainBkg` (also in `dark`), timeline
  boxes and mindmap labels take their colours, and packet, which has no slots there, is drawn plain. The redux and neo
  packets are `#efefef` in black, or the page colour in the primary text colour in a dark theme. As in 13.0.0 a
  slot paints over an authored `mainBkg`, `nodeBorder`, `clusterBkg` or `clusterBorder` in class, ER, flowchart subgraphs
  and swimlanes (the default and dark themes too); a colour the host's own theme sets still wins.
- Full CSS dash arrays: `stroke-dasharray` with any number of lengths and `stroke-dashoffset`, in a `style`, `classDef`
  or `linkStyle`, are drawn in SVG, PNG and terminal images as a browser draws Mermaid 13.0.0's output, in flowchart,
  swimlane, state, class, ER, requirement, block, JSON, treemap and use case (whose actor figure is dashed too). As 13.0.0
  reads them: lengths apart by spaces or commas, at most 32, in its units (`px`, `pt`, `pc`, `in`, `cm`, `mm`, `em`
  at 14 px, `ex` and `ch` at half that, `rem` at 16 px); an odd list is repeated; lengths adding up to nothing, or a
  negative one, draw a solid line, the dotted edge's too; a flowchart `classDef` keeps `\,` as a comma, and a backslash
  anywhere else drops the value. An ER or requirement style keeps its lengths apart too, where Mermaid's parser runs
  them together (`10 3` is 103 there). `%`, `vw` and `vh` lengths are reported as not rendered. A scene keeps a longer pattern beside its points, so
  drawing commands stay the size they were and a solid or one-dash pattern costs nothing more.
- `style`, `classDef` and `linkStyle` take every colour Mermaid 13 draws, with its opacity, in every graph type, and so does
  C4's `UpdateElementStyle`: `#rgba`, `#rrggbbaa`, `rgb()`/`rgba()` and `hsl()`/`hsla()` in both syntaxes, `hwb()`, `lab()`,
  `lch()`, `oklab()`, `oklch()`, `color()`, `color-mix()`, `none`, `transparent` and `currentColor` (black). SVG and PNG draw
  the opacity; terminal text mixes the colour over the cell behind it. A colour only a browser can resolve (`var()`,
  `light-dark()`, `inherit`, system colours) keeps the theme's and warns with `StyleValueDropped`.
- Sequence settings are read as Mermaid 13 reads them: a length may be a quoted number (`"90"`), a blank string is 0 and one
  above 10000 is 10000; `%%{wrap}%%` wraps the texts, as `wrap: true` does. A note now widens the gap it stands in by its
  text, `wrapPadding` and `actorMargin`, so diagrams with a long note beside or over one participant are up to 75 px wider.
  A `null` in the agentflow section is an unset key and no longer warns.
- `font-size` in a `style`, `classDef` or `linkStyle` is read in every graph type (flowchart, swimlane, agentflow, class,
  state, ER, requirement, block and use case): the label, a class's or entity's rows and an edge's label are measured and
  drawn at it and the box is sized to them, in Mermaid 13's units and keywords (`px`, `pt`, `em`, `%`, `larger`, …). A
  declaration Mermaid 13 drops warns: `StylePropertyDropped` (MD390, `STYLE_PROPERTY_DROPPED`) for a property it does not
  know, `StyleValueDropped` (MD391, `STYLE_VALUE_DROPPED`) for a value its property does not take; the rest is drawn. The
  families after the first of a `font-family` list no longer warn, and a `;` that ends a class diagram's style statement is
  no part of its last value.
- Three more of Mermaid 13's config warnings, with its wording: `ConfigUnsafeValue` (MD355, `CONFIG_UNSAFE_VALUE`) for a
  config string that holds `<`, `>` or `url(data:`, `ThemeVariableDropped` (MD356, `THEME_VARIABLE_DROPPED`) for a theme
  variable set to a colour function diagram text may not hold (`color-mix(…)`, `light-dark(…)`, `rgb(255 0 0 / 50%)`),
  both at the value, which is now ignored as Mermaid ignores it; and `ArchitectureSettingsIgnored` (MD357,
  `ARCHITECTURE_SETTINGS_IGNORED`), once per architecture diagram, naming the fcose settings, `fontSize` and `useWidth`
  its section sets. Unknown and removed keys under the items of a flow list are warned about too, with Mermaid's index
  paths (`flowchart.0.bogus`). The unsafe-value rule reaches the strings that become text, CSS or a URL of the drawing,
  so a `MermaidSettings` font family or theme variable with `<` or `>` is dropped too, since the builders write their
  settings as front matter. One key is deliberately kept where Mermaid 13 drops it: a `treemap.valueFormat` that is a
  valid d3-format specifier, where `<` and `>` are alignment characters (`>8`, `*<10`), still formats.
- Agentflow draws closer to Mermaid 13.0.0: a collapsed flow is Mermaid's card (8 px round its title, at least 80 px wide,
  a dashed rule and three dots) and is laid out before the nodes; a reference document is 8 px wider; blank lines and
  breaks at the end of a label are not drawn; `borderColorArray` and `bkgColorArray` take a string of colours; palette
  slots follow the drawn nesting; `flowContainerStroke` paints a card's rule alone, not frames; and a refused `click`
  link warns `UrlRefused` (`URL_REFUSED`). A statement the text ends in is reported before the text's last newlines.
- Agentflow: a `nodeSpacing` or `rankSpacing` of 0 is a spacing of 0, as in Mermaid 13, and no longer the default of 50.
- Agentflow reads `agentflow.curve`, then the top-level `curve`, and no longer `flowchart.curve`, as Mermaid 13 does; a
  `step` or `rounded` curve keeps the right-angle route. Event modeling reads `eventmodeling.curve` and `curve`: relations
  are drawn with Mermaid's route path (`step`, `stepBefore`, `stepAfter`, `linear`, `rounded` and the d3 curves) and stop
  at the head's base.
- Railroad reads `railroad.fontSize` and `railroad.fontFamily` over the theme's. A flowchart reads the top-level
  `markdownAutoWrap`: `false` breaks a markdown label only where its source does, in pixels and in text.
- A tree view reads `treeView.defaultIconPack`: an icon named without a pack, other than Mermaid's own `file` and
  `folder`, is asked of the host's icon resolver as `pack:name`, the name Mermaid 13 looks it up by.
- Railroad reads its eleven config colour keys (`railroad.terminalFill`, `terminalStroke`, `terminalTextColor`,
  `nonTerminalFill`, `nonTerminalStroke`, `nonTerminalTextColor`, `lineColor`, `markerFill`, `specialFill`,
  `specialStroke`, `ruleNameColor`), each over the `railroad*` theme variable it names.
- `PixelLayoutOptions.Culture`: an opt-in culture for the dates and numbers a drawing shows. Gantt axes take its month
  and day names, `%x`, `%X`, `%c`, `%p`, and its separators for a typed `/` or `:`; xychart ticks and data labels, pie,
  sankey, treemap, radar and quadrant values take its decimal and grouping marks (treemap's d3 `valueFormat` is honoured,
  with the culture's marks). Unset, every output writes what Mermaid 13 writes, whatever the machine's culture.
  Parsing never depends on it.
- A `culture` parameter on the text calls, `MermaidDiagram.Parse`, `TryParse` and `Render` and `MermaidBuilder.ToText`:
  text output writes dates and numbers as SVG and PNG do under `PixelLayoutOptions.Culture`, embedded diagrams included.
  `PixelLayoutOptions.Culture` also reaches the cell layout under `LayoutMode.Cells` and `ToTerminal`.
- `ChartOptions.Culture` for the chart API's tick, value and date labels; unset, they keep the current culture.
- A `now` parameter after `culture` on the text calls, `MermaidDiagram.Parse`, `TryParse` and `Render` and
  `MermaidBuilder.ToText`: the time the drawing reads as now, as `PixelLayoutOptions.GanttNow` is for SVG and PNG. A Gantt
  chart's today row and the year, month and day a `dateFormat` leaves out take it, embedded diagrams included; unset, the
  local clock. `GanttNow` also reaches the cell layout under `LayoutMode.Cells`. The library reads the clock nowhere else.
- ZenUML text output (`ToText`, both charsets). Mermaid 13 draws ZenUML as
  text over its own ZenUML cell layout with the sequence diagram's
  conventions; Diagramma draws it through the sequence diagram's cell layout
  with Mermaid's cell labels: flat message numbers (`1. call()`, none on an
  assignment's implicit return, which is labelled with the variable alone),
  `@annotator` and `<<stereotype>>` over a participant's name, the implicit
  caller as a dot, creations as `new Type(args)`, fragments headed
  `alt [cond]` with sections `[else]` and `[catch e]`, comments, references
  and dividers. A participant group is a box round its members' columns under
  its label, and a created participant is headed at its creation row. An
  emoji shortcode (`[rocket]`, `[a, b]`, `[:name:]`) is drawn as its emoji in
  every label, from ZenUML's built-in table as Mermaid 13 draws it; it was
  written as typed. A guard of more than one line stays inside its frame, a
  deliberate difference.
  `tools/mermaid-comparison/text-meaning.mjs` compares every type's text with
  Mermaid 13's text of the same corpus case (letters and digits, and order
  for sequence and ZenUML); ZenUML says the same in 738 of 752 cases. Each
  type's differences are reviewed and the reason recorded in
  `mermaid13-text-meaning.json`.

- Cynefin, ishikawa, railroad, venn and wardley text output (`ToText`, both
  charsets), ported from Mermaid 13's `ascii` renderers. Cynefin draws its
  five domains as boxes with the transitions below; ishikawa an outline of
  causes under the boxed effect; railroad the pixel layout again on cell
  lengths, with branches joining in tees, rounded turns, rounded terminals,
  square nonterminals and dotted specials; venn a table of regions with a
  mark under each set, the size (a default one so marked) and the texts;
  wardley a plot with each mark numbered in the cell its place rounds to,
  links and evolutions drawn to it, then a key, the stages and a row per
  link, evolution and pipeline. Mermaid lays the charsets out apart (an
  ASCII arrow `->` is wider than `→`), so each charset has its own drawing.
  What text cannot show warns `AsciiDropped` as Mermaid does: accTitle and
  accDescr, label formatting, a label's `<a href>` (written as plain text),
  venn styles, wardley label offsets and railroad px lengths. Every corpus
  case of the five says the same as Mermaid 13's text (cynefin 135/135,
  ishikawa 105/105, railroad 206/206, venn 176/176, wardley 130/130).

- Text output (`ToText`, both charsets) for six more types Mermaid 13 draws
  as text: agentflow (its own model: metadata read, a collapsed flow one
  card marked `+` standing in for what it holds, an edge to a hidden node
  redirected to the card), event modeling (frames stacked as boxes, each
  relation on a rail at the left, crossings `╪`), info (the one line
  `v<version>`, Diagramma's own version, as its SVG writes it), JSON and
  YAML (the SVG's boxes as key/value tables, a nested value summarised in
  its row and drawn as its own box), treeview (the `tree(1)` outline with
  the description column and the highlight gutter `▶`) and use case (the
  graph with each actor as Mermaid's three-line figure and its label under
  it, notes on dotted lines, boundaries as frames). The use case and JSON
  pixel lowerings share their reading with the text path; SVG and PNG
  output is byte-identical. Against Mermaid 13's text of the same corpus
  cases: agentflow 1,628 of 1,628, event modeling 249 of 249, use case
  182 of 183, JSON 59 of 61, treeview 238 of 242; info differs only in the
  version. In ASCII an event model's crossing is `=` where Mermaid writes
  `#`.

- Built-in Trebuchet MS, Verdana and Recursive metrics:
  `LabelFontKind.Trebuchet`, `Verdana` and `Recursive`, measured with the
  tables Mermaid 13 publishes as `mermaid/fonts/*.json` (MIT), regular and
  bold advances for ASCII and Latin-1, past them Mermaid's rule (a wide
  character 1 em, a zero-width one nothing, the rest the face's mean a–z
  advance), and each face's line height (1.161, 1.215 and 1.2 em).
  `LabelFont.TrebuchetFamily`, `VerdanaFamily` and `RecursiveFamily` name
  them in SVG. `tools/mermaid-comparison/font-tables.mjs` generates
  `LabelFontTables.Generated.cs` from the JSON; widths match Mermaid's table
  measurer to the thousandth of a pixel. Measuring allocates nothing.

- `DiagnosticFormatter`, Mermaid 13's code frame (`formatDiagnostic`,
  core/src/parser-kit/format.ts): `Error at line L, column C: message`, the
  source line behind a gutter, a caret run under the span (at least one, cut
  at the line's end, tabs shown as spaces, UTF-16 columns, `\r\n`, `\n` and a
  lone `\r` as line ends, a zero-width span at the end moved back to the last
  line with text), then each related location as a `Note`. It writes into an
  `IBufferWriter<char>` or a `Span<char>` without allocating, or returns a
  string; `GetPosition` gives Mermaid's 1-based line and column. Tested byte
  for byte against Mermaid 13's frames (`code-frames.mjs`).
- A control character of the source (ESC, U+009B, DEL …) no longer reaches a terminal through a diagnostic, a code frame, a
  `MermaidException` or a builder's exception: each is one visible character there (`␛`, `␡`, or U+FFFD), and so are a line break in
  a quoted name, U+2028, U+2029, BiDi controls and blanks of no width. Columns and spans stay. `AccessibleTitle` and
  `AccessibleDescription` lose theirs, under every profile; an SVG keeps those that XML may hold in its `<title>` and `<desc>`, as
  Mermaid 13 does. Drawings, as text and as images, had none.
- `Diagnostic.MermaidCode` and `DiagnosticCode.ToMermaidCode()`: Mermaid 13's
  code for 73 of our 152 codes (`UNEXPECTED`, `UNCLOSED_STRING`,
  `UNSUPPORTED_DIAGRAM`, `EDGE_LIMIT`, `NODE_LIMIT`, `DEPTH_LIMIT`,
  `SOURCE_LIMIT`, `OUTPUT_LIMIT`, the `GRID_*`, `ASCII_*` and `CONFIG_*` codes,
  `HTML_NOT_RENDERED` and the rest), null where Mermaid has none.
  `diagnostic-codes.mjs` generates the map from the doc comments and checks
  each name against the 338 codes Mermaid 13 raises.
  `DiagnosticCode.IsLimit()` and `ToMermaidErrorCode()` give the
  `MermaidError` code a failure has: `LIMIT` for every breached limit,
  `SYNTAX`, `SEMANTIC`, `UNSUPPORTED_DIAGRAM` or `UNSUPPORTED_FORMAT`.
- `HtmlNotRendered` (MD348), Mermaid 13's `HTML_NOT_RENDERED`, with its
  message: once per render, at the first label that holds an HTML tag SVG and
  PNG output do not draw (`div`, `table`, `span`, `p`, `code` and the rest of
  Mermaid's list, or `<img>`), which is shown as written. Tags the SVG text
  draws (`b`, `i`, `u`, `s`, `sub`, `sup`, `br`, `a` and their aliases), a
  bare mixed-case `<Table>` (a generic type), escaped, entity-encoded, code
  and math text do not warn; text output does not warn. Code 319
  (`HtmlDropped`, per label) stays retired.
- `MarkdownNotRead` (MD349), Mermaid 13's `MARKDOWN_NOT_READ`, with its
  message: once per render, in SVG, PNG and text output, at the first plain
  label (no `"`…`"` markdown string, no `markdownAlwaysOn`) that holds an
  emphasis pair (`**b**`, `__b__`, `*i*`, `_i_`) or a markdown link whose
  destination is a URL, path, file name or anchor, as `hasMarkdown` reads
  them: `snake_case`, `__init__.py`, `2*3*4`, a list item such as a class
  member's `- String id`, `see [1](2)`, code and math spans are text.
- `CallbackIgnored` (MD350), Mermaid 13's `CALLBACK_IGNORED`, with each
  type's message: a flowchart (and graph and swimlane), class or gantt
  diagram that binds a callback (`click A callback`, `click A call f()`,
  class `callback A "f"`, gantt `click t call f()`) warns once at parse, at
  the first one; a class callback counts only on a declared class. The
  library never runs callbacks: they stay `SceneCallback`s for the host.
  Agentflow warns it too, once, at the first callback, with the flowchart
  message (Mermaid's agentflow parser is the flow parser), the later
  callbacks as related spans.
- Config key warnings from Mermaid 13's key schema, with its messages, at
  the key, in front matter `config` and in `init`/`initialize` directives:
  `ConfigUnknownKey` (MD351, `CONFIG_UNKNOWN_KEY`), `ConfigRemovedKey`
  (MD352, `CONFIG_REMOVED_KEY`: `themeCSS`, `htmlLabels`, `dompurifyConfig`,
  `journey`/`timeline.sectionFills`), `ConfigSecureKey` (MD353,
  `CONFIG_SECURE_KEY`: `securityLevel`, `maxEdges`, `maxTextSize`, `secure`,
  `idPrefix`, `imageLabels` and the rest of the integrator-only keys) and
  `LookRemoved` (MD354, `LOOK_REMOVED`, once per diagram, naming the
  hand-drawn plugin). Each key warns once per source; theme variables are
  free; a `null` value is dropped without a warning, as in Mermaid. The
  `grid` and `tidyTree` sections are known, since both engines are built in.
- `PixelLayoutOptions.ImageLabels`, Mermaid 13's integrator-only
  `imageLabels` (off; diagram text cannot turn it on). Off, an `<img>` is
  shown as written with `HtmlNotRendered`, as in Mermaid; on, a markdown
  image in a plain label counts toward `MarkdownNotRead`, and labels draw
  images as `core/src/text/image-label.ts` does: an `<img src width height
  alt title>` in any label, and a markdown `![alt](url "title")` where
  markdown is read, is an image box inline with the text, sized by
  `width`/`height` (`40` or `40px`; one side alone makes a square, none a
  5 em one; above 4000 is not read), on a line that grows to hold it with
  the text centered. SVG writes `<image href preserveAspectRatio="xMidYMid
  meet">` with the alt text as `aria-label` and the title as `<title>`; PNG
  draws the `ImageResolver`'s pixels for the URL fitted in the box, and
  nothing when it has none; the library never fetches a URL. Text output
  (cells) shows the alt text, or the image as written, with one
  `AsciiDropped`. URLs follow Mermaid's `checkImageUrl`: http, https,
  relative, and `data:image` png, jpeg, gif or webp (never SVG), checked on
  the raw and the decoded form with the entities, controls and escapes that
  could hide a scheme taken off; `SvgOptions.RelativeLinksOnly` (Mermaid's
  `stricter`) keeps only relative and `data:image` ones. A refused URL never
  reaches the resolver; its alt text is drawn. An `<img>` no longer warns
  `HtmlNotRendered`. ZenUML labels show an image as its alt text (its
  layout measures and draws runs as text).
- `UrlRefused` (MD360), Mermaid 13's `URL_REFUSED`, with its message naming
  the URL: an image label whose URL is refused.
- Wardley's drawn texts (names, link labels, notes, annotations, stages,
  title) warn `MarkdownNotRead` as Mermaid's label rule does.
  image in a plain label counts toward `MarkdownNotRead`. Drawing the images
  is not done yet, so an `<img>` is still shown as written and warns.
- `SceneLink.TryGetSafeUrl(relativeOnly, out url)` gives a host the URL as
  the SVG export writes it, or false when Mermaid 13's link checks drop it.
  `ScenePart.Link.Url` stays as written and can be `javascript:…`; a host
  building HTML, an OSC 8 hyperlink or a click handler takes the checked URL.
- Class namespaces, ER groups and state composites read Mermaid 13's
  `groupTitlePosition` (`class.` / `er.` / `state.`, then the top level):
  class and ER titles may sit at the bottom, state titles at the top only;
  `auto` avoids the routes as Mermaid's title ladder does.
#### Parsing

- A parser for every diagram type in Mermaid 13.0.0: flowchart, sequence,
  class, state, entity relationship, requirement, gantt, block, xychart,
  quadrant, pie, radar, packet, treemap, tree view, git graph, architecture,
  info, wardley, cynefin, mindmap, kanban, timeline, journey, sankey, venn,
  C4, railroad (all four notations), ishikawa, ZenUML, JSON/YAML,
  eventmodeling, usecase and agentflow. The lexer rules and grammars follow
  Mermaid 13, so the same sources are accepted and rejected, including bare
  headers, directives cut inside words and labels, and strict JSON in `init`
  directives. Where following Mermaid would change what the author wrote, the
  difference is deliberate and listed in the support matrix.
- Labels decode as Mermaid 13 does: every label is markdown for state,
  requirement, mindmap, ER, kanban and architecture (`markdownAlwaysOn` is
  true for them by default; class opts in with `class.markdownAlwaysOn`),
  elsewhere only a quoted markdown string; `\n` line breaks, label tags and
  links.
- `click` links and tooltips are kept as metadata for flowchart and gantt.
- A syntax tree with source spans, and diagnostics with `MDxxx` codes, for
  editors. Architecture, radar, wardley, usecase, tree view and git graph
  report diagnostics in source order, as Mermaid 13 does, and pie and packet
  errors are reported at the token Mermaid 13 did not expect.

#### SVG, PNG and terminal images

- Baked labels (PNG, sixel, kitty, iTerm2) draw nothing for invisible characters, as a browser does: U+2028 and
  U+2029, spaces, controls and format characters such as the soft hyphen and zero-width joiners, which drew the
  missing-glyph box before. Box Drawing characters (U+2500–U+257F) in a label are drawn as lines from the cell's
  centre, light, heavy, double and diagonal, from the same arms table the text outlines' connectors use, instead of
  the box. SVG and text output are unchanged.
- The `layout` key picks the engine of a graph diagram as Mermaid 13 picks it:
  `dagre` is `layered`, mindmap reads `cose-bilkent` as its own `tree`, and
  `layout: tidy-tree` lays flowchart, agentflow, class, state, ER, requirement,
  usecase, mindmap and JSON out with a port of Mermaid's MIT
  `@mermaid-js/layout-tidy-tree` plugin (van der Ploeg's non-layered tidy tree,
  four directions or two-sided, with groups, stepped routes and label
  placement), built in as if registered. `tidyTree.orientation` is read.
  `elk` and `elk.*` draw with the type's own engine and warn
  `ElkNotInstalled` (MD334), any other name
  `LayoutUnknown` (MD333), and a bad orientation `TidyTreeConfigIgnored`
  (MD336), each with Mermaid's message. Terminal text always lays out layered.
- `swimlane.ignoreCrossLaneEdges: false` ranks nodes over the edges between lanes too, and
  `swimlane.automaticLaneOrdering: true` puts linked lanes beside each other, in Mermaid 13.0.0's order, for
  `swimlane-beta` and any graph type under `layout: swimlane`. `optimizeRanksByCrossings` changes nothing, as there.
- Under `layout: grid`, a large diagram's labels keep clear of its boxes up to the default limits: with thousands of labelled links the
  check ran out of steps, and up to 1,717 of 4,000 labels lay on a box. Where it still does, `GridRouteBudgetExhausted` names the labels.
- Thousands of labelled links between the same two boxes draw in a fraction of the time under `layout: grid` and `tidy-tree` (4,000 under grid:
  1.2 to 1.6 s where it took 4.4 to 8). The drawing is the same.
- `layout: swimlane` and `layout: compass`, the peers of layered any graph
  diagram may pick in Mermaid 13, now lay flowchart, agentflow, class, state,
  ER, requirement, usecase, mindmap and JSON out with those engines.
  `swimlane` makes each top-level group (namespace, composite state,
  boundary, subgraph) a lane beside the others, with loose nodes in a default
  lane before them, and routes with the swimlane router; a flowchart with
  `layout: swimlane` draws the flowchart's own lanes. As in Mermaid, the nodes
  of a lane stand in one column, a group nested in it drawn round its members,
  so nested groups follow each other along the flow; labels are anchored on
  their lines as Mermaid's `anchorLabelsToPolyline` anchors them; and every
  type but flowchart warns `SwimlaneLanesNotDrawn` (MD347), naming the type.
  `compass` places nodes on architecture's grid with sides taken from the
  direction and routes with its compass router.
- `layout` is read from the diagram's own config section too (`flowchart`,
  `class`, `state`, `er`, `requirement`, `usecase`, `json`, `agentflow`,
  `mindmap`, `architecture`; `swimlane` before `flowchart` for swimlane-beta),
  as Mermaid 13 resolves it: within the diagram text (front matter `config`
  and `%%{init}%%` together) a section's `layout` beats the top-level one.
- Architecture lays out with the engine `layout` names, as in Mermaid 13;
  compass stays its own and draws as before. Under `layered` (or `dagre`),
  `tidy-tree` and `grid` the services, junctions and groups are placed by that
  engine and every line is drawn again out of the sides it names, at right
  angles, its ends spread along a side and its label beside it (a port of
  Mermaid's `honourSides`); one `ArchitecturePlacementIgnored` (MD346) warning
  says what the engine does not honour (the sides, `{group}` ends, `align`).
  `swimlane` lays the groups side by side with the swimlane engine and its
  routes, and warns `SwimlaneLanesNotDrawn` (MD347), both with Mermaid's
  messages. At the caps (2,000 services and groups, 4,000 edges) each engine
  draws in at most 1.6 s and 130 MB; past a budget of wall tests the lines
  still leave and enter their sides but stop looking for a way round.
- `layout: grid` lays flowchart, agentflow, class, state, ER, requirement,
  usecase, mindmap and JSON out with a port of Mermaid's MIT
  `@mermaid-js/layout-grid` plugin, built in as if registered: rows and
  columns in document order, each group a grid of its own, `grid.*` settings
  and `grid.placements` (one placement or a list per id), and routes at right
  angles around every box drawn with `grid.curve` and `grid.edgeCornerRadius`.
  Its errors `GridInvalidCoordinate` (MD337), `GridCellAlignmentConflict`
  (MD338) and `GridRouteNotFound` (MD339) and its warnings
  `GridRouteBudgetExhausted` (MD340), `GridRouteThroughLabel` (MD341),
  `GridPlacementUnknownId` (MD342), `GridPlacementExtra` (MD343) and
  `CurveUnknown` (MD344) carry Mermaid's messages. A flowchart's or
  agentflow's own `@{ row, column, horizontalAlign, verticalAlign }` places
  its node or subgraph over `grid.placements`, and is ignored without a
  warning under any other layout; `grid.placements` reads YAML block lists
  (`- row: 1`) as well as flow ones, and names a mindmap node written without
  an id by its text, as Mermaid does. The grid takes at most 1.1 s and the
  tidy tree 0.4 s on one core with generated sources at Mermaid's limits.
- Mindmap lays out with `layout: layered` as any graph, top to bottom.
- Terminal text warns `AsciiDropped` (MD345) when `layout` names an engine
  other than the type's own, with Mermaid 13's message.
- SVG and PNG output, and terminal images in the sixel, kitty and iTerm2
  protocols.
- `SvgOptions.IdPrefix` follows Mermaid 13's `render(id)`: it is the root
  `<svg id>` and prefixes the label mask and gradient ids, so two SVGs inlined
  in one HTML page never share an id. An id that is not a CSS-safe scope
  prefixes them as `p-` and its FNV-1a hash, as Mermaid does. Without it the
  output is as before: no root id and the `diagramma-` prefix.
- `theme: auto` follows the host theme as Mermaid 13's follows
  `prefers-color-scheme`: it draws as `dark` when the theme an output is drawn
  on is dark (`DiagramTheme.IsDark`, or a dark background for a custom theme
  without it), and as `default` otherwise. A static SVG cannot hold Mermaid's
  `@media` block, so the choice is made when the diagram is drawn.
- `SvgOptions.CssVariables` writes a pixel scene for a host page to
  re-theme, as Mermaid 13's default `output.cssVariables` does: a colour
  that is one of the theme's variables is written
  `var(--mermaid-<name>,#rrggbb)` (`background`, `mainBkg`, `nodeBorder`,
  `lineColor`, `nodeTextColor`, `textColor`, `titleColor`, cluster, note,
  actor, activation and gantt task colours, and `pie1`…, `git0`…,
  `cScale0`… for the types that draw with them), the root gets Mermaid's
  `mermaid mermaid-<type>` classes and each part's region its kept class
  (`node`, `cluster`, `edge flowchart-link`, `statediagram-state`,
  `transition`, `statediagram-note`, `relation`, `relationshipLine`,
  `actor`, `note`, `mindmap-node`). Off by default: the static colours are
  Mermaid's `cssVariables: false`, and the default output is unchanged.
- `SvgOptions.DataAst` writes Mermaid 13's `data-ast` ids (`n:A`, `s:one`,
  `e:A>B`, `e:A>B#2`, names percent-encoded as Mermaid does) on a
  transparent region per part. Mermaid writes them by default
  (`output.dataAst`) and calls them experimental; Diagramma draws no element
  per part, so they are opt-in and the default output is unchanged.
- Mermaid 13's themes: the modern default and the named themes, with theme
  tables for gitgraph, pie, radar, treemap, xychart, packet and C4 as
  Mermaid 13 has them.
- Gantt tasks are scheduled as Mermaid 13 schedules them: excluded days push a
  task's end out (`ScheduleTask.End` is that end) while the bar is drawn to
  where Mermaid draws it; excluded days are shaded per run, and not at all on
  a chart of 72 months or more. A `dateFormat` without a year, month or day
  takes the missing parts from `PixelLayoutOptions.GanttNow`, never from the
  machine's clock, so parsing is deterministic.
- ER attributes are drawn as Mermaid 13's table: a column each for the type,
  the name, the keys (`PK,FK`) and the comment, with bold and italic markdown
  drawn run by run, and generic types written as Mermaid writes them
  (`List~List~int~~` is `List<List<int>>`).
- Legacy C4 reads the same theme table as c4-beta (`c4RelationColor`,
  `c4EdgeLabelBackground`, `c4EdgeLabelColor`, `c4BoundaryColor`), and C4
  arrowheads take the page's text colour, as Mermaid 13 draws them.

#### Terminal text

- `MermaidDiagram.Parse` and `TryParse` lay a diagram out in character cells
  as Mermaid 13's text output does. `Scene.ToText(CellCharset)` writes it in
  either of Mermaid's two charsets, `CellCharset.Unicode` (the default) or
  `CellCharset.Ascii` (no character above `~` outside label text); the
  source's `ascii.charset` setting picks the default. Also
  `Scene.Charset`, `Scene.AppendTo(builder, fallback, charset)` and
  `MermaidBuilder.ToText(width, charset)`.
- Flowcharts and ER diagrams say what Mermaid 13's text output says on all
  236 of its text goldens (140 flowchart, 96 ER), in both charsets: the same
  nodes, edges with their ends, stroke and label, groups, entity tables and
  cardinality marks. Edges are routed apart, each end on a port of its own;
  thick, dotted, circle and cross edges, hexagons and cylinders use
  Mermaid's text forms; ER relationships end in Mermaid's bar, crow's foot,
  ring and diamond marks (new `EdgeCardinality.Parent`).
- Class relations on cells are drawn as Mermaid 13 draws them: each end's
  marker at its own class (`◇ ◆`, an open triangle, an arrowhead, a
  lollipop's `○`; `O * T > o` in ASCII) on a tee, and each multiplicity one
  blank beside the line past its marker. A lollipop's interface is its name
  alone, and two-way and lollipop relations draw instead of refusing. Under
  the drawing comes Mermaid's key: a line per marker drawn, then each crossing
  of two relations, drawn `×`, by row and column. The class
  `cardinality-past-markers` golden says the same in both charsets.
- Class boxes on cells have Mermaid 13's two compartments, attributes then
  methods, each under a rule and an empty one a blank row;
  `class.hideEmptyMembersBox` leaves the empty ones out. The class goldens'
  boxes are Mermaid's cell for cell. An arrowhead across the flow is `◄ ►`,
  as Mermaid draws it, and a note's line is keyed where it crosses a relation
  (`× (row,col) note0 to Class`).
- Labels wrap as Mermaid's do: flowchart node labels at 15 cells, edge
  labels at 25, between words; each line of a box's label is centred.
- Boxes are sized and placed as Mermaid's text layout does: a flowchart box
  is its own label and four cells wide (a decision is a box with `◇`
  corners), an ER box takes its own columns, and both are placed by
  Brandes–Köpf with each label on a run of its own. A self-loop goes round
  its box, below it across an LR or RL graph and right of it down a TB or BT
  one.
- Class, requirement, state, mindmap, journey, timeline, C4 and architecture
  drawings are sized and placed the same way, each box its own size. A class
  or requirement box is Mermaid's: its name centred over the rule (a
  requirement's kind and name both above it), its rows a blank in from the
  left. Only a drawing too wide to place falls back to one box size.
- A cell drawing too wide for its columns is first placed again tightly, as
  Mermaid 13 tightens one (a cell less between boxes and between LR ranks),
  and a subgraph, swimlane, namespace or composite state that does not fit
  its share of its parent takes its own placed width when the parent still
  fits round it, as Mermaid lays each group out at its own size. A graph
  with subgraphs gives up its blank margin before it is drawn wider than
  asked. Fewer drawings fall back to one box size.
- A cell drawing with subgraphs that does not fit is laid out again tightly as
  a whole, every subgraph with it, as Mermaid 13 tightens the whole layout; a
  group keeps its one cell of padding, as Mermaid's × 0.6 does on the grid.
  Between the subgraphs at its top level, each gap takes the room of its own
  edge labels, not the widest label's: swimlanes sit closer, as Mermaid's do.
- A cell drawing with subgraphs that fits the columns only by breaking a word
  that the columns could hold is drawn wider instead, placed, with its words
  whole and a `CellsTooWide` warning, as Mermaid 13 draws it too wide. A word
  wider than all the columns still breaks, as Mermaid wraps it.
- Concurrent state regions are drawn as Mermaid 13's text output draws them:
  no frame round each region, and a dashed divider (`┆`, `:` in ASCII) half
  way between two, from the composite's title to its bottom.
- Mindmap, journey and timeline cell drawings are Mermaid 13's text: an outline
  of the mindmap's labels under their parents (shapes, icons and classes left
  out), a row per journey task with its score marks and actors under its
  section's name, and a timeline's periods as columns or rows with their events
  on branches. A text drawing wider than `width` is drawn whole with a
  `CellsTooWide` warning, as Mermaid warns. A class's annotation is on its own
  line above its name.
- A diagram wider than `width` is never cropped. As Mermaid does, an LR or RL
  graph first turns TB when `width` is under 80 columns; what still does not
  fit is drawn at its own width with a `CellsTooWide` (MD329) warning. A
  drawing that would need more than 240 columns reports `DrawingTooLarge`
  (MD330), and a source over 32,768 characters `SourceTooLarge`; see
  [docs/guide/limits-and-security.md](../../guide/limits-and-security.md).
- `StraightRoutes` (MD331) warns when an edge had to be drawn on a straight
  route because the router found none within its budget.

#### Builders

- Fluent builders for flowchart, sequence, class, state, entity
  relationship, gantt, pie and xychart diagrams, all in one style, starting
  at `MermaidDiagram.Flowchart()`, `Sequence()`, `ClassDiagram()`,
  `StateDiagram()`, `EntityDiagram()`, `Gantt()`, `PieChart()` and
  `XyChart()`; see [docs/guide/builders.md](../../guide/builders.md).
- Elements are known by name, can come from a collection, and containers can
  be continued at any time. Every Mermaid 13 flowchart shape, and styles for
  nodes, subgraphs and edges.
- Every builder writes Mermaid source (`ToMermaid()`, `WriteTo(...)`) and
  draws it: `ToSvg`, `ToPng`, `ToTerminal`, `Arrange` and `ToText`, taking
  `(theme, width, [protocol,] layout)` and Mermaid's theme when none is given.
- `MermaidSettings` (theme, theme variables, font family and size, curve) is
  an optional last argument of every entry point and of `.Settings()`, written
  as `config` front matter so mermaid.js shows the same look.
- `MermaidTheme` has every Mermaid 13 theme: `Classic`, `ClassicDark`,
  `Auto`, `Redux`, `ReduxColor`, `ReduxDark`, `ReduxDarkColor`, `Neo` and
  `NeoDark` besides the first five, and `MermaidCurve.Rounded` is Mermaid
  13's flowchart default; each is written as Mermaid names it and reads back.
- `Link` on flowchart, class, state, gantt and sequence builders, with a
  tooltip and target where Mermaid has them. A URL that is not http, https,
  mailto or relative is written as `about:blank`.

#### Package

- MIT licence, NuGet metadata with Source Link and symbols, trimming and
  Native AOT compatible, and a public API baseline.
- Third-party notices are packed: `LICENSE.Mermaid.txt`, `LICENSE.Pele.txt`,
  `LICENSE.ThirdParty.txt`, `LICENSE.Liberation.txt`, `LICENSE.SvgLinks.txt`
  and `LICENSE.Unicode.txt`. `LICENSE.ThirdParty.txt` covers the projects
  Mermaid itself ported code from: d3, non-layered-tidy-tree-layout,
  mermaid-ascii and ZenUML Core.
  `LICENSE.Unicode.txt` covers the grapheme rules and Unicode 17.0.0 tables
  and now carries all three of their notices: Statusline (MIT), Windows
  Terminal (MIT) and the Unicode License v3.

- `SecurityProfile` for hosts that draw untrusted diagram text, on
  `PixelLayoutOptions.Security` and `ImageOptions.Security`: `Standard`
  (the default, the same output as no profile), `Strict` and `Stricter`.
  It can drop links that fail the link check and callbacks from the scene,
  isolate or strip BiDi controls in text, refuse a source over
  `MaxSourceLength` (`SourceTooLong`, MD372) or an arrange past its
  `Deadline` (`DeadlineExceeded`, MD373), ask the image and icon resolvers
  only for checked references or not at all, leave the diagram's own
  configuration unread, keep only relative links, and cap the SVG length
  (`ImageRenderer.TryRenderSvg`) and the raster below 16 megapixels. A
  profile only lowers caps. See `docs/internal/limits.md`.
- The text calls take a `SecurityProfile` too: `security` on `MermaidDiagram.Render`, `Parse`, `TryParse` and `MermaidBuilder.ToText`.
  Its source length (checked before the source is copied or read), deadline, search steps, BiDi policy and `HonourDiagramConfig` hold
  for text as for `Arrange`. A scene keeps the profile it was laid out under, and what writes it applies the stricter of that and its
  own, limit by limit. `docs/internal/limits.md` has a table of which limits hold for which call.
- Text output isolates a label that holds a BiDi control (FSI … PDI, no columns), so it cannot reorder the rest of its row; one could turn a
  whole row round before. `BidiPolicy.Default`, the new first member, is this for text and "as written" for SVG; `BidiPolicy.Keep`
  passes controls through in text too. Text without such controls, Arabic and Hebrew included, is unchanged.
- With `charset: ascii`, a border before a label that begins with a BiDi control is `|`; it stayed `│`.
- A sequence or ZenUML text drawing has up to 2,048 rows and 262,144 cells; it was refused past 512 rows or 65,536 cells
  (`DrawingTooLarge`).
- A graph's text drawing (flowchart, agentflow, class, state, ER, requirement, use case, C4, JSON) has up to 512 columns, 2,048 rows and
  262,144 cells; it was refused past 240 columns, 512 rows or 65,536 cells, a use case of ten with links back to the first among them. What
  fitted before is drawn as before. The limit is asked of the drawing, no longer of the larger canvas it is planned on, and a refusal says
  how many rows, columns or cells it is over. A `SecurityProfile` with a `Deadline` keeps the smaller limit, and so do the other types.
- A `MermaidDocument` that one layout or render refused (a budget, a profile's source length or deadline, a size limit) draws again under a
  larger budget, a looser profile, another width or as another output.
- The key under a class drawing past the size limit of the other types lists 2,048 crossings and counts the rest (`× 99339 more`).
- Class and ER diagrams with many multiplicities draw quicker: the place of each is looked for among what is near it, not in the whole
  drawing. A class diagram of 100 classes and 433 links with 866 multiplicities under `layout: grid` arranges in 0.8 s where it took 9.5, with
  the same bytes.
- A text render no longer routes the same placement of its boxes again when it tries another width or frame, so that large graphs draw
  within the search steps.
- A text drawing of a graph is no longer refused because a link finds no way past the boxes and the other links, or because the search
  steps are gone: such a link takes a plain route, which runs behind the boxes, labels and arrowheads in its way and hides none, and one
  `StraightRoutes` (MD331) warning counts them. A swimlane whose 61 boxes are all linked to one another draws so; 8 were refused.
- Large text graphs draw quicker and with more of their links routed: a search gives up a link that is shut in without looking all over the
  drawing, no link takes more than its share of the steps, and no layout is tried once they are gone. A swimlane of 28 boxes and 115 links
  has 10 plain links where it had 97, and a flowchart of 74 boxes in nested subgraphs has all 145 links routed where 72 were plain.
- A box in a text drawing has a port for each of its links across a subgraph's frame too, where the drawing still fits its width: a box
  linked to more than ten in other lanes was refused, and now to 97.
- A subgraph's title that the links leave no room in its top border goes in its bottom border, or on a free row inside, where the text
  drawing was refused before. Only a drawing with plain links that has no such place either shortens a title, with `…`.
- `DiagnosticCode.InvalidMenuData` (MD374, Mermaid 13's `SEQUENCE_MENU_DATA`):
  a warning where the text of a sequence `links` or `properties` statement is
  not JSON (`JSON.parse`'s strict reading: no single quotes, unquoted keys or
  trailing commas), as Mermaid 13 warns before it leaves the statement out of
  the participant's menu. Menus draw nothing, as in Mermaid 13's SVG; each
  statement stays a `Setting` a host can read.
### Changed

- `PixelLayoutOptions.Theme` is `DiagramTheme.Mermaid13` unless it is set, so `MermaidDiagram.Arrange(source)` draws as Mermaid 13 does. It was null: light lines without a background, for a dark terminal. `Theme = null` still asks for those, in the builders' `layout` too.
- A `c4-beta` page ends at what is drawn, as in Mermaid 13.0.0: a boundary with a relation to itself no longer leaves blank room at its
  other side.
- `c4-beta` is drawn with Mermaid 13.0.0's margin of 10 (8 before) and cards at least 216 px wide with 20 px of padding
  (160 and 16 before); a host's own margin and the `c4` keys still win.
- A state diagram's fork and join bars have square corners, as in Mermaid 13.0.0; a flowchart's keep their 2 px ones.
- A link in a label, `[text](url "title")` where markdown is read or `<a href>`,
  is a link: SVG writes Mermaid 13's underlined `<a>` with its target and
  title, PNG underlines the text, and terminal text shows the text. Before, it
  was plain text everywhere. URLs are checked as a click statement's are
  (http, https, mailto and relative), a refused one draws its text with a
  `UrlRefused` warning, and `SecurityProfile.Links`, `RelativeLinksOnly` and
  `DisableInteractions` apply. Inside a linked node the text is plain, with the
  new `DiagnosticCode.NestedLink`; a text drawing warns `AsciiDropped` once.
  A `target` that is not a browser's own draws the link without it and warns
  the new `DiagnosticCode.LinkTargetDropped`. A linked image is in its link.
- Block, cynefin, ishikawa, quadrant, treeview, venn and wardley labels draw
  their tags (`<b>`, `<i>`, `<a href>`…), markdown strings and, with
  `markdownAlwaysOn`, markdown, as Mermaid 13 does; before, the marks were
  dropped or shown as written. With `ImageLabels` on, their images are drawn.
- Sankey text is Mermaid 13's network (diagram-sankey `ascii/network.ts`):
  a rail per node, in layer order, headed by its name and total (rounded to
  two decimals, with `prefix` and `suffix`; `showValues: false` leaves the
  total off); then a row per flow from its source's rail to its target's,
  with its value on it. A name or value too wide for the asked width is
  keyed `N1`/`L1` and listed below. It was the band chart with only the
  node totals listed, so no flow's value was written. A network wider than
  240 columns even keyed is still drawn as the band chart, so a column of
  thousands of nodes draws. SVG and PNG are unchanged.
- A style never costs a text drawing, as in Mermaid 13's text output. A `style`, `classDef` or `class` that text cannot
  read (an unknown property such as `background`, `stroke-dasharray`, a colour it cannot parse, a class name it cannot
  hold) keeps the declarations it can read and warns `AsciiDropped` once (`Text output has no colours and styles
  (style, classDef, linkStyle); dropped.`, with each type's own wording) in flowchart, block, class, ER, state and
  requirement text; it was an `InvalidStyle` error and no drawing. C4 text draws `UpdateElementStyle` (a colour it
  cannot read dropped with a warning, a key it does not use noted) and `UpdateRelStyle` (its colours and label offsets
  dropped with Mermaid 13's warnings), and ignores `UpdateLayoutConfig` with a note; each was a `NotRendered` error. A
  flowchart node's `icon` or `img` is dropped with `AsciiDropped` and its label kept, and its image keys, a grid
  placement (`row`, `column`, `horizontalAlign`, `verticalAlign`) or a key Mermaid does not define are noted
  (`UnsupportedAttribute` before). Kanban text ignores a key Mermaid does not define and a column's metadata other
  than its label, drops an `icon` with `AsciiDropped`, and draws a card whose priority it does not know with an
  `InvalidValue` warning and no priority mark (each refused before). The shared style parser and the SVG and PNG
  output are unchanged. Text meaning: 67 more corpus cases drawn and compared; 5 new known differences, each where
  Diagramma writes more (kanban `key: value`, the ruling; C4 relation labels Mermaid 13 cuts short).
- Bold text in the default sans face is measured with Arimo's bold advances
  for ASCII and Latin-1, the bold half of the Arimo row Mermaid 13 measures
  with (core/src/text/metrics.ts, table.ts), where it was 1.1 times the
  regular width; past Latin-1 a one-cell glyph keeps the embedded face's
  advance, 10% wider, and a wide one is 1 em at either weight. Bold digits
  measure as regular ones, capitals 2% and lower case 12% wider on average, so
  labels move by a pixel or two: a gitgraph branch box is Mermaid's 66.68 px across
  for `main` (it was 67.37), a railroad diagram 534.22 px wide as in 13.0.0
  (537), the default mindmap 666 (667). Gitgraph's branch names on the
  redux themes measure with Recursive's bold advances, which are its regular
  ones, as Mermaid 13's table has them (they were 1.1 times).
  `tools/mermaid-comparison/font-tables.mjs` generates the table from the
  installed 13.0.0 package.

- Internals: SVG, PNG, sixel, kitty and iTerm2 share more of one path. The terminal protocols are chosen in one place
  for `ImageRenderer` and `FrameRenderer`; the encoders share their number, text and base64 writing, one growing
  buffer and one stream shell; the cell rasterizer and the cell geometry share their border, arrow and divider rules;
  dash defaults, the cell font size, palette lookup, the raster limit and cubic curve points each have one definition.
  Output is byte for byte what it was.
- C4 text output reads a call's arguments by role, as Mermaid 13 does (and as the SVG already did). A named argument
  fills its slot (`$descr`, `$techn`, `$type`); a sprite, `$tags` and `$link` have no place in the drawing and are
  left out with an `Info` `NotRendered` (the element or relation was refused: a named argument, or a fourth one on a
  person or a system, was a `NotRendered` error). A boundary is captioned with its written type or its macro's:
  `[system]`, `[ENTERPRISE]`, `[SYSTEM]`, `[CONTAINER]`, `[node]` (it was the macro's name: `[System Boundary]`,
  `[Deployment Node]`), and a deployment node's third argument is its type. 325 of 327 corpus cases now say the same
  as Mermaid 13's text (187 of 257 before; 70 more are drawn).
- ZenUML text output boxes participant groups and heads a created participant at its creation, as Mermaid 13 does. A
  `group` is a box round its members' columns from the top of the drawing to its bottom, its label centred on top (the
  columns widen for a long label; a message that leaves the group joins its side); it was not drawn and warned
  `NotRendered`. A participant belongs to the group that declared it last, and a nested group stands beside the outer
  one. A participant's first `new` draws its header at the end of that message with the lifeline under it, and a
  creation with no block and no result has no activation; a participant a message or a note reached before its
  creation keeps its header on top. A lifeline's single row between two notes or activations is drawn (it was left
  out, in sequence diagrams too). 718 of 749 corpus cases now say the same as Mermaid 13's text (671 before).
- Git graph text output is Mermaid 13's drawing: the commits numbered along the time axis, each a mark on its branch's
  lane (`● ○ ◆ ◎ ★`, in ASCII `o O * M P`: normal, reverse, highlight, merge, cherry-pick), a rail from each parent to
  its commit on the first free track under the lanes (`╪`, `#` where two cross), and a key of the lanes (in `TB` and
  `BT`) and of the commits: number, id, tags in brackets, and what a merge or a cherry-pick joins. A commit's mark and a
  branch's name keep the branch's colour in the cell scene, and the cell rasters draw `◎` and `★`. Lanes are ordered as
  Mermaid orders them (a branch without `order:` has order 0), the title is centred over the drawing, a graph with no
  commit names its branches instead of failing with `EmptyDiagram`, a repeated commit id draws its latest commit, and the
  drawing is no longer squeezed into the width asked for (wider than asked warns `CellsTooWide`, up to 240 columns). The
  cell scene has no shapes or links. A crossing `╪` is stroked in the cell rasters, and a rail runs into its commit's
  mark there (it stopped half a cell short; a line into any one-glyph mark, such as a railroad's end `●`, now does the
  same). SVG and PNG are unchanged.
- Quadrant text output is Mermaid 13's drawing: the title and the upper end of the y axis over a frame of four boxes,
  each with its name (`Q1`–`Q4` where it has none; a name wider than its box is written below the frame), the lower end
  of the y axis and the two ends of the x axis under the frame, and each point as a number in the frame with a key
  below (`1  Campaign A (0.3, 0.6)`, the coordinates as written; points of one cell share a number). An arrow with
  nothing after it is `⟶` on the start label, `-->` in ASCII. It was a 100-column plot of shaded boxes and circles
  with an `x:`/`y:`/`Q1 (top right):` legend. Each number keeps its point's colour in the cell scene, in ANSI text and
  in the cell rasters; the quadrants are no longer shaded and the cell scene has no shapes. The front matter title is
  drawn where Mermaid draws it. A styled or classed point is drawn too (it failed with `NotRendered`): its number takes
  its `color`, and its radius and stroke, which text cannot draw, warn `AsciiDropped` once, as does a class no point
  uses. SVG and PNG are unchanged.
- The cell rasters join the corners, tees and crossings of a text drawing's frame (`┌ ┐ ┘ ┬ ┴ ┤ ┼`): a gantt axis's
  ticks and a quadrant's frame were drawn with gaps. Rounded corners (`╭ ╮ ╰ ╯`) join as the square ones do: a railroad
  terminal's box and its track's turns were drawn with a gap at every corner.
- Xychart text output is Mermaid 13's drawing: a plot of at most 60 by 20 cells with the value ticks (d3's, as the SVG
  writes them) down the left and the categories or the numeric positions below, the title and the axis titles as rows,
  one mark per cell (`█▓▒▤` for the first four bar plots, `●◆▲■` for the first four lines, a letter after that, `·` along
  a line; `#%&=`, `o*^@` and `.` in ASCII), a legend row per plot with a line's point labels under it, and a note for
  each cell that two marks share (`×`, `X` in ASCII) or a tick that had no room. It was a chart drawn in cell-sized
  pixels with numbered ends. Plots of unequal length, or shorter than the categories, are drawn (they were
  `InvalidSeries`), a line's point labels are listed (they were `UnsupportedAttribute`), and a narrow width is drawn
  with a three-column plot (it was `LayoutFailed`); `xyChart.showTitle` and the axes' `showLabel` and `showTitle` apply
  to the text. Each mark keeps its series colour in the cell scene, in ANSI text and in the cell rasters. The numbers
  follow the host culture option only. Eight plots and 64 points or categories remain the most the text draws
  (`TooManyNodes`). SVG and PNG are unchanged.
- The cell rasters draw the block elements `█`, `▓`, `▒` and `▤` (a text chart's bars; an architecture icon) as filled
  or banded cells, where they were an empty box.
- SVG writes a donut's slice, and a radial bar's or gauge's ring, as arc commands (`M … A … L … A … Z`, the path d3's
  arc gives Mermaid's pie) where it wrote a polygon of points along the arc: a two-slice donut is 2.4 KB of SVG where it
  was 12.6 KB, and is drawn in about half the time and a third of the memory. A whole ring is two circles, the inner
  one a hole. PNG, sixel and terminal output, hit areas and part bounds are unchanged, byte for byte.
  or banded cells, and `◆` and `▲` (a gantt milestone, an xychart line's mark) as a filled diamond and triangle, where
  they were an empty box.
- Gantt and radar text bars are drawn in the cell rasters and keep a colour: a gantt bar or milestone its status colour
  (active, then done, then critical, else the plain task's), a radar table's bar its curve's. The cell scene carries the
  colour on the bar's cells, so ANSI text and the cell PNG and SVG show it; the characters written are the same. The
  bars had been left out of the cell rasters since those drawings became Mermaid 13's.
- SVG writes a cylinder (a flowchart's and a block's database, a sequence diagram's database actor, C4's `SystemDb`
  and its queue) and a Venn set's circle as arc commands, the kind of path Mermaid 13 writes them as, where it wrote a
  polygon of points along the caps: `M … A … L … A … Z` for a cylinder, two half turns for a circle. Over the
  conformance corpus C4's SVG is 45% shorter, Venn's 66% and sequence's 14%; a C4 diagram with a database and a queue
  is drawn to SVG in about half the time. PNG, sixel and terminal output, hit areas and part bounds are unchanged,
  byte for byte.
- Gantt text output is Mermaid 13's drawing: the axis writes Mermaid's tick dates in the `axisFormat` (default
  `%Y-%m-%d`, or `gantt.axisFormat`) over a rule; each task is one row with its status tags in brackets after the label
  (`[active]`, `[done, critical]`, `[milestone]`, `[vertical]`), its bar on a scale of at most 64 cells (`█`, `◆` for a
  milestone, `│` for a `vert` marker; `#`, `*`, `|` in ASCII) and its scheduled start and end beside it, with the time of
  day where one was written; excluded days and today each get a row below. It was month-day ends of the axis and
  three-row boxes. The dates follow the host culture option only. A chart narrower than 24 columns is drawn (the bars
  go under their labels) rather than refused; the drawing is text, so the cell scene has no shapes (its bars
  are coloured cells). `Scene.Schedule` is unchanged. SVG and PNG are unchanged. A chart with `tickInterval`,
  `weekday`, `weekend`, `includes`, `inclusiveEndDates`, `topAxis`, a styled `todayMarker` or a `click` is drawn as
  Mermaid 13's text draws it (it failed with `NotRendered`): the settings change the ticks, the excluded days and the
  schedule as in SVG, the top axis is not drawn as text, and a click or the today line's style is dropped with an
  `AsciiDropped` warning. A `displayMode compact` chart is still not drawn as text, as Mermaid 13 draws none. A task
  that lasts nothing (an end that is no duration, such as a tag written after a field), one that ends before it starts
  (`until` an earlier task) and one naming an unknown `after` or `until` id (midnight of now, with a
  `GanttUnknownReference` warning) are drawn as Mermaid 13's text draws them, one cell from the start, rather than
  refused with `GanttScheduleUnresolved`; a schedule whose every end is before its earliest start ticks its span in
  reverse. A chart with no tasks is its title alone, or the empty string, as Mermaid 13 writes it (it failed with
  `EmptyDiagram`).
- Architecture text output is Mermaid 13's drawing: each service and group writes its id over its title (a text icon
  over both), routes leave and enter by the sides the edge names and carry their number, and a list below the drawing
  gives each edge's ends and sides (`[1] a.R --> b.L`, `group g.R` for a group's edge) and each junction's position
  (`● j (7,2)`). Items are placed by the compass grid the pixels use, edges between like sides side by side as Mermaid's
  grid places them, and a seeded route that would cross a box, a frame or another line is taken round it by Mermaid's
  repair search (an `ASCII_ROUTE` warning names any it cannot). Edges to and from a group, icons Mermaid's text does not
  draw (dropped with an `AsciiDropped` warning) and a diagram with no items (the empty string; the text has no title)
  are drawn rather than refused with `NotRendered` or `EmptyDiagram`. SVG and PNG are unchanged.
- Small pies and donuts render faster and allocate less (warm, source to SVG string, Linux, one pinned core of a shared
  machine): `bench-pie-10` about 42 → 21 µs and 53.2 → 41.4 KB a render, `pie-medium` about 34 → 29 µs and 54.8 → 48.3 KB.
  A slice's hit area is kept as its ring and worked out only when a hit test or an interaction region asks for it, the
  slice lists and label buffers are sized once, and the SVG writer formats a point's two numbers in one reservation and
  finds the characters it escapes with a vectorised search (about 10% off the SVG stage of every diagram). Output is
  byte-identical.
- Radar text output is Mermaid 13's table: a row per axis, a column per curve, each value as written with a bar of its
  share of the range (ten cells at the maximum, narrower when the table would pass the asked width). It was the polar
  chart with numbered axes. A radar with fewer than three axes, or with no curve, now has a text drawing; its
  high-resolution raster is the table. SVG and PNG are unchanged.
- Sequence text output heads a block as Mermaid 13's text does: the keyword and the guard in brackets (`alt [isWell]`,
  `par` for `par_over`), and a later section by its guard alone (`[isSick]`), where it wrote `else isSick`.
- Sequence and ZenUML text output draws each message's head as Mermaid 13's text does. `->` and `-->` have none, where a `▷`
  was drawn; ZenUML's async message (`A->B: x`) ends in `)`, and an async head to the left is `(`; an arrow into a central
  circle (`A->>()B`) and both heads of `A<<->>A` are drawn, and a self message draws its circles. The sender's end joins its
  lifeline and a receiver without a head does not, so `A->B` and `B->A` still differ. `Scene.Links` says so too: `Directed` is
  false for a message without a head, and `FromArrow` is true for one with a head at its sender.
- Text output draws the lines and ends of relations as Mermaid 13's text does: a C4 relation is a solid line, where it was
  dotted, and `$type="birel"` gives it both heads; a requirement's `contains` is marked `⊕` (`(+)` in ASCII) at what contains,
  with no arrowhead at the other end, where it was `◆` and an arrow; a use case's generalization ends in `▷` (`|>` in ASCII),
  where it was a plain arrowhead; and a block's `--o` and `--x` end in `●` and `✕`, where both were arrowheads. SVG and PNG are
  unchanged.
- Text output reads `treemap.valueFormat` and `treemap.showValues` in a treemap's list, which it ignored, and writes no value for
  an item without one, where it wrote `0`; a written `0` stays.
- Text output writes a title in the diagram in place of the front matter's in packet, pie, treemap, sequence, ZenUML and C4, as
  the SVG and Mermaid 13 do. It wrote both.
- Text output, as Mermaid 13's text has it: a sequence participant's name of one line stands level with the second line of one of
  two; a message to its own sender has its label right of the lifeline, and the drawing widens for it, where it stood at the
  left edge and could break inside a word; a sankey name's tags and entities are read; a tree view's names and descriptions are
  written as treeView input, tags included; and a ZenUML creation names the type it was written with, not its participant.
- Text output wraps sequence names, messages and notes under `wrap`, `sequence.wrap`, `%%{wrap}%%` and `wrap:`, and keeps them on
  one line under `nowrap:`, as Mermaid 13's text does, at `sequence.width` in cells of 8 px and at 19 cells at least. It reported
  that `wrap` was not drawn; only `nowrap:` on a note beside a participant or over several is still reported. A note over one
  participant is as wide as its text, where it broke inside words to fit the participant's box.
- Sequence and ZenUML text output keeps every message label between two lifelines, centred there as in Mermaid 13's text: each
  pair of columns parts for the labels between them, and a label wraps between words where the drawing would pass the width
  asked for. A label ran over the receiver's lifeline, and a `box`'s or group's side. The label of a message past other
  participants stands between two neighbours, where Mermaid 13 writes it over the lifelines on its way.
  A drawing too long for that has its labels over the lifelines, as before, rather than none.
  Labels and notes beside the first and the last participant keep room for their longest word.
- Sequence text sets a note beside a participant between its lifeline and the next, as wide as its lines, and the columns part for it, as
  in Mermaid 13; it covered the next participants' lifelines. In a `box` the note stands inside it. A ZenUML comment is as wide
  as its lines too, at most 40 cells as in Mermaid 13, and an empty one has no box.
- A drawing with no cells, such as an architecture diagram with only an `accTitle`, writes nothing as sixel, kitty or iTerm2, and
  `TryRenderPng` returns false for its cell layout; both threw `ArgumentOutOfRangeException`.
- A builder's `ToSvg`, `ToPng` and `ToTerminal` write under the `SecurityProfile` of the layout they are given: its links, its longest
  SVG and its largest raster. Before, the profile held for the layout only.
- Text output of nested subgraphs with many links across their frames is up to 25 times faster, and one render has one search
  budget for all the layouts it tries: a 3,849-character flowchart took 14 s at 50 columns. Past the budget, 13,000,000 steps
  (180 times what any corpus drawing takes; 4,000,000 under a `SecurityProfile` with a deadline), links are drawn straight with a
  `StraightRoutes` warning; when that gives no drawing, `DrawingTooLarge` names the limit. A graph
  that needed more can be refused where it was drawn before: 24 classes with seven labelled links between each pair, at 80 columns.
- Treemap text lists no blank row for an item with neither a name nor a value.
- A `\"` inside a quoted C4 argument is drawn as `"`, without its backslash, in SVG, PNG and text.
- Architecture text stands on the grid of the SVG, one for the whole drawing, as in Mermaid 13: a service, a junction or a group is over,
  under or beside the member of another group it is linked to, and `align` lines up services of different groups. Each group was placed as
  one block, and a line then went round to its member.
- Architecture text over the 240 columns a drawing may have gives each column the width of its own boxes, so that wide nested diagrams
  are drawn instead of refused (`DrawingTooLarge`). A drawing that fits keeps Mermaid 13's even columns.
- Lines in text drawings reach the figure they join, with their head: a state diagram's start and end, a use case actor, a circle and a
  parallelogram had 1 to 12 blank cells between, as Mermaid 13's actors still have. A start and an end state is a small round box, as
  in Mermaid 13, 3 cells high.
- Block text draws a block arrow (`<["Next"]>(right, down)`) as a box with a head in each side it names, as Mermaid 13 does, where it
  was one line or two crossing ones with the label written over them.
- Packet text joins neighbouring fields with `┬` and `┴`, as Mermaid 13 does, where each had a corner of its own.
- The labels of edges in graph text output stand on or beside their own line. A scope with subgraphs or composite states is laid out
  as one without: every edge has a port and its label a place of its own, a subgraph is as wide as its content, and blank room round
  the drawing is taken off. Labels of edges into a subgraph stood up to twelve rows from their line, or stacked under the drawing.
  Parallel edges between two boxes run straight with their labels on them, a line whose ends are a row or two apart runs straight
  too, and a class multiplicity keeps a row from the label over it.

- SVG output writes the theme's drop shadow as Mermaid 13 does: a
  `filter="drop-shadow(…)"` on the shadowed shape, with the theme's value
  (`4px 4px 0` at 0.06 black in default and redux, white in dark and
  redux-dark, neo's and neo-dark's own, none in the classic family), and one
  element where the shape's fill and outline were two. It replaces the offset
  copy of the shape that SVG drew before. PNG, terminal images, cells and
  `IGeometrySink` still draw the offset shadow and are unchanged. A large state
  diagram's SVG is a third of its old size (7.95 → 2.81 MB).
- A PNG or sixel picture blends a drop shadow only where it shows: under an opaque box with upright sides the shadow's pixels are
  left out, which the box paints anyway. In a drawing with many large frames that is 97 % of the pixels blended. No picture changes.
- Fifteen more config keys Mermaid 13's renderers read now change the
  drawing as they do there: `titleTopMargin` for class, state, ER and
  gitGraph (the title stands that far above the drawing, 25 by default);
  `class.nodeSpacing` and `class.rankSpacing`; `er.wrappingWidth` (the name
  of an entity without attributes wraps there); `usecase.wrappingWidth`,
  `usecase.nodeSpacing`, `usecase.actorFontFamily` and
  `usecase.usecaseFontFamily`; `timeline.leftMargin`, `timeline.padding`
  and `timeline.disableMulticolor` (periods of a timeline without sections
  all take the first colour); and `gitGraph.diagramPadding`. A value
  Mermaid would not take warns `NotRendered` at the value and keeps the
  default. Sources that set none of them draw as before.
- Requirement text output labels as Mermaid 13 does in both outputs:
  `<<Requirement>>`, `<<Functional Requirement>>`, field keys `ID`, `Text`,
  `Risk`, `Verification`, `Doc Ref` and relations `<<satisfies>>` (was
  `«requirement»`, the written key and `«satisfies»`).
- C4 text output captions elements as Mermaid 13 does: `[Software System]`,
  `[Container: Technology]`, `[Component: Technology]`, with the description
  after (was the macro name, `[System Ext]`, and the technology on its own
  line).

- A diagram section's `theme` (`pie: {theme: dark}`, `gantt`, `journey`,
  `timeline`, `quadrantChart`, `architecture`, `mindmap`, `ishikawa`,
  `treemap`, `kanban`, `gitGraph`, `c4`, `c4beta`, `packet`, `block`,
  `eventmodeling`, `radar`, `wardley-beta`, `cynefin`, `railroad`) now
  draws the diagram in that theme over the top-level one, as Mermaid 13's
  `resolveAppearance` does for every type; a c4-beta diagram falls back to
  `c4.theme`. Before, only flowchart, swimlane, class, state, ER,
  requirement, usecase, treeView, sequence, xychart, sankey and venn did.
- `tools/mermaid-comparison/config-key-gaps.txt` is now a triage table:
  each config key Mermaid 13 accepts from diagram text that Diagramma did
  not read, classed inert, read (implemented or open, with its read site),
  JS-only or done elsewhere; `config-key-triage.mjs` re-runs its
  render-diff half against Mermaid 13.0.0.

- The redux themes (redux, redux-color, redux-dark, redux-dark-color) draw
  with Mermaid 13's redux stack, `"Recursive Variable", Recursive` before the
  default one, and measure with the Recursive table, as Mermaid does where it
  has Recursive's metrics; labels grow 4–37% and wrap where Mermaid's do.
  neo and neo-dark keep the default stack, as in Mermaid. A host face or a
  source `fontFamily` still wins.
- A `fontFamily` (config, theme variable, or a role family such as C4's or
  Journey's) measures with the first family in its list that has a table, as
  Mermaid 13's table measurer picks one: Arimo, Arial, Liberation Sans and
  Helvetica with the sans table, Trebuchet MS, Verdana and Recursive with
  theirs, Courier New and the monospace fonts Mermaid lists as monospace.
  `"trebuchet ms", verdana, arial` now measures as Trebuchet MS, not Arial;
  `Helvetica`, `Arimo` and `Menlo` alone are read instead of warned about.
  Sequence, JSON and agentflow, which take one family, read the same names.

- Legacy C4 elements take Mermaid 13's theme palette: under
  `DiagramTheme.Mermaid13` and `Mermaid13Dark` (the indigo family) the
  theme's box in four nuances (person, system, container, component), grey
  externals, the page's text and muted boundaries (`#5b5e78`, `#b9bbd0`),
  instead of v12's blues; the classic themes keep v12's palette. The
  sixteen `c4<Group>BgColor`/`BorderColor` variables, `c4ElementTextColor`,
  `c4ElementAltTextColor` and the title's `c4TitleColor` are read, under
  the config's `<kind>_bg_color` and `UpdateElementStyle`.
- Git graph TB/BT branch labels read `gitBranchLabelOffsetY` and
  `gitBranchLabelShiftX`: under the redux family they stand 22 px further
  from the commits and 3 px further left, as in Mermaid 13; classic is
  unchanged. `gitLaneShift` moves every LR element together, so it changes
  nothing drawn.
- Pie under the `redux`, `neo` and `redux-color` themes paints Mermaid 13's
  series colours for those themes (an authored `pie<n>` keeps its slot)
  instead of the classic default palette.
- Under the Mermaid 13 host the redux, redux-color, redux-dark,
  redux-dark-color, neo and neo-dark themes are drawn as 13.0.0 draws them,
  in every type: their own palette, borders, sequence, note, gantt and pie
  inks, journey tints and xychart plot (core/src/theme/specs), without the
  NotRendered warning. Before, they drew the nearest classic theme and warned.
  The mindmap takes their looks (redux rounded, neo square, outlined, untinted,
  a 2 px root ring), the pie keeps the classic faded slices with black
  outlines under all six, and a composite state is the theme's box. neo's
  gradient outlines are drawn in its border colour. Under a classic host and
  for an unknown name nothing changes.
- ER frames pad 20 on every side, with the title in a 16 px band above the
  content, as Mermaid 13 does (12 and 40 before), and a self-relationship takes
  its 42 px loop, the 6 px gap and its label on the side it is drawn on only,
  instead of 24 px on both sides.
- Self-loops in every layered type (flowchart, state, class, ER, requirement,
  use case, agentflow and graph charts) are drawn and given room as Mermaid
  13's layered layout does: a box takes each loop's room only on the side it
  is drawn on, every other loop goes on the far side, past those already
  there, and a loop reaches 26 px (ER 42, requirement past its marker) with
  its label 6 px beyond it, out and back at right angles. A cluster keeps the
  room on both sides. Before, every loop was nested on one side with room on
  both.
- Every layered type breaks a cycle from the boxes nothing leads into, as
  Mermaid 13's layered layout does (state alone did), and ranks its boxes
  with 13's balancing passes, the ports on a group's border counting as
  edges: a box in a group reached from outside stays on the group's first
  rank instead of moving down beside its child.
- A layered edge that passes a rank of boxes puts its label in that rank,
  beside the boxes, as Mermaid 13 does, so the label takes no height of its
  own; a graph without labels or parallel edges runs its edges straight
  through the ranks between.
- A layered group's boxes keep Mermaid 13's 20 px from a side that edges
  cross into or out of the group, and use-case frames pad 20 on every side
  (they padded 30 at the sides, crossed or not).
- Layered groups are ordered as Mermaid 13 orders them, by their first
  member, so Mermaid's subgraph example puts `three` on top as 13.0.0 does.
  An edge into a group and one out of it no longer meet on one stub, and a
  group title that a route runs through moves aside along its band, in
  flowcharts too. A title no route crosses stays in the middle: a route that
  ends on the frame does not cross it. An edge to a group and one to a box in
  it come in 16 px apart; they ran as one line with an arrowhead in the middle.
  Edges at a group's border slide along it to run straight, as at a box.
- Scene text can carry letter spacing: SVG writes `letter-spacing`, the PNG
  rasterizer advances by it after each character, and measurement counts it.
  Eventmodeling lane labels use it for `emSwimlaneLabelLetterSpacing` (0.4
  under the default theme, as in Mermaid 13), which their widths already
  counted.
- Gantt milestones round their corners as Mermaid 13's turned square does
  (`rx` 3, scaled with it).
- Requirement boxes read `requirementBorderSize`: the theme's `strokeWidth`
  (2) under the redux and neo themes, which drew 1 px before; 1.3 in the
  classic family; an authored value wins.
- Label lines are 1.15 em apart, the line Mermaid 13 measures its default
  faces by (Arimo's ascent, descent and line gap), instead of 1.5 em:
  `LabelFont.LineHeight` is `Size * 1.15`, in every type and theme, so
  multi-line labels, chart text and the boxes sized to them are about a
  quarter shorter where they did not already override it. Mermaid's own
  other pitches stay: gantt section names 1 em, wardley annotation lines
  16 px, radar legend rows 20 px.
- Packets drawn from Mermaid source are laid out in px at Mermaid 13's
  sizes (32 px bits and rows, 10, 12 and 14 px text) whatever the host
  font, as Mermaid's are; they scaled with the host font size before.
- Pie, radar, treemap, quadrant, packet, timeline, user journey, railroad,
  venn, wardley, cynefin, sankey, gantt and xychart charts drawn from Mermaid
  source have one layout, Mermaid 13's, in every theme. Before, only the redux
  and neo themes (and `DiagramTheme.Mermaid13`) took it; `default`, `forest`,
  `neutral`, `base`, `dark` and a host without a theme drew an older em-sized
  layout.
  The theme now picks only colours and fonts: the classic themes paint
  quadrants, packets and timelines from their own theme variables as
  Mermaid 13's per-type theme tables do, and a host without a theme draws
  with the default theme's colours. Cynefin also drops its fallback to the
  older layout for wide titles and items. A sankey whose column holds more
  labels than the 400 px plot fits at one line each grows taller instead of
  writing them over each other. Charts built with the plain `ChartModel`
  content types keep their own layout.
- A gantt chart reads Mermaid 13's `gantt.barHeight`, `barGap`,
  `topPadding`, `leftPadding`, `rightPadding`, `gridLineStartPadding`,
  `titleTopMargin`, `fontSize`, `sectionFontSize`, `numberSectionStyles` and
  `useWidth`; before, only `displayMode`, `topAxis`, `tickInterval` and
  `weekday` were read. Section names are always drawn at x 10, as Mermaid
  13 draws them, and excluded days span the grid under its lines. In text,
  a gantt `vert` marker is drawn as one `│` column with its label tagged
  `[vertical]` instead of being refused.
- Sankey nodes are ordered and placed by Mermaid 13's d3-sankey relaxation,
  so their order matches Mermaid's (the docs' energy sample included).
- Radar charts drawn from Mermaid source are laid out as Mermaid 13 lays them out on every canvas: the plot is
  `min(width, height) / 2` in the margins, each axis label is anchored past `axisLabelFactor` by Mermaid's rule (and no
  longer wrapped at 9 em), the legend sits at Mermaid's corner and moves right past a label it meets, and the drawing
  is the union of what is drawn. An axis-only radar takes the same layout. Axes and curves count together against the
  node budget (10,000), instead of caps of 32 axes and 64 curves; `axisScaleFactor` and `axisLabelFactor` past 10 are
  held to 10 and canvas lengths past 16,384 px held there, each with a `ValueOutOfRange` warning.
- Quadrant charts drawn from Mermaid source are laid out from `chartWidth` and `chartHeight` as Mermaid 13 lays them
  out: the square is what the size leaves after the padding, axis bands and title band, labels hang from Mermaid's
  anchors, the points are drawn last first, and the view box grows over whatever reaches past the chart (point labels
  are no longer held inside the square). Large font sizes, radii and widths are taken as written up to the shared
  configuration ranges, points count against the node budget (10,000) instead of a cap of 60, and a square the size
  leaves no room for is held to 4 em.
- Sankey diagrams drawn from Mermaid source keep the plot at `sankey.width` and grow the view box over labels outside
  it, as Mermaid 13 does: outlined labels no longer squeeze the plot (the energy sample is 1,020 px wide, as in 13.0.0),
  and a narrow chart grows over its labels. A one-line label's baseline sits on its node's middle (0.35 em lower without
  values), as Mermaid writes it. Nodes and links count against the node and edge budgets (10,000 and 5,000) instead of
  caps of 64 and 128, and are ranked in linear time.
- A pie legend breaks into columns at the circle's height, a quadrant chart
  wraps its axis and quadrant labels where Mermaid 13 wraps them (and no longer
  wraps point labels), a
  packet row grows to a label of several lines, and railroad lines and boxes
  take `railroad.strokeWidth` (2 px by default) as px, as in Mermaid 13.
- A host-set `PixelLayoutOptions.Margin` of 8 is now honoured as set: the
  timeline, mindmap and sequence diagrams told the default from a set margin
  by its value.
- Terminal output reads up to Mermaid 13's limits (50,000 characters,
  10,000 nodes, 5,000 edges, 100 levels of nesting) instead of per-type
  caps such as 16 sequence participants or 64 git commits, and labels up
  to 16,384 characters on both paths; the 240-column drawing limit
  stays. Block, C4, ER, requirement and architecture keep tighter caps
  where laying out more takes over two seconds, and say so in the
  diagnostic (see Size limits in the support matrix).
- SVG and PNG draw up to Mermaid 13's 10,000 nodes, 5,000 edges and 100
  levels by default for every type and layout engine whose largest diagrams
  draw within 1.6 s and 410 MB on one core; agentflow, ER and requirement
  take 4,000 edges. C4, block, ZenUML, the swimlane type, the `swimlane` and
  `grid` engines on graph types, architecture under compass and agentflow
  under compass keep the shared `PixelLayoutOptions` defaults (2,000, 4,000,
  32), which still read as before; a budget the host sets applies to every
  type. ER and requirement take 10,000 entities or definitions under the
  layered, tidy-tree and compass engines (4,000 relationships under layered,
  2,000 otherwise) and keep 2,000 and 2,000 under grid and swimlane;
  architecture takes 10,000 items under layered, tidy-tree and swimlane.
- Layouts in lanes (the swimlane type and `layout: swimlane`) have a work
  budget of 500,000,000 steps besides the node and edge budgets, so a host
  that raises those cannot make them run for minutes: past it the render
  reports `TooManyEdges`. Nothing at Mermaid's limits comes near it. They
  are also faster at the shared defaults (class at 2,000 classes and 4,000
  relations 4.5 to 0.9 s; agentflow at 4,000 random edges 10 to 1.5 s),
  and SVG numbers are written without exact digit generation (SVG of large
  drawings 2 to 4 times faster); output is unchanged.
- C4 diagrams draw up to Mermaid 13's 10,000 elements and boundaries (was
  1,000) and 2,000 relations (was 150), now that routes and labels are
  placed against what lies near them. Relations stay below Mermaid's 5,000:
  where thousands of labels crowd one place, 5,000 take 3 to 7 s.
- The cell coordinates in `SceneShape`, `SceneStroke`, `Arrow` and `Link` are
  layout output, not a stable contract; they can move between releases.
- Control characters in a builder's text are replaced instead of throwing.
- A class relation's marker may stand apart from its line, and either side
  takes any marker, as Mermaid 13's lexer reads them: `A () -- B`,
  `A -- o B`, `A >-- B`. An `o` that ends a word is part of the name
  (`Ao-- B` relates `Ao`).
- Flowchart SVG and PNG edges use Mermaid 13's default `rounded` curve:
  right angles with 5 px corners, straight where the boxes are in line, each
  turn on a track of its own between ranks, and ends spread along each
  shape's side. `curve: basis` and the other d3 curves (`bumpX`, `bumpY`,
  `cardinal`, `catmullRom`, `monotoneX`, `monotoneY`, `natural`) are
  Mermaid 13's one `curved`: the same spread ends and ranks, each gap crossed
  in one S along the flow (flowchart and lanes; agentflow keeps its curves).
- Class SVG and PNG: `class.padding` pads notes and namespaces too, 6 and 16
  px when unset, as in Mermaid 13; a namespace's title band is the title and
  the padding, a note is a plain box with no fold, and a namespace is no
  longer widened to keep its title clear of a line (the title moves along its
  band where there is room, as Mermaid 13 moves it).
- Block SVG and PNG: a plain edge keeps Mermaid 13's 8 px gutters, a route
  around a block running down the middle of one; only a labelled edge widens
  them.
- Gantt SVG and PNG count sections and tasks together against the node
  budget, as Mermaid 13 does: the first section or task past it reports
  `TooManyNodes`.
- Flowchart and agentflow SVG and PNG edges: as in Mermaid 13, where a side is
  too short to part its edge ends, a fan's ends share one place and split on
  their track, and nearly straight edges come into line by moving a box or
  bend a few pixels.
- A line into a flowchart subgraph or an agentflow flow without a title is no
  longer broken where the title would be.
- Agentflow edges are routed by the layered layout itself, as flowchart's are
  and as in Mermaid 13.0.0, in place of a pass over the finished layout: a gap
  between ranks is as tall as its turns need, links of one box over several
  ranks nest without crossing, and a self-loop turns at right angles. Under
  `layout: tidy-tree` and `compass` links from one box share a trunk, as
  flowchart's do.
- A flowchart, agentflow, state, class, requirement or ER edge at right angles whose two
  ends can meet on a free straight line runs straight. Mermaid 13.0.0 turns it
  aside and back, most often on the way into a group (deliberate difference).
- State, class, requirement and ER SVG and PNG edges route at right angles on
  tracks between ranks with 5 px corners, as Mermaid 13's layered engine
  routes their default `rounded` curve (ER always); ER ends on one side keep
  a cardinality mark apart. Class edges with multiplicities route the same
  way: each multiplicity sits 4 px along and 6 px beside its end, moved along
  the line past a label already there, and the gaps between ranks and a fan's
  ends grow to hold them, as Mermaid 13's `endLabels` places them.
  Self-loops stay rounded.
- The interface of a class's lollipop has its name's size and 8 by 4 px round it, as in Mermaid 13.
- A link from a box to itself has rounded corners whatever the curve, as in Mermaid 13. A use case's was an arch, and so
  was a flowchart's, state's, requirement's or agentflow's under `curve: basis`.
- A use case diagram's notes stand before its JSON tables, and a table has a 1 px outline, as in Mermaid 13.
- Flowchart, state, class, requirement and usecase ranks are ordered by
  Mermaid 13's crossing reduction: a depth-first start order, barycenter
  sweeps that alternate direction, two attempts and a transpose pass, with
  ties kept in source order. Fewer edges cross than before. Where lines from one
  group go to several boxes of the next, both groups' borders take them in the
  order they go on in, and a line leaves a group without a jog where moving its
  place on the border a little brings it straight. A box beside a group stands in
  line with the group's edges more often.
- A layered graph with more bends than `MaxVertices` (200,000; from about 450 boxes with
  900 edges back to the start) draws, as in Mermaid 13, where it was `LayoutFailed`: the
  longest edges go straight and a `StraightRoutes` warning counts them. A lower
  `MaxVertices` set by the host is kept to in the same way, and refuses a graph only when
  its boxes alone are more.
- Graphs with groups draw three to fourteen times faster where links cross their borders: 150
  boxes in nested groups 0.9 s to 0.1 s, 250 boxes 6.8 to 0.5 s, groups 38 deep with 5,000
  links 3.1 to 0.6 s. The drawings are the same.
- Graphs with thousands of titled groups or notes draw up to eight times faster: 5,000
  flowchart groups with 5,000 links 1.15 to 0.14 s, 3,300 class namespaces with a note each
  2.5 to 0.36 s. The drawings are the same.
- A subgraph or composite state with many edges from its frame to its own boxes (20 with
  20 boxes) draws again; it threw an `IndexOutOfRangeException`.
- Edges with heads or marks that crowd on one side of an oval, circle, stadium,
  hexagon, slanted box or cylinder's end take most of the side, each in its own place;
  Mermaid 13 draws them into one point.
- Flowchart and state arrowheads take their size from the theme's
  `arrowheadGap`, `arrowheadLength` and `arrowheadWidth`, as in Mermaid 13:
  10.5 by 12.78 px, 4 px off the outline, under the modern themes and 8 by
  8 px at the outline under the classic ones. A flowchart's least rank gap is
  the head and its 6 px lead instead of 24 px.
- Flowchart swimlanes draw line hops by default where edges cross, as Mermaid
  13 does: an arc, or a gap under `lineHops: gap`. `swimlane.lineHops` is read
  over the top-level `lineHops`, and a top-level `lineHops: false` turns them off.
- Flowchart, state, class, ER and requirement edges draw line hops where they
  cross when the author sets `lineHops` (`true` or `arc` for arcs, `gap` for
  breaks), as Mermaid 13 does for every graph diagram; the default stays off.
  Class, state, ER and requirement under `layout: swimlane` take the swimlane
  engine's rule, arcs unless `swimlane.lineHops` or a top-level `false` says
  otherwise.
- State diagrams break cycles from the states nothing leads into, as Mermaid
  13's `orient` does, so a declared-first choice inside a loop no longer
  ranks above the state that leads into it.
- State notes in text output are laid out as boxes in the ranks beside their
  states, joined by a dotted line, as Mermaid 13's cells draw them, instead
  of being placed after the layout, where their connectors could cross edges.
- Nested groups in LR and RL swimlanes reserve Mermaid 13's title band (top
  padding 16, the title and an 8 px gap) instead of a band tuned for the old
  1.5 em line.
- Flowchart swimlane edges route in Mermaid 13's order and at its costs: edges
  between lanes first, then the shorter, each later one going round rather
  than across the routes before it. Fewer swimlane edges cross than before.
- Graphs with subgraphs, namespaces or composite states order their clusters
  as Mermaid 13's compound layout does: a flat layout of every box, each
  cluster kept together in each rank, gives the order each level starts from
  and the order of a cluster's far ports, unless a level's own order crosses
  less; ports then follow where their routes turn outside the cluster. In
  dagre's issue 7213 sample the second subgraph now sits below the five
  nodes, with no crossings.
- Flowchart swimlane edges take Mermaid 13's port pre-assignment: an end
  leaves by the side facing its other end (along the flow unless that lies
  over three times as far across), the weaker of two edges leaving one side
  moves to a less used side toward its other end, and a side's ends of one
  role are spread 8 to 20 px apart in the order of their other ends. An edge
  first tries an L from 20 px out of each end before the search.
- Flowchart swimlane edges keep off faces a diamond or hexagon would share
  (Mermaid 13's steps 6.2b and 6.2c): an edge leaving a diamond by a face an
  edge arrives on, or arriving at a hexagon or loop limit on a face an edge
  leaves by, moves to its free secondary face. Edges whose 20 px anchors lie
  within 15 px of one line take Mermaid's centered straight-line fast path
  before the L, and inner runs of two edges sharing a track move 7 to 21 px
  apart where that crosses nothing (Mermaid's shared-track nudge).
- The pixel router behind block, architecture and swimlane edges no longer
  rebuilds a grid over every box for each route: its lines stay sorted as
  boxes are added and each box, group and earlier route marks only the grid
  cells it reaches, with the same routes as before. Block diagrams with far
  edges draw about twice as fast (1,000 blocks with 250 edges in 0.3 s, was
  0.6 s), grouped architecture diagrams 2.2 times; the tighter block and
  architecture size limits stay.
- State choices, forks and joins in text output are boxes saying
  `choice X`, `fork X` or `join X`, as Mermaid 13's cells draw them, instead
  of a bar or a diamond.
- Block diagrams keep Mermaid 13's 5 px margin (the host's `Margin` still
  wins), and a tag slid off a block keeps Mermaid's 2 px clearance from the
  borders where its edge has room.
- Agentflow edges no longer turn at a bend in a rank that holds only bends:
  as in Mermaid 13, the line runs past such ranks and turns once in the gap,
  keeping the bends only where leaving them out would cross a box.
- Usecase SVG and PNG lines are Mermaid 13's S-curves along the flow (its
  default `curved`), as are state, class and requirement edges whose curve
  names a d3 curve; two-point routes are no longer drawn straight first.
- `class.curve`, `requirement.curve` and `usecase.curve` are read, over
  the top-level `curve`, as in Mermaid 13; these types no longer take
  `flowchart.curve`.
- Curve settings accept Mermaid 13's names: `rounded`, the d3 curves
  (`bumpX`, `cardinal`, `natural`, …, drawn as basis) and `stepBefore` /
  `stepAfter` (drawn as `step`).
- Class names, members and notes, and block labels and block edge labels, are
  no longer wrapped at `WrapWidth` (200 px) or 10 em: Mermaid 13 never wraps
  them, and a wrapped method signature read as a second member. A host's
  `AvailableWidth` still narrows class text, and class text over 512
  characters still breaks at `WrapWidth`.
- Tree views, Ishikawa diagrams, mindmaps, kanban boards, JSON, git graphs,
  C4 beta diagrams, block diagrams, treemaps, ZenUML, event models and
  architecture diagrams have one layout, Mermaid 13's, in every theme.
  `default`, `forest`, `neutral`, `base`, `dark` and a host without a theme
  drew older layouts of their own (em-sized trees and fishbones, mindmap
  cells, compact kanban cards that spelled out `assigned:`, `ticket:` and
  `priority:`, legacy git tags, labels and vertical columns, thin
  architecture edges, legacy block sizing). The theme now picks only colours,
  paints and the theme-input metrics Mermaid's theme tables define (the
  classic mindmap shapes and padding, the 14 px indigo fonts, the indigo
  family's stroke widths and shadows). A host without a theme draws with the
  default theme's colours. A git graph under a classic theme takes branch
  colours in Mermaid 13's order (slot `index % 8`), and a vertical graph's
  commit-label backdrop is padded by 2 px (`commitLabel.pad`) as Mermaid
  draws it, not 3.
- Flowcharts, swimlanes, agentflows, class, state, ER, requirement and use
  case diagrams have one layout, Mermaid 13's, in every theme. `default`,
  `forest`, `neutral`, `base`, `dark` and a host without a theme drew older
  layouts of their own (em-sized nodes without the 120 px least width,
  unframed edge labels, older shapes, lane ranks and class compartments,
  v12 ER tables, state nodes and requirement boxes, small use case actors).
  The theme now picks only colours, paints and the theme-input metrics
  Mermaid's theme tables define: the node, stadium, hexagon, cylinder and
  lean padding and the hexagon slant (classic `padding` multiples or the
  redux family's pixels), the font size, stroke width, corner radius and
  drop shadow, and ER's zero-or-more circle offset. A classic theme under a
  Mermaid 13 host no longer takes redux sizes from the palette flag. A state
  note is sized as Mermaid 13 sizes it, its label plus 15 px on each side
  measured on the 1.15 em line, without the folded corner.
- The theme also carries the type tables' remaining geometry tokens, so the
  classic family draws as Mermaid 13's classic themes do: class
  relationship markers take the CLASSIC marker sizes (a 17 px extension
  triangle, filled markers outlined at 1 px, a 0.25 px gap at the node),
  classic requirement boxes are outlined at 1.3 and their chevron drawn at
  full size (`relationArrowScale` 1, 0.8 in redux), classic ER attribute
  rows are filled in turn with `rowBkg` and `rowAltBkg` (white and
  `#f1f1ff` in `default`, `#f4f9e9` in `forest`, `#f4f4f4` in `neutral`,
  `#2c2d2d` and `#060606` in `dark`), and Mermaid 13's default and dark
  round diamond tips by `diamondRadius` 4 and state choice tips by
  `stateChoiceRadius` 2. A source that names redux or neo keeps that
  family's sharp tips, markers, chevron, subroutine padding and plain ER
  rows under any host. Under the Mermaid 13 host a neo source also rounds
  embedded diagrams' frames by neo's 3 px instead of redux's 12.
- Sequence diagrams and classic C4 diagrams have one layout, Mermaid 13's,
  in every theme. Under `default`, `forest`, `neutral`, `base`, `dark` or a
  host without a theme, a sequence diagram drew its own: 30 px between
  participants, 10 px group padding, small stick figures, bold headings,
  numbers written into the label (`1. hello`), solid frames with left-hand
  captions, and captions wrapped to the host width. It now takes Mermaid's
  `actorMargin` 50, 25 px group padding, Mermaid's actor figures, regular
  headings with the title in the text colour, numbers in their own badge,
  dashed frames with bracketed, centred captions wrapped as Mermaid wraps
  them, and Mermaid's message spacing and self-loops. A classic C4 diagram
  takes Mermaid's element sections and heights, a boundary label 2 px over
  `boundaryFontSize`, and relations in the theme's text colour. The theme
  keeps the redux family's own lengths (`actorRadius`, `actorGlyphBand`,
  `actorFooterPadding`).
- A block diagram under a classic theme is sized from that theme's 16 px
  font and node padding (`nodePaddingX` 2 × `block.padding`, `nodePaddingY`
  `block.padding`), as Mermaid 13 sizes it; the one-layout change had given
  it the redux family's 14 px text and 16 × 12 padding. A rectangle is its
  label, at least 12 px, plus that padding, with no 2.5 em floor, and the
  cells are `block.padding` (8 px) apart in every theme.
- An architecture group under a classic theme is bordered in Mermaid 13's
  callout border (`#c7c7f1` in `default`, `#abb594` in `forest`, `#d4d4d4` in
  `neutral`, `#cccccc` in `dark`, an author's `primaryBorderColor` first),
  not the node border.
- A gantt `vert` marker runs from the grid's top to two bar heights past the
  rows, and its label is centred on the marker even past the axis, widening
  the drawing, as Mermaid 13 draws them; the label was clamped inside the axis.
- Entities on one rank of an ER diagram stand 40 px apart when
  `er.nodeSpacing` is not set, as Mermaid 13 draws them (v12's gap), in every
  theme; the 140 px gap and the second pass that refitted a wide diagram are
  gone.
- A sequence participant box is Mermaid 13's 150 × 65 px at least under every
  theme; classic themes drew it at least 80 px wide and as tall as its text. A
  narrow host now narrows participants under every theme.
- Git graph commits stand Mermaid 13's fixed 50 px apart left to right while
  their labels are turned; long commit ids no longer stretch the whole graph
  (a level label or a tag still widens the step so it stays readable).
- Flowchart and agentflow read Mermaid 13's `groupTitlePosition` (top level,
  `flowchart.` / `agentflow.`, and a subgraph's own `titlePosition`; `auto`
  tries the top places), `flowchart.inheritDir` and
  `flowchart.subGraphTitleMargin`; a gantt milestone sits at the middle of its span with a 1.6 px outline;
  a ZenUML comment is drawn as Mermaid draws it, as unwrapped text beside
  the sender's lifeline rather than in a note box.

### Fixed

- PNG: a thick outline in a theme's gradient (`neo`, `neo-dark`, `useGradient`) turns the corners it turns in SVG, where they were round.
- Event modeling: relations that leave the same side of a box leave from points of their own, detours keep apart from one another, and a self loop moves out of the way of a relation, as in Mermaid 13.
- Event modeling: with `curve` set, relations still hop over the ones they cross under `lineHops`, on their straight parts, as in Mermaid 13.
- Entity relationship: a relationship between an entity and the subgraph it stands in is drawn; it was left out of SVG and PNG without a warning.
- C4 (`c4-beta`): a relation between an element and the boundary around it reaches the boundary's frame beside the title, and the other elements of its
  row stay in the middle; it ended below the title, at nothing.
- JSON and YAML: a long key or box title stays on one line, as in Mermaid 13, which wraps values only; it wrapped at 200 px with its lines centered.
  `PixelLayoutOptions.WrapWidth` still breaks it, and so does a length over 512 characters.
- Wardley: a long label on a steep link slides along the link until all of it is on the page; its start was cut off.
- Event modeling: a swimlane's label stands on Mermaid 13's line, 2 px lower.
- Block: a see-through fill (`fill-opacity`) keeps to the shape of a cylinder, hexagon or rounded block; it was a rectangle, with corners outside the outline.
- Cynefin: an item of one long word breaks inside its domain, as it does at a narrow width; it ran past the canvas and was cut.
- **Sequence**: the lifeline of a destroyed participant no longer runs on past a fragment's label below it, and the number of the
  message that destroys its sender stands beside the sender's box, not on its name.
- **XY chart**: a point's text stands clear of the bars where there is room, else it has an ink that reads on the bar.
- **Gantt**: a chart of one instant has it in the middle, as in Mermaid 13, and no longer over the section's name.
- **Settings together**: of front matter, `%%{init}%%` and several directives the last value written counts, also where it is
  one that cannot be used: then the default is drawn, not the earlier value, as in Mermaid 13. A list where one value belongs
  (`entityPadding: [5]`) is named in a warning in JSON and flow style too.
- Theme variables: the radar lengths may be written in `px`, and the opacities of radar, pie and treemap in per cent.
  `primaryBorderColor` is the border of the nodes too. Text on a dark `mainBkg` or `clusterBkg`, and an edge label on a dark
  `background`, is light. JSON keeps the redux themes' font beside a theme variable, and an authored family beside a redux theme
  is measured with its own table. A timeline in `redux` or `redux-dark` is not tinted, having no palette.
- Theme settings that reach one part of a type, as in Mermaid 13.0.0: `arrowheadColor` fills the heads in a flowchart, swimlane, block and state diagram;
  `primaryBorderColor` tints a gantt chart's bands; the `neutral` theme's done bars are light grey and the `dark` theme's active bar has its outline; a
  composite state's title band keeps its colour under `mainBkg`; `xyChartPlotColorPalette` without a colour leaves the theme's palette, with a warning
  where an entry is no colour; an untinted mindmap keeps the theme's text colour.
- Settings of one type's own section, as in Mermaid 13.0.0: flowchart and class spacings, `flowchart.diagramPadding` and `usecase.wrappingWidth` are read
  where they are written as text (`"40"`), and `block.padding` as text is refused with a warning; another `layout` draws a `swimlane` diagram as a
  flowchart; `clusterStrokeWidth` and `diamondRadius` are read; `pie.highlightSlice: hover` says that it draws nothing; and a
  `kanban.ticketBaseUrl` that is refused is named and links nothing. A gantt chart with a small `topPadding` keeps its dates on the canvas.
- Font weights other than regular and bold (`sequence.*FontWeight`, `c4.*FontWeight`, `usecase.*FontWeight`) are named in SVG as Mermaid 13.0.0 names them;
  text is still measured, and drawn in PNG, in the nearer of regular and bold. `canvasBkg` reaches an XY chart and a composite state, `canvasLineColor` a
  requirement's relations and `emRelationStroke` an event model's arrowheads. `railroad.padding` is the diagram's margin too. An empty railroad colour or
  font family, a `mindmap.maxNodeWidth` outside 120 to 1200, and a `flowchart.subGraphTitleMargin` or `sankey.nodeColors` of one value are named in a warning.
- Lines in a monospace family are 1.133 em apart, Courier New's height as Mermaid 13.0.0 measures it (was 1.15), and a tree view's rows are as high as
  their face, so the redux themes' rows are 1.3 px higher.
- A use case line's arrowhead is 8 by 8 px whatever the line's width, as in Mermaid 13.0.0 (it was 9.3 by 8.2 and grew with the line). A C4 database is as
  low as a small font size, `c4ShapePadding` or `width` asks for. With `sequence.wrap` a message over several participants wraps at its whole span, not at 200 px.
- `mindmapOutlinedNodes: false` leaves out the outline and the shadow and keeps the theme's corners and paddings; the theme variable `radius` rounds mindmap
  nodes and composite states; `strokeWidth` outlines a timeline's boxes; `er.minEntityWidth: 0` is as narrow as the name; a venn title no longer takes
  `textColor`; an XY chart with a large `plotReservedSpacePercent` starts nearer its title.
- A wardley map with little `padding` keeps its title and axis names on the canvas, where they were cut off.
- Front matter: a ` #` inside a quoted text of a flow map (`config: {"themeVariables": {"mainBkg": " #f96 "}}`) no longer starts a comment, which dropped the
  rest of the settings. `fontFamily: 14` is refused in tree views and event models too.
- An ER diagram with subgraphs gives its entities the palette colours Mermaid 13.0.0 does: the subgraphs no longer use up
  the first ones.
- PNG and terminal images draw the theme's drop shadow where Mermaid 13.0.0's filter puts it: 1 px down at 0.25 black in
  neo, 1 px right and 2 down in #b9b9b9 at 0.2 in neo dark (it was 4 px down and right in every theme), still unblurred.
  A shadow now covers the shape's outline as well as its fill, as the SVG filter does; it stopped half a stroke short.
- The same diagram gives the same bytes on every x64 processor, under the JIT and Native AOT: a turned label (gitgraph
  commit ids, slanted axis labels) and a point along a line were rounded once less where the processor has fused
  multiply-add, which changed a few antialiased pixels, and in rare cases a coordinate's last digit in the SVG.
- A C4 title stands in Mermaid 13.0.0's 60 px row in plain weight, and a title wider than the drawing, or a relation label
  past its side, keeps the full outer margin (50 px, or `diagramMarginX`); the margin was 8 px and the title bold.
- A styled fork or join bar takes Mermaid 13's colours: in a state diagram its
  fill with an outline in its stroke, in a flowchart its stroke alone. Every
  bar is 70 by 10 px, as Mermaid 13.0.0 draws it; it was 7 px thick.
- Under the Mermaid 13 look, a C4 element's text wraps in its box and a C4
  relation's label stays on one line unless `wrap` says otherwise, and a C4
  person has its text's full room below its head, as in Mermaid 13. A person
  could be too low for a long description, and a card was as wide as its text.
- A pie slice label that is a markdown string (or markdown under
  `markdownAlwaysOn`) or holds formatting tags draws its bold, italic and link
  runs in the legend, and a markdown title draws its own, as Mermaid 13 does;
  the label was drawn as its source. The text writes the label's plain text.
- Requirement diagrams read class lists of any length up to
  `MaxStyleEntries` (4,096), where nine classes on a box, 33 `classDef`s or 65
  styled boxes were refused with `InvalidStyle`; past the budget the error is
  `StyleLimitExceeded`. Every type stops at 1,000,000 classes given to nodes in
  all. Under the Mermaid 13 host a requirement field of over 512 characters
  stays on one line as in 13.0.0 instead of wrapping at 200 px.
- State text: a state with several descriptions draws them all, the first
  heading the box above a rule, as Mermaid 13 and the SVG do; only the last
  was drawn.
- Class text: a namespace written twice is one group, and a dotted namespace
  (`Company.Project`) nests a group per part, as Mermaid 13 and the SVG draw
  them; text drew two groups, or refused a dotted name (`NotRendered`).
- Flowchart text reads every label as markdown under `markdownAlwaysOn`, as
  the SVG and Mermaid 13 do; it wrote the marks and link syntax.
- Pie text writes what a label holding tags reads as (`<b>bold</b>` writes
  `bold`), as the SVG and Mermaid 13 do; it wrote the tags.
- Class text draws a floating note (`note "..."` with no class) as a box beside
  the drawing, linked to nothing, as Mermaid 13 does; it refused the diagram.
- Sequence text draws cross, async, bidirectional and central message ends,
  `box` (a frame round its participants' columns under its title), `rect` (what
  it holds) and `create`/`destroy` (the header and footer at the message), as
  Mermaid 13's text does; it refused the diagram. Half arrowheads are harpoons
  (`⇀`, `⇁`, `↼`, `↽`; `>` and `<` in ASCII).
- Sequence and ZenUML text widen their columns for a header wider than 20 cells and their drawing for a note right of the last
  column, up to the width asked for, as Mermaid 13's text sizes them; such a diagram was refused at every width
  (`DrawingTooLarge`). Text meaning: 32 more cases are drawn and read as Mermaid 13's.
- C4 text reads named arguments (`$alias`, `$label`), an empty first argument and `UpdateElementStyle(…, $parentBoundary)` as
  the SVG and Mermaid 13's text do: a relation follows an alias, an element moves into the boundary named; it refused the
  diagram (`NotRendered`).
- `c4-beta` has a text output, as in Mermaid 13: elements as boxes (a cylinder capped) with their name, `[Kind: technology]` and
  description, boundaries as frames, relations with their step and `[technology]`; the legend is dropped with `AsciiDropped`.
- Text output never refuses a source without saying why: an event model, ishikawa, railroad, tree view, use case or venn
  diagram with nothing in it reports `EmptyDiagram` at its header (it reported nothing), and a tree view node named `""` is
  drawn as Mermaid 13 draws it.
- Text output draws small diagrams it refused as too large at every width (`DrawingTooLarge`): more parallel edges between two
  boxes than their sides' middles hold (block, C4, use case), several labelled ones, a composite state with a loop and two
  exits, a sequence participant whose name has line breaks, a note left of the first participant, and a `space` beside a
  single row of blocks that the row does not fit with. A note left of the first participant keeps its words whole.
- Use case text draws circle and cross ends (`--o`, `x--`), as Mermaid 13's text does; they were left out. The rule of a
  state with descriptions goes under its whole name when the name has line breaks.
- Text output draws what Mermaid 13's text says of a diagram with nothing else in it, instead of refusing it (`EmptyDiagram`): a
  title alone (in `c4-beta`, packet, pie, radar, sequence, treemap and ZenUML, and a front matter title in most types), a pie
  whose values are all 0 as its list, and a treemap whose values are all 0 as a numbered list of its items. Where Mermaid 13
  writes nothing the diagram is still refused. SVG and PNG are unchanged.
- A cell drawing with subgraphs whose edges find no room, or that is wider than 240 columns across, is laid out once more with
  room at both sides, top to bottom (the C4 docs' container and deployment examples); it was refused (`DrawingTooLarge`).
- `<br>` is a line break with any blanks before its `/` or `>`, a tab too (`<br \t/>`), as Mermaid 13 reads it.
- Class text draws any label at a relation's end (`"#9829;"`, `"at least one"`) and names over 512 characters, and ZenUML text
  reads tabs and carriage returns in names, comments and returns as blanks and line breaks; it refused the diagram.
- Flowchart text draws a subgraph with `view: collapsed` as Mermaid 13's text does: a box marked `+` holding its title, its
  members hidden and their edges ending at the box (one with both ends inside dropped); it refused the diagram
  (`UnsupportedAttribute`). `view: expanded` draws the subgraph as before.
- Block text draws a block arrow on both axes (`<["Route"]>(x, down)`), a head on each side it names, as Mermaid 13's text marks
  them; it refused the diagram (`UnsupportedAttribute`).
- ZenUML text draws a `ref(...)` written before any participant as its frame, as Mermaid 13's text does; the text threw
  `ArgumentOutOfRangeException` or refused the diagram as empty.
- Packet text reads `packet.bitsPerRow`, `bitOrder` and `showBits` as Mermaid 13's text does: a row holds the configured bits,
  `descending` numbers them from the right (`7-4` left of `3-0`) and `showBits: false` leaves the bit numbers out; the text kept
  32 bits a row, ascending and numbered. Text meaning: 18 packet configuration cases now read as Mermaid 13's.
- Sequence text boxes an actor's name in a rounded box, created or not, as Mermaid 13's text draws it; it drew the
  stick figure the SVG draws, with the name above. Text meaning: 3 sequence cases now read in Mermaid 13's order.
- Flowchart text draws a label's lines as the SVG and Mermaid 13 do: a blank
  written line and a closing `<br>` go; two `<br>`s in the middle keep their
  empty line.
- Timeline reads Mermaid 13's `timelineRadius`, `timelineLabelOffset`, `timelineEventLabelShift`,
  `timelineScaleColors` and `timelineTintedBoxes` theme variables, each family keeping 13.0.0's values where none is
  set: rounded top corners, the cScale paint (a 3 px `cScaleInv` rule, `cScaleLabel` text, a 4 px axis) and the plain
  boxes (`mainBkg` or the border slot, `nodeBorder` text). Labels sit the label offset below their box top as in
  13.0.0 instead of centred 2 to 6 px off, and the classic `cScaleLabel` colours follow neutral, base and forest.
- A venn title on an authored canvas stays 32 px in a row 48 × width / 1600 high, as Mermaid 13 draws it, and the
  drawing grows to hold a title wider or taller than that row; it was scaled with the canvas.

- ZenUML participants and titles are laid out as Mermaid 13 lays them out. A header is a box of at least 80 by 40 px with
  its 24 px icon left of the name (`zenumlGlyphBand` sets the icon's side; it was above the name, in a header up to 100 px
  high), columns are 20 px apart (they were 50) unless `zenuml.actorMargin` or `NodeSpacing` says otherwise, the back card
  of a collection is up and to the right, databases and clouds are boxes, and a named `@Starter` is a box like any other:
  `zenumlStarterColor` paints the unnamed caller. The title stands in a tab at the frame's top left instead of centred
  above the participants. A guard wider than its fragment widens it, up to the wrap width.
- An agentflow title is drawn where Mermaid 13 draws it: 18 px at weight 400, with its baseline `titleTopMargin` above
  the drawing, the view growing in whole pixels by the padding, the ascent and the margin (50 at the default 25). It was
  16 px bold at the top with the margin under it (43). The lengths `diagramPadding`, `nodeSpacing`, `wrappingWidth`,
  `minNodeWidth`, `useMaxWidth`, the five directions and `accTitle`/`accDescr` are verified equal to 13.0.0's view and
  node boxes (`AgentflowContractTests`).
- Use case diagrams are sized and outlined as Mermaid 13 draws them. A `[rect]` use case is its label block, at least
  `usecase.minNodeWidth` (120) wide, with 16 px across and 12 down (152 by 37.8 for a short label; it was 64.67 by
  33.8). A note is a plain box of its text, wrapped at `usecase.wrappingWidth` and at least `minNodeWidth` wide, with
  10 px round it and a 1.3 px outline (it was a folded sheet wrapped at 200). Boundaries are outlined 1 px and actors
  and use cases 2 px in every theme (the classic themes drew 1 px, the Mermaid 13 themes 2 px for boundaries too).
- ZenUML text that ends in a half-written call, alias or arrow (`A.`, `A as`, `A-`) is drawn with a warning, as Mermaid 13
  draws it, instead of refused. A name missing before a comment is reported at the comment.
- A use case diagram's JSON table is drawn as Mermaid 13 draws it: a grid of outlined cells, 24.1 px a line, with centred
  text wrapped at 200 px and a title row at least `usecase.minNodeWidth` wide. It was drawn as an entity table, with
  36.1 px rows, left-aligned text and a shadow. A table of `{}` shows one row, `{}`, also in text output.
- A `systemBoundary` written again with the same title is the same boundary, holding the members of both blocks, as in
  Mermaid 13; it was refused with `DuplicateIdentifier`.
- A cynefin diagram with `cynefin.width`, `height` or `padding` set is the canvas plus the padding on every side, with
  the title's last line half the padding above the canvas, as Mermaid 13 draws it (`padding: 500` is 1800 by 1600; it
  was 1804 by 1633, with 2 px and a title band added to the padding).
- A Wardley map over `MaxNodes` or `MaxEdges` reports `TooManyNodes` or `TooManyEdges` at the first anchor, component
  or link over the limit, counting every such statement in source order as Mermaid 13 does; the error was at the
  header, and a name written twice counted once.
- Event modeling reads its lengths and weights from `themeVariables`, as Mermaid 13 does: `emBoxRadius`,
  `emSwimlaneRadius`, `emBoxStrokeWidth`, `emRelationStrokeWidth`, `emNameFontWeight`, `emSwimlaneLabelFontSize`,
  `emSwimlaneLabelFontWeight` and `emSwimlaneLabelLetterSpacing` were ignored and each family's own value was always
  drawn. A value Mermaid refuses (a sign, an exponent, another unit, a weight that is not `normal`, `bold` or a hundred)
  keeps the family's value with a warning. A lane label's letter spacing, the default theme's 0.4 px included, is part
  of its measured width; the letters themselves are not yet spread.
- Requirement diagrams against Mermaid 13.0.0 (`RequirementThemeVariableTests`): the requirements are laid out before the
  elements, so an element written first no longer takes the first place and palette slot; a relation's tag sits half the
  marker room nearer the unmarked end (15 from it, 35 from the head) instead of midway; a rank whose boxes only send
  relations stands on one line and one whose boxes only receive them hangs from one; the front-matter title is the
  root's 14 px with its baseline 25 above the drawing (the view grows by 46, it was 16 px in a band of 26.4); markdown in
  a name or a field styles its words (`text: the **bold** text`) and the box is measured with them; and `style`,
  `class` and `:::` reach only the boxes defined before them, `classDef default` only those defined before it, each lost
  statement with a warning. They applied whatever the order.
- An XY chart counts its data points against `MaxNodes`, as Mermaid 13 does, and nothing else: the categories of an
  axis and the plots themselves no longer count, so a chart of 10,000 points with categories is drawn where it was
  refused with `TooManyNodes`.
- A treemap row may sit as deep under a top section as `MaxDepth` allows, and the first deeper row, leaf or section, is
  the error, as Mermaid 13 checks it: a section at the limit was refused, so 100 levels of sections with a leaf under
  them failed, and in SVG and PNG a leaf past the limit was never checked.
- Timeline, ishikawa, tree view, venn and packet limits are counted as Mermaid 13 counts them. A timeline has no edge
  limit and reports an event over `MaxNodes` at its colon; an ishikawa diagram no longer counts its effect, so
  `MaxNodes` causes draw; a tree view checks `MaxDepth` (100 levels by default, in text too, where neither limit was
  checked); venn counts its sets, unions and text nodes against `MaxNodes`; and a packet takes up to `MaxNodes` fields
  in SVG and PNG and 10,000 in text, where the 65th field was refused. A field too narrow for its label past the 64th
  is referenced in two characters (`AA`, `AB`, ...).
- Ishikawa, tree view, venn and packet drawings match Mermaid 13: the ishikawa head is outlined in the line colour, not
  the node border; a tree view highlight runs 8 px past the width so far and widens the canvas, so each later one is
  10 px wider, and a description sits on its name's line, where it sat 5 px high; venn labels, texts and outlines scale with an authored canvas width (they were held between 0.6 and 1
  of their 800 px sizes) and the dark theme keeps the light set colours; and an untitled packet ends a row gap under
  its last row, 15 px lower by default.
- The text drawing of a sankey with a column of more than about 100 nodes, and of a quadrant chart with many points at
  one place, is drawn where it was refused with `DrawingTooLarge`: a cell canvas takes Mermaid 13's 5,000 links instead
  of 128, a sankey grows to the cell path's size limit instead of 512 rows, and a quadrant key line longer than the 240
  columns of the cell path goes on under it (Mermaid writes one long line).
- Flowchart and swimlane labels drop their blank lines and the line breaks at their end, as Mermaid 13.0.0 reads them
  (core `labelSource`, the reader agentflow labels already use): a quoted `"a\n\nb"` is two lines and `"x<br>"` one,
  while two `<br>`s in the middle keep the empty line between them. Node and edge labels were a line taller for each.
- Class namespace titles are class text, measured and drawn in the theme's `fontSize` as Mermaid 13.0.0 does (14 px on
  its default theme; they were 16), so a frame is 2.3 px shorter and a `top-right` or `bottom-right` title ends the
  padding short of the frame where 13.0.0 puts it: 5 px right of centre for a `Payments` namespace round one class,
  from 1.7. The probes (`Payments`; `Shapes` at four places on the default and forest themes; a title wider than its
  class) have 13.0.0's frames and titles to the hundredth.
- ER diagrams against Mermaid 13.0.0 (`EntityTests`): the front-matter title is the root's 14 px with its baseline
  `er.titleTopMargin` above the drawing and the view grows in whole pixels with 8 around it (46 for the default, it was
  36), and a title wider than the drawing widens the view by that 8, not by the diagram padding; the dark theme's boxes
  keep the theme's `#23254a` under their slot borders (it was `#232341`).
- A theme name Mermaid has no theme for draws Mermaid 13's default theme with its warning in every type, from the root
  or the type's own section (`venn.theme` and `agentflow.theme` too), and the name `"null"` draws `base`
  (`ThemeTests`); it drew the classic default.
- Journeys against Mermaid 13.0.0 (`JourneySyntaxTests`): the view is the drawn boxes' plus the margins, so a journey
  without a title is 1 to 61 px less high, one without people 1 px narrower and one with a long legend 10 px less high;
  a journey with no task draws its activity line (it was empty); a score below 0 or above 5 warns, at the score; and
  `%%` in the people is text, as in `Task: 3: Me %% note`.
- Pies against Mermaid 13.0.0 (`PieTitleFittingTests`): the view is the canvas and what is drawn, so a title wider than
  the canvas adds no margin (16 px less), a large title grows the drawing upwards with its baseline at 25, and shares a
  `textPosition` above 1 writes past the canvas are no longer cut off.
- Agentflow against Mermaid 13.0.0 (`AgentflowThemeTests`): tools and actions take the theme's paddings (they were half
  as large again), and a flow without a title has no title band.
- Gitgraph theme variables are read where Mermaid 13 reads them. `gitBranchLabelBkg1` to `gitBranchLabelBkg7` are the
  seven label box slots that go round the branches after the first, so slot 1 fills the second branch's box and the
  ninth's; the ninth branch took no fill, and `gitBranchLabelBkg8` to `gitBranchLabelBkg12` were read as slots Mermaid
  does not have. `gitPaletteColors: true` no longer fills the label boxes of the default and dark themes with the
  branch colour, and the classic themes (forest, neutral, base) no longer ink the first branch with `gitInk`, which
  Mermaid 13 draws nothing with there. Blank runs in a `title` statement are one space.
- Gitgraph colours follow `gitNodeColors` and `gitPaletteColors` as Mermaid 13 does, not the theme family:
  `gitNodeColors: false` on the default and dark themes draws v12's classic paint (commit ids on `secondaryColor` at
  half opacity, tags in `primaryColor`, 2-dash lane lines, 3 px reverse crosses, filled slot boxes); redux draws every
  branch in one ink until `gitPaletteColors: true`, neo outlines its label boxes in the node fill and draws no commit
  label backgrounds, and `gitPaletteColors: false` on neo puts every branch in one ink. A cherry-pick is in the first
  branch's ink (or the text colour) on any branch, and a highlight in a git palette slot has its outer square in the
  inverse colour. Branch label boxes are the name plus 18 and the padding in every family; they were 14 px narrower
  on the default and dark themes. The ninth branch's box takes the second's tint, as the seven label slots go
  round in Mermaid 13; it was filled with its solid colour.
- Git graphs drawn TB and BT follow Mermaid 13.0.0's layout: commit ids turn -45 degrees about their bullet (level with
  `rotateCommitLabel: false`), tags are flags turned 45 degrees beside it, and lanes stand 50 apart, 40 more for turned
  ids and half the branch name more, moved out where a name's box would overlap the one before (106 to 116 px for
  three short names; they were a uniform 96). Commits are 50 apart from 40 below the label boxes, the lines run from
  30 to 40 past the last commit, and the drawing is the bounds of what is drawn with 8 around it. Under the classic
  and neo themes commit ids are measured regular, as they are drawn and as 13.0.0 measures them (theme `fontWeight`
  400); they were measured bold, so their boxes and the lanes round them were about 10 % too wide. The TB and BT
  probes (default, forest and theme-variable cases, turned and level ids, parallel commits) have 13.0.0's views.
- `SecurityProfile.MaxRasterPixels` holds on every path that makes a raster. A diagram drawn as a cell scene
  (`LayoutMode.Cells`, or a type with no pixel layout) skipped the check in `ImageRenderer.Render` and `RenderPng`, and
  `FrameRenderer` never made it; both now throw `ArgumentOutOfRangeException` over the cap, as `RenderPng` did for a
  pixel layout, and `ImageRenderer.Render(Scene, …)` checks it too.
- SVG at a `RasterOptions.Scale` other than 1: the shadow filter's offsets and blur are multiplied by the scale, as the
  shapes are (`drop-shadow(8px 8px 0 …)` at scale 2). They kept Mermaid 13's lengths, so the shadow was half as far
  from its node at scale 2. Scale 1 is unchanged.
- PNG and terminal images: a rounded rectangle whose corner radius is more than half its width or height is drawn with
  the radius brought down to half that side, as a browser draws the SVG's `rx`. It had crossed, pointed ends, and a
  rectangle smaller than the radius was drawn outside its own bounds.
- `FrameRenderer` sends a cell scene's kitty and iTerm2 image with its rows as well as its columns, as `ImageRenderer`
  does, so a frame and an image of the same cell scene are the same size where the terminal's cell is not the size
  the options name.
- Group frames cast the theme's shadow at every depth, as Mermaid 13.0.0's do: flowchart subgraphs, state composites,
  class namespaces, ER subgraphs and block composites, in SVG, PNG and sixel (none in the classic family or under
  `dropShadow: none`). Block shapes cast the theme's own shadow, white on a dark theme.
- Every shadow follows the theme's dropShadow token, as in Mermaid 13.0.0: class and ER boxes, class notes and mindmap
  nodes cast it in redux and neo too, and agentflow frames, drawn without a fill, cast their stroke's shadow in every
  theme that has one. Agentflow neo nodes take the theme's shadow in place of their own four layers.
- Flowchart and agentflow edges with `animate: true` or `animation: fast|slow` are drawn as Mermaid 13.0.0 draws them:
  9 5 dashes with round caps in place of the edge's own pattern, and in SVG a SMIL `<animate>` of the dash offset from
  900 to 0 in 20 s (50 s slow), no script. PNG, sixel and text draw the dashes still. They were solid and reported as
  not rendered.
- Dotted and dashed lines have Mermaid 13.0.0's own dashes, cut square, in every theme: a dotted flowchart, swimlane or block
  edge 2 2, a class note line 2 2, a use case's include, extend and note lines 3 3, a non-identifying ER line 8 8, a
  state's note line 5 5 and its regions' divider 10 10. They were longer or shorter, and most grew with the line's width and had round ends.
- Edge ends have Mermaid 13.0.0's size and gap in flowcharts, swimlanes, agentflows and blocks: `--o` ends in a filled dot (14 px
  in the modern themes, 11 in the classic family; it was a 9 px ring), `--x` in a 2 px cross clear of the box, and the arrowheads of
  swimlanes, agentflows and blocks are the theme's (10.5 × 12.8, 4 px off the box in the modern themes; they were 9 × 8 and touched it).
  `circleArrowheadSize`, `circleArrowheadGap`, `crossArrowheadSize`, `crossArrowheadGap` and `crossArrowheadStrokeWidth` are read.
- Agentflow lines and outlines are as wide as Mermaid 13.0.0's in every theme: 2 px, 1 in the classic family and 0.75 round a flow.
  They were a quarter wider.
- Flowchart shapes as Mermaid 13.0.0 draws them: `bang` has its 14 spikes, `( )` the theme's corner radius (12 in the modern
  themes, 3 in neo; it was 5), and the solid symbols `f-circ`, `fr-circ` and `fork` are outlined and take the ink of a
  node's outline, not the lines'. `fr-circ` is 18 px wide (it was 14) and its disc is filled as a node.
- A mindmap's `))bang((` and `)cloud(` have Mermaid 13.0.0's outline and size: 14 spikes of arcs and ten uneven bulges round a
  larger frame, where ours had many small ones of one size. Mindmaps with either are taller and a little wider.
- Swimlane edges and use case relations draw `animate` and `animation` as the moving 9 5, and follow an author's
  `stroke-dasharray`, `stroke-dashoffset` and `stroke-linecap`. A use case drew none of them, a swimlane cut every dash square.
- Flowchart and agentflow edges with an explicit dash pattern end in round caps, butt on a dotted edge, as Mermaid
  13.0.0 draws them (diagram-flowchart render/render.ts edgeLine); they were all cut square. A linkStyle's
  `stroke-linecap` (butt, round, square) is drawn in SVG, PNG and sixel alike; it was reported as not rendered.
- PNG and terminal images: the dashes of a line over 8 px wide keep their shape at a tight bend and turn the line's own corner, and a wide
  line is round at the outer side of a tight curve.
- PNG and terminal images: dashes lie where the SVG's do. One rule (`StrokeDashes`) gives a dashed stroke's lengths,
  cap and start to the SVG writer's `stroke-dasharray` and `stroke-linecap` and to the painter. The default pattern is
  drawn with round caps, a width shorter per dash, as the SVG writes it (it was cut square, half a width on); an
  explicit pattern is cut square, at the ends of an open line too (they were rounded); a rectangle's pattern starts at
  the left end of its top side and runs clockwise, as an SVG `<rect>`'s does (it started at the top right corner); a
  pattern of no length is a solid line. The SVG is unchanged. Of the 5566 PNGs `png-check` compares, the 683 with a
  dashed stroke change, and the 31 dashed outlines it listed as known differences are the same as their SVG.
- PNG and terminal images, where they drew what the SVG does not: an outline without a width or a height (or an
  ellipse without a radius) is not drawn; a tab in a label is the space a browser shows, not nothing or the
  missing-glyph box; a sector within the SVG writer's whole-turn tolerance is the ellipse, without a seam.
- `FrameRenderer` sends a cell scene in `RasterMode.Cells` to iTerm2 as the cell raster's indexed PNG, the bytes
  `ImageRenderer` sends; it sent the same pixels as an RGBA PNG.
- `tools/profiling` builds in Release again (one cached `JsonSerializerOptions`, CA1869), so
  `tools/benchmarks/corpus.mjs` runs.
- A closed `ScenePath` that crosses one row more than 256 times is filled; it threw `IndexOutOfRangeException`. No
  diagram reaches it (the canvas keeps a path to 256 points), only a scene built in code.
- Git graph LR views are Mermaid 13.0.0's drawn bounds plus the padding (diagram-gitgraph layout/layout.ts
  drawnBounds): label boxes end 35 px before the line's start (5 with level ids) less `gitBranchLabelPaddingX`, ids turn
  -45 degrees about the commit's raw position with v12's width-dependent shift, and tags stand 19.2 px over their commit,
  20 apart. The neo probe is 220 x 146 (was 203 x 136), default and dark 223 x 152 (222 x 143), forest 226 x 147 (210 x
  137). A gap between lanes grows only for the ids of the lane above it (deliberate), so a long id on the last lane
  hangs below it at 13.0.0's 90 px pitch: the long-id probe is 373 x 229, was 373 x 309. With level ids a branch's label
  box ends at least 5 px short of the first bullet, which 13.0.0 runs it into (deliberate).
- Git graph branch label boxes, and tags where the node colours are on, cast the theme's drop shadow outside the classic
  family, as Mermaid 13.0.0 does (diagram-gitgraph render/paint.ts boxFilter, tag.filter): SVG writes the theme's
  `drop-shadow(…)` filter (4px 4px 0 at 0.06 on default and redux, neo's 0 1px 2px, neo-dark's 1px 2px 2px) and PNG and
  sixel draw it. A document's `dropShadow: none` turns it off. They had none.
- Git graphs under the redux, redux-dark, neo and neo-dark themes use those themes' own git palettes (core specs/redux.ts
  NEO_GIT, REDUX_DARK_GIT, neo-dark.ts NEO_DARK_GIT): neo's develop is #9b9bbf, not the default theme's #2dd4bf. A plain
  branch's name is in `nodeBorder` outside the default and dark themes (render/paint.ts laneOf), so neo's main is #000000.
  Their label boxes are outlined in the theme's gradient, as 13.0.0's `theme.outline('nodeBorder')` draws them (SVG writes
  the gradient, PNG and sixel paint the same colours).
- Git graph branch names under the neo themes are set in the theme's 14 px, as Mermaid 13.0.0 sets them (its
  `fontSize`): `main`'s label box is 48.34 px wide and 20.1 high, from 52.67 and 22.4, and the neo TB probe has
  13.0.0's 197 x 147 view.
- Git graph SVG and PNG order the lanes as Mermaid 13 does: a branch without `order:` has order 0 (it took its creation
  index), so the branches without one stay beside the main branch in the order they were made and each ordered branch
  follows. `branch test1 order: 1`, `branch test2`, `branch test3` now draws main, test2, test3, test1, as the text
  output already did.
- SVG: the outline of a whole turn is drawn. A one-slice pie's or donut's outline was written as an arc back to its
  own start (`M225,40 A185,185 0 1 1 225,40`), which a browser leaves out, so the slice had no outline in SVG though
  PNG drew it. A whole turn is now two half turns, and a sector too near a whole turn for its two ends to be written
  apart is the ellipse.
- Cynefin draws each role in Mermaid 13's fifteen `cynefin*` theme variables
  (domain fills, boundary, cliff, arrows, texts, fonts and widths), the dark
  domain fills in dark themes, and modified host themes keep their colours.
- Block composites take their palette slot in redux-color themes, Mermaid 13's
  translucent cluster paint in classic and the leaf paint in default, as
  13.0.0 draws them; an authored fill stays opaque.
- Quadrant charts stroke the outer border and dividers in primaryBorderColor
  when the variables are unset (classic #c7c7f1), as Mermaid 13 does, not in
  the node border.
- Venn draws the title in `vennTitleTextColor` and an overlap's label and a
  text node in `vennSetTextColor` where a document sets them.
- Sequence reads its colour variables (`signalColor`, `actorLineColor`,
  `labelBoxBkgColor` and the rest) in the classic themes too, fills a `rect`
  with no colour or a refused one in `rectBkgColor`, keeps Mermaid 13's palette
  slots and signal-coloured lifelines in default and dark when a document sets
  actor or activation colours, and reads authored `actorRadius`,
  `labelBoxExtraHeight`, `messageEndGap` and `actorFooterPadding`.
- Sequence wraps a message or note label only where it says `wrap:` or the
  document sets `wrap` or `sequence.wrap` to true, as Mermaid 13 does; before,
  an unset `wrap` wrapped long labels at the participant width.
- A document's `fontFamily`, at the configuration's root or in
  `themeVariables`, reaches every diagram type, as Mermaid 13's root `--_ff`
  does; sequence's `actorFontFamily`, `messageFontFamily` and `noteFontFamily`
  too. A family with no built-in table (Georgia, Times New Roman) is named in
  the SVG ahead of the stack that measures it, and a list is measured with the
  first family in it that has a table (`Georgia, Courier New` with Courier
  New's), else the host face or the default one; it takes the place of the redux
  themes' Recursive. `fontFamily: null` keeps an earlier value in every type.
  Before, flowchart and most other types ignored it, and sequence, class,
  ZenUML, JSON, agentflow and event modeling warned and drew the default
  family.
- Sequence reads `boxMargin` where Mermaid 13 does: above each message line,
  below the last row and twice outside a box (`2·boxMargin + boxTextMargin`),
  and wraps a wrapped label between neighbouring participants inside its span,
  as Mermaid 13 does, rather than across the participant width.
- A sequence frame's tab is `labelBoxHeight` plus `labelBoxExtraHeight` (15 in
  the redux themes, 0 in the classic ones), as Mermaid 13 draws it: 20 px in the
  classic themes rather than 35, and 55 px for an authored 40 in default and
  dark rather than 40. A frame without a title no longer reserves
  `labelBoxHeight` above its first row.
- A sequence `rightAngles` self message reaches half the participant width
  (or half its label) right of its lifeline and leaves `boxMargin` out above
  it, as Mermaid 13 draws it; it reached 28 px.
- Sequence drawings take Mermaid 13's vertical room: the bottom margin is
  `diagramMarginY` plus `bottomMarginAdj` (1 unless authored), a self message
  advances 30 px, a title sits in a 40 px band, and a box starts its members
  `boxMargin` and its label down, `boxMargin`/2 above them. 182 of the 225
  Mermaid-valid corpus cases now have 13.0.0's height in its default theme and
  176 in classic (0 and 3 before). Without footers a self message holds its loop
  room, 60 px below its line, in the drawing and around open frames. A
  fragment caption wraps, brackets and all, to the fragment's reach (its widest
  message less `labelBoxWidth` per message, never below `labelBoxWidth`) in
  every theme and whatever `wrap` says, as Mermaid 13 wraps it; it wrapped at
  120 px, or not at all under `wrap: false`. A host too narrow for the full
  spacing still narrows captions to 120 px. An authored `diagramMarginY` is the
  whole top margin, as in Mermaid 13; Diagramma added 2 px to it. Leaving a
  box adds `boxMargin` and `boxTextMargin` to the gap a message or note widens
  and entering one `boxTextMargin`, and a box reaches 2 `boxMargin` into
  `diagramMarginX`, as Mermaid 13 places them; authored box margins did not
  move the columns. In classic without footers the bottom margin is
  `diagramMarginY` below the rows, 2 `boxMargin` above the lifelines' ends, as
  in Mermaid 13; an authored margin left the drawing 20 px taller (239 rather
  than 219 at 30).
- An agentflow or flowchart label tag authored alone (`agentflowEdgeLabelBackground`,
  `edgeLabelBackground`) inks its text by contrast as Mermaid 13 does: the text
  colour where it meets AA on the tag, else black or white. A node with a styled
  fill keeps its node text where it reads; it was black or white by luminance.
- Journey faces stay at y 300 under tall tasks, moving down only where the top
  face would reach a task, as Mermaid 13 places them; they moved 31 px below the
  cards.
- Requirement diagrams read `requirementBackground`, `requirementBorderColor`,
  `requirementTextColor`, `relationColor`, `relationStrokeWidth`,
  `relationArrowScale`, `relationLabelBackground` and `relationLabelColor`; an
  unreadable value warns at its span.
- ER diagrams fill classic attribute rows with `rowOdd` and `rowEven` and ink
  them with `erRowOddTextColor` and `erRowEvenTextColor`, else by contrast with
  the row, and read `erZeroOrMoreCircleOffset` in every theme. ER, requirement
  and class titles are drawn at normal weight, as Mermaid 13 draws them.
- Pie reads `pieTitleTextSize`, `pieSectionTextSize`, `pieLegendTextSize`,
  `pieStrokeWidth` and `pieOuterStrokeWidth`; slice outlines fade with
  `pieOpacity`; a pie with no slices draws its empty circle in
  `pieEmptyStrokeColor` at Mermaid 13's 512 by 450, where it drew only the title.
- A sequence self message's label is centred where its loop leaves the
  lifeline, so it sits left of the loop, and a frame around it holds half the
  participant width (or half the label) either side of that point, as Mermaid 13
  draws it; the label started 6 px right of the lifeline and the frame hugged
  the loop. The gap after its column is half the padded label rather than the
  whole label: a long self label no longer pushes the next column a label's
  width away (one such drawing is 474 px wide, as in 13.0.0; it was 576).
- A sequence half arrowhead (`-|\`, `-//`, `/|-` and the rest) is v12's marker as Mermaid 13
  draws it, 10 by 8 px (a stick 7 by 7) with the line stopping short of it, and it
  turns with the line: its top is on the left of the message's travel, so below
  a message drawn leftwards, and a reversed head keeps the travel's side. It
  was 9 by 5 px and kept its top above the line whichever way it pointed. A
  central connection's circle is filled with the signal colour, as Mermaid 13
  draws it, rather than outlined.
- Swimlane-beta lanes are coloured by each lane's place among every subgraph, as
  Mermaid 13 colours them; nodes outside every subgraph get an untitled lane of
  their own; steps draw their number badges; edge labels are tags bordered in
  the edge's colour; click links, tooltips and callbacks bind to nodes in lanes;
  an embedded diagram keeps its frame; and the title is the flowchart's
  (18 px, normal weight, `titleTopMargin` honoured).
- Flowcharts: `classDef default` styles every node but no subgraph;
  `titleTopMargin` is the distance from the title's baseline, as in Mermaid 13
  (the drawing sat 8 px under the title box); the Mermaid 13 theme's nodes keep
  their padding under `flowchart.padding` (they grew with it), and
  `flowchartEmbedFrameBkg` fills an embedded diagram's frame.
- Architecture reads `archEdgeWidth` and `archGroupBorderWidth`, draws the heads
  in `archEdgeColor` when `archEdgeArrowColor` is unset, and keeps the default
  theme's group border when other theme variables are written (it took the node
  border).
- A sequence message label sits where Mermaid 13 puts it: its last baseline the
  message font's em plus `boxMargin`, less 10 px and half the `wrapPadding`,
  above the line (9 px at the defaults), never reaching below it, and lifted
  2 px clear of a sequence number it would cover. It sat about 10 px higher.
  A filled head beside a central connection is Mermaid 13's 10 by 10 px and
  stops 4 px short of the circle; it was 9 by 8 px and touched it. A half
  head beside one ends 4 px back from where it ends without one (5 before). A self
  message holds half the participant width either side of where it starts, so
  one inside an activation widens the drawing past the bar (455 px wide, as in
  13.0.0; it was 450).
- Every sequence participant kind takes Mermaid 13's 150 px column, its symbol
  drawn in it as Mermaid 13 draws it: a boundary, control, entity, database,
  collections or queue took its symbol's width, so the eight kinds drew 1220 px
  wide against 13.0.0's 1650. Every participant is the tallest one's height in
  every theme, and the rows start below a name that hangs under a classic symbol.
  The redux family's symbols stand on the glyph band, which `actorGlyphBand` now
  sets: a row is max(65, band + 6 + name + 6) tall, and 0 draws the classic
  symbols (297, 286 and 332 px at 0, 30 and 60, as 13.0.0's 297, 285 and 331).
  A filled, async or cross head is v12's marker placed as Mermaid 13 places it,
  on a line that stops the lifeline's half, `messageEndGap` (3 in the redux
  family) and 3 px short, 4 more at a central circle: the filled head 10 by 10
  with its tip 4.9 px short (1.9 classic), the async head a filled dart, the
  cross 7.5 px. The filled head was 9 by 8 and touched the lifeline. A classic
  drawing with a box and no footers ends `boxMargin` and `diagramMarginY` below
  its rows (10 px short with a margin).
- A sequence message line starts at its lifeline's 1 px half, as Mermaid 13
  starts it (it started on the lifeline), and a half head's line ends 4 px
  (solid) or 1 px (stick) short in the classic family, where the redux family's
  7 and 4 are; it took the redux gap in every theme. A box under mirrored
  participants ends `boxMargin` below the footer row's bounds (it was 10 px
  short), and the drawing grows to hold it at a small `diagramMarginY` (344 px
  high at 0, as in 13.0.0; it was 335). Without footers, a redux drawing with
  a box ends at its box as one without does (270 px high, from 290).
- A Gantt `%s` or `%Q` axis before 1970 wrote its minus sign in the machine's culture; it is Mermaid's `-` unless the host
  chooses a culture.
- A document's `themeVariables.dropShadow: none` (any case) takes the theme's
  drop shadow away from flowchart, state (states, notes and composites),
  class, ER, mindmap and block, in SVG, PNG and cells, as Mermaid 13's
  renderers do; before, only agentflow and JSON read it. Mermaid 13.0.0 keeps
  its theme's shadow for any other value a document sets (an init or
  front-matter `drop-shadow(…)`, valid or not; only the site configuration's
  value reaches its `--_ds`), and so does Diagramma.
- State paints composites from the theme's palette where `stateCompositePalette`
  is on (each composite's outline and title band in its slot, a styled one
  skipped), fills an embedded diagram's frame with `stateEmbedFrameBkg`, and
  in the default theme fills a nested composite's body #f9f9fb, in the dark
  theme every body and title band #16141f, as Mermaid 13 does.
- Class draws multiplicities in `classTerminalFontSize` (11 px), inks relation
  labels in `classEdgeLabelColor` (else textColor) rather than `classText`, and
  inks a lollipop's interface name in `classText`, as Mermaid 13 does.
- State draws composites in the classic family as Mermaid 13 does: the body
  in the canvas colour, a nested body in `nestedBkg` (#f0f0f0 in classic),
  the title band in the box fill, and a styled composite's band in its
  authored fill. Labels wrap at Mermaid 13's 120 px when `wrappingWidth` and
  the host's wrap width are both unset.
- Class draws a lollipop as Mermaid 13's 12 px circle filled with the box
  fill, dashes `..` relations and note lines 3 on 3, and reads the six class
  marker variables (`classMarkerStrokeWidth`, `classFilledMarkerStrokeWidth`,
  `extensionMarkerLength` and the three marker gaps).
- Class pads each part of a box by `class.padding` (it had been 1.2 times
  the setting), `hideEmptyMembersBox` leaves out every empty compartment,
  methods under an empty attributes compartment are padded as attributes
  are, and the classic family inks class text and multiplicities in
  `primaryTextColor`, as Mermaid 13 does.
- Wardley draws each role in Mermaid 13's colours: `canvasBkg`,
  `canvasLineColor` and `canvasTextColor` (flat or under `wardley.`), the
  classic pins (#333333 lines, #131300 text) and the dark family's fills and
  #ff6b6b evolution arrows. Notes are 11 px bold, accelerator labels and
  annotation numbers 10 px bold, an annotation box is sized as Mermaid's,
  link labels run along their line, joins, links and trends are dashed 4 4,
  6 6 and 4 4, the grid 2 6, and stage names follow `axisFontSize` alone.
- Flowchart inks the filled circle, the stop circle and the fork bar in an
  authored `flowchartSymbolColor`, as Mermaid 13 does; a style still wins.
- ZenUML draws each role in Mermaid 13's theme variables and per-theme rules:
  the 19 `zenuml*` colours (a `zenuml*` variable wins over the shared one),
  a rounded frame in the page colour, dashed lifelines, fragments outlined
  over an opaque caption tab, solid branch lines, and 3.5 px corners with
  1 px strokes.
- Timeline paints tinted boxes (default and dark themes) in an authored
  `timelineSlotFill<n>` and `timelineSlotBorder<n>`, and keeps their labels
  in the text colour when the source writes any theme variable.
- Gantt keeps both actions of a `click` that has a link and a call (Mermaid
  13 binds both; only the link was kept), and in the modern themes draws a
  clicked task's label bold in #003163, as Mermaid does.
- State draws each role in its Mermaid 13 theme variable: `stateBkg`,
  `stateLabelColor`, `compositeBackground`, `altBackground` (nested
  composites), `compositeTitleBackground`, `compositeTitleColor`,
  `transitionColor` (lines and label borders), `transitionLabelColor` and
  `stateChoiceRadius`; a class or style still wins. `classDef default` is
  refused at its id, as Mermaid 13 refuses it in a state diagram.
- A railroad special is drawn in Mermaid 13's tertiaryColor with a dashed
  tertiaryBorderColor border (white and light grey by default), not the note
  yellow, with the nonterminal text colour; in the classic themes terminals
  take clusterBkg and nonterminals mainBkg, which were swapped. The eleven
  `railroad*` theme variables now reach their role. In the classic themes a
  terminal is outlined in secondaryBorderColor (#eeeebc in classic, not the
  cluster border #aaaa33) and labelled in secondaryTextColor, and a
  nonterminal labelled in primaryTextColor, as Mermaid 13 draws them.
- A use case's oval is its label block with Mermaid 13's 20 px inset each
  side, the block at least `usecase.minNodeWidth` wide and wrapped at 120:
  a `minNodeWidth` of 300 drew 40 px narrower than Mermaid, a bold label
  15 px wider, and a long label never wrapped. The ten `usecase*` theme
  variables now draw their role (actors, use cases, boundaries, include and
  extend lines and tags); only the two edge label ones were read.
- Use case relation labels are 10 px whatever the font size, in a tag
  outlined in their line's colour; in the default themes include and extend
  lines take the palette's sky blue and orange; `--o` and `o--` end in a dot
  in the line's colour, not a ring; and an actor's figure takes an authored
  `stroke-width`, as Mermaid 13 draws them. Every use case row is now
  verified against Mermaid 13 except `useMaxWidth` and six audit rows.
- ZenUML reports a `try`, `catch` or `finally` without its block at what
  follows the line break, and an argument list, condition or header left
  open before a line that opens with `(` at that `(`, as Mermaid 13 does:
  1,074 of 1,074 rejected sources now fail on Mermaid's line, 1,072 on its
  column. `if(ready) Api.read()` stays refused (a deliberate difference).
- `zenuml.theme` no longer sets the theme: Mermaid 13's zenuml section has no
  `theme` key, so it is dropped as an unknown key (`ConfigUnknownKey`).
- Three hostile sources no longer throw: a wardley `note` at the end of the
  text is an `InvalidNote` error at the end, as Mermaid 13's parser fails
  there; a treeView name ending in `.` under `showIcons` draws with no
  extension icon; and a `gitGraph TB` or `BT` with no commit (only
  `accTitle`) draws its branches, as Mermaid 13 does.
- A kept link percent-encodes its Unicode format characters (BiDi
  embeddings, overrides and isolates, LRM, RLM, ALM, tags): a browser reads
  `%E2%80%AE` as the same URL, but a host showing the link cannot be made to
  reorder it, as `https://ok.example/` + U+202E + `gpj.exe` did.
- Cell text has one gate: every scene's cells turn C0 controls but line
  feed, DEL and C1 controls (the 8-bit CSI and OSC among them) into U+FFFD,
  whichever parser made the text, so no future path can write a terminal
  control sequence. The parsers already rejected them.
- A document keeps at most 1,000 diagnostics, then one `TooManyDiagnostics`
  warning at the end of the text; the first error of each kind is kept past
  the cap, so a dropped error still keeps the diagram from drawing. An
  embedded diagram's report reaches its host through a set rather than a
  scan of every host diagnostic, so many blocks stay linear.
- A state statement led by `state` alone on the line before, such as
  `state` then `e t{`, is an `InvalidIdentifier` error at the words; its
  parse never ended.
- A graph with nothing to place under `layout: grid`, `tidy-tree`,
  `compass` or `swimlane` (an empty usecase, ER or requirement diagram) is
  drawn with its margins alone, as in Mermaid, instead of measuring an
  infinite height whose `GetSize` threw `OverflowException` from
  `RenderSvg`. Any other arranged size that is not a finite, non-negative
  number is a `LayoutFailed` error, and `CanRasterize` refuses one.
- An xychart number with a directive inside it (`-%%{t}%%2`) is read without
  the directive, as Mermaid removes directives before it lexes; it threw
  `FormatException`.
- A kanban shape-data anchor with no name (`b@{&}`) is an `InvalidYaml`
  error, as js-yaml rejects it; it read as an empty key and threw
  `IndexOutOfRangeException`.
- A treeView `title` followed straight by a directive (`title%%{i}%%t`)
  no longer puts its text past the end of the line, which threw
  `ArgumentOutOfRangeException` at arrange.
- A raster over 16 megapixels is reported, not only thrown: arrange warns
  `RasterTooLarge` when the raster at scale 1 is over the cap (the SVG is
  still drawn), and the new `PixelScene.CanRasterize`,
  `PixelScene.MaxRasterPixels` and `ImageRenderer.TryRenderPng` refuse it
  without throwing. `Rasterize` and `RenderPng` keep throwing
  `ArgumentOutOfRangeException`, now documented.
- A configuration number from front matter or `%%{init}%%` is held to its
  key's range (lengths ±16,384 px, font sizes ±1,024 px; counts uncapped);
  past it the value is set to the bound with a `ValueOutOfRange` warning.
  `gantt.barHeight: 1e7` asked for a raster of gigapixels.
- An HTML tag with an unclosed quote in a label (`<img '` repeated) is read
  in linear time: the link reader found the line's last `>` once per tag,
  so 400,000 such tags took minutes; now 0.1 s.
- A boxed treeView line whose description is empty (`├s ## `), a venn
  size with a directive inside it, and a cell-layout graph with no node
  no longer throw (found by fuzzing).
- A C4 person wider than the default 216 px, by `c4.width` or a long
  label, has a bigger head (0.23 × its width, 16 to 80 px) and a body at
  least 0.6 × its width tall, as Mermaid 13 draws the person figure; the
  head stayed 49.68 px and the body as tall as a default person's.
- Kanban icons sit beside the item's title in a square one title line high,
  centred with the title in a column header, as Mermaid 13 places them
  (they were drawn above the title), and an icon no host resolves is drawn
  as Mermaid's `?` square (#087ebf with a white `?`) instead of nothing.
- A gantt with `theme: default`, or with `themeVariables` and no theme,
  outlines its tasks and draws its `vert` markers in Mermaid 13's default
  `primaryBorderColor` (`#6a6fdc`), as a gantt with no theme does, not
  the redux family's `#28253d`.
- A state note whose side is neither `left of` nor `right of`, such as the
  half-typed `note l` at the end of the text, is an `InvalidNote` error at
  the side, where Mermaid 13's lexer fails; it threw
  `ArgumentOutOfRangeException`.
- JSON and YAML tables take their unset colours from Mermaid 13's theme
  table in every theme: under the classic themes a table is drawn on
  `mainBkg` with `clusterBkg` headers and a `primaryBorderColor` outline at
  every depth (no longer the indigo depth palette); under Mermaid 13's
  default its headers are the Tailwind-50 slots, under its dark theme they
  are `clusterBkg` on the page's colour. Text is `primaryTextColor`, a value
  colour that misses 4.5:1 falls back to `textColor`, the swatch border is
  `primaryBorderColor` and the folded-row dots `clusterBorder` where they
  read. An authored `primaryBorderColor` or `clusterBkg` no longer
  overrides a theme's palette.
- JSON and YAML values start at their column when wrapped, a folded YAML
  block (`>`) is drawn on one line with its line breaks escaped, as
  Mermaid 13 draws it (only a literal block keeps its lines), and a string
  ending in an escaped line break is no longer put in quotes.
- Mindmaps read Mermaid 13's mindmap theme variables: `mindmapSectionFill1`
  to `11` and `mindmapSectionBorder1` to `11` paint a section's tinted
  nodes, `mindmapRootStrokeWidth` and `mindmapRootFontWeight` the root's
  ring and label, and `mindmapTintedNodes`, `mindmapOutlinedNodes`,
  `mindmapRoundedNodes` and `mindmapBorderEdges` switch between the
  tinted, outlined and filled looks as Mermaid's paint rules do (the
  filled root takes Mermaid 13's `git0`). The tinted root is ringed in
  `lineColor` even under an authored `cScale`, and an authored `cScale<n>`
  replaces only its own slot's tint.
- `mindmap.maxNodeWidth` is clamped to 120 to 1200 px when laying out
  nodes, and `mindmap.padding` no longer pads the rounded and Mermaid 13
  theme shapes, which Mermaid 13 pads by fixed amounts; it still sets the
  margin and pads the classic default, circle, hexagon, cloud and bang.
- c4-beta cards fill the page's background, as Mermaid 13 draws them,
  instead of a pale blue-grey; boundaries are no longer filled, so they
  show what lies under them (an authored boundary fill still draws), and
  every boundary, a deployment node's too, is framed in Mermaid's 7 7
  dashes.
- Kanban reads its theme variables in every theme, as Mermaid 13 does:
  `kanbanColumn<n>` and `kanbanColumnStroke<n>` under the classic themes
  too, `kanbanColumnLabel<n>` for a column's title and icon,
  `kanbanColumnOutlined`, `kanbanColumnStrokeWidth` and
  `kanbanLowPriorityColor`. A column title with no label colour takes the
  page's text where it reaches 4.5:1 on the column, else black or white,
  so a dark `kanbanColumn<n>` no longer hides its title.
- Under `layout: swimlane` a long edge between nodes of one lane no longer
  runs straight through the nodes between them: as in Mermaid 13, the
  centered straight-line fast path is taken only where neither end is spread
  off its face's middle.
- `layout: tidy-tree` draws a tree whose groups interleave (2,000 nodes across
  50 groups) instead of failing: Mermaid's group separation cannot part such
  groups and grows the drawing past any float (Mermaid 13 draws 100 services
  in 5 such groups 1.45e9 px wide); once it grows past every box side by side
  it is undone and the groups overlap.
- An architecture group without a title draws no title in SVG and PNG, as in
  Mermaid 13, instead of its id; text output still shows the id.
- A `%%{…}%%` directive written inside a label is cut from it in
  architecture, C4, class, git, packet, pie, quadrant, radar, treemap, tree
  view, venn and xychart labels too, as Mermaid 13 cuts directives from the
  whole text before lexing (core `source-view.ts`): `ab%%{init: {}}%%cd`
  draws `abcd`. Wardley, railroad and cynefin cut it as well: a wardley
  name or a railroad rule name with a directive inside is no longer an
  error, and a cynefin item no longer draws it.
- Block: a text that ends inside a string reports `UnterminatedString` at
  its quote, and one that ends inside a shape or block arrow
  `UnterminatedShape` at its opener, as Mermaid 13 reports the innermost
  opener left open (`a[x` was `InvalidShapeLabel`, `a<["x"`
  `InvalidDirection`).
- Wardley: a pipeline component whose `<pipeline>_<name>` id a declared
  component already has is one node with it, at the pipeline child's place
  and with its label, without the component's inertia and strategy, as
  Mermaid 13 merges them (`parser-pipeline-id-collision`); both were drawn.
  The annotations box lists only annotations with text, and is not drawn
  without one (layout.ts `annotationsBoxOf`); an empty one was listed as
  `3.`.
- A written `\n` in a quoted git branch name breaks the label, as Langium's
  string converter reads it (shared `common-values.ts` `unquote`); it was
  drawn as a blank.
- An agentflow tool node and a flowchart subroutine (`[[ ]]`) are at least
  120 px wide around their label, as every other shape is, with Mermaid
  13's subroutine padding and 8 px frames (agentflow `prepare.ts`
  `measureNode`, flowchart `framedRect`). In every theme they were sized
  without the least width.
- A swimlane edge label no longer lies over the tasks it joins. Labels are
  anchored on the route as Mermaid 13 anchors them (swimlane
  `labelAnchoring.ts`): on a middle segment, inside a lane and clear of
  nodes, other edges, labels and the route's ends; and two tasks side by
  side on a rank move apart until their label fits between them.
- Gantt charts follow Mermaid 13 more closely: the title's last baseline
  sits on `titleTopMargin`; with `numberSectionStyles` above 4, bars in
  slot 4 and up take the text colour and no outline; the tinted bands are
  Mermaid's indigo mix (the box border half over the page, 80% in dark)
  rather than a near-white tint, with a white alternate band in dark too;
  `vert` markers and their 15 px labels are drawn in `vertLineColor`
  (`DiagramTheme.GanttVertical`), not the task outline; and a section
  name's lines are 1 em apart.
- Quadrant point labels hang `pointTextPadding` (5) below their point,
  centred on it, as Mermaid 13 hangs them, instead of moving above or
  aside to avoid other labels; one at the edge stays inside the square.
- Sankey labels pushed apart to keep their lines clear also move back up
  from the drawing's foot, so a column whose labels fit keeps Mermaid's
  height (the energy sample 400 px tall, was 456; Mermaid 407).
- Gitgraph branch label and tag boxes use Mermaid 13's sizes (text plus
  18 and the padding; text plus 2 above and below), and a JSON row's
  `normal` line height is 1.15 em.
- A block edge is drawn as Mermaid 13 draws it: a straight segment between
  the two blocks' centres, clipped at both outlines, with its label in a
  rounded tag bordered in the line colour that slides along the edge off
  other blocks. An edge that would pass through the middle of another block,
  or a parallel edge with no room beside the others, keeps a route around.
  Under Mermaid 13's default theme edges are as wide as the block outlines.
- An event modeling relation that meets another box takes Mermaid 13's
  detour: one vertical column clear of the boxes between, with the fewest
  jogs, instead of a loop round the right of the diagram.
- A mindmap edge narrows with its parent's indent, as in Mermaid 13.
- A tree view reads its colours and label size from
  `themeVariables.treeView` (`lineColor`, `labelColor`, …) and the new
  `treeViewDirLabelColor`; under Mermaid 13's default theme its guide lines
  take the node border colour and directory names their own indigo.
- A ZenUML message's text sits on its arrow and its number left of the
  leftmost lifeline, as in Mermaid 13.
- Wardley links, trends and pipeline joins are 1 px wide under Mermaid 13's
  themes, as Mermaid draws them.
- ZenUML input Mermaid 13 draws with a `ZENUML_INCOMPLETE` warning is drawn
  so here too, with an `UnbalancedBracket` or incomplete-fragment warning: a
  `(` never closed before the end of the text takes the rest as its argument
  or label (a nested `if` condition is still refused, as Mermaid refuses it);
  a fragment header followed by a comment or `;` and then a block is an empty
  frame, the comment notes the block, and the block is an anonymous section;
  `else "Other" { … }` is an empty `else` beside a self-call named `Other`; and
  a `%%{` never closed inside arguments is the same warning as elsewhere. A
  `(` left open before a line break is still refused (see the deliberate
  differences).
- A class name whose backtick is never closed at the end of the text
  (``class `A``) is read to the end with an `UnterminatedString` warning, as
  Mermaid 13 reads it, instead of being refused.
- A header no parser takes is reported where Mermaid 13 looked for it, past
  front matter, directives and comments, instead of at the start of the text.
- A C4 diagram is laid out on Mermaid 13's grid under every theme and page
  width: its elements four to a row and its boundaries two to a row, in
  statement order. Before, the grid was taken only under the Mermaid 13 theme,
  and a page narrower than the grid took columns away, which drew long loops
  and about twice Mermaid's crossings.
- Architecture edges into one side of a service meet the side's middle and
  merge into one trunk under one arrowhead, as Mermaid 13 draws a fan-in;
  routes take Mermaid's compass cases (straight, one bend, a turn midway, or a
  lane round both ends); services aligned across groups share their column or
  row; and an edge between a group and a group inside it goes round the outer
  group instead of through the inner one. Ends that carry two captions, or
  edges in and out of one side, are still spread so each reads.
- A journey section named `""` is drawn with its quotes in SVG, PNG and
  terminal output, as Mermaid 13 draws it, instead of being refused.
- A class diagram's bare name followed on its line by a keyword (`A class B`,
  `A style …`, or `direction TB` after a U+2028) is refused at the keyword, as
  Mermaid 13 refuses it.
- A mindmap node right after two blank-or-comment runs in a row (a bare `%%`
  line between blank lines) is refused, as Mermaid 13 refuses it; before, this
  applied only right after the header.
- Agentflow SVG and PNG edges run at right angles with 5px rounded corners, as
  Mermaid 13's layered engine routes its `rounded` curve: ends spread 16px
  apart along a side and slide until the line runs straight, turns that share a
  gap between ranks take separate tracks, and a label sits on
  its line. Connector links draw as fine square dots, flow frames have
  Mermaid's 10px corners, 0.75px border, soft shadow and 20px padding, a frame
  title moves off a line that crosses it, and steps take the redux themes'
  12px corners.
- Journey and timeline SVG and PNG labels are read as their terminal labels
  are, as Mermaid 13's SVG reads them: quotes and bare backticks are drawn as
  written, and only `` "`…`" `` is markdown unless `markdownAlwaysOn` is set.
  A tag drawn as written shows its `="x"` attributes as `='x'` in every type
  but ZenUML, as Mermaid does; flowchart, class, state, ER, C4, architecture,
  kanban, journey, pie slices and quadrant titles and axes showed `"`.
- Timeline SVG and PNG labels draw their bold and italic in the title,
  sections, periods and events, as journey's do. A word wider than its column
  stays whole and widens the column, as Mermaid 13 breaks timeline labels only
  between words; it is still broken when the diagram is fitted to a narrow width.
- Mindmap, journey and timeline terminal text now matches Mermaid 13's on its
  label fixtures. Journey and timeline labels follow Mermaid's label reader:
  quotes and bare backticks are drawn as written, and `markdownAlwaysOn` reads
  every label as markdown. A tag's `="x"` attributes show as `='x'`. Mindmap
  list items are indented as Mermaid indents them, with `-` bullets in ASCII,
  and front matter titles collapse spaces, drop blank lines and wrap as
  Mermaid's do. ASCII output keeps zero-width characters. Fifteen journey,
  timeline and mindmap text goldens are now in the meaning set, up from two.
- Meaning fixes against Mermaid 13 across types, among them state notes,
  empty diagrams, xychart reversed ranges and legends (`~T~` in xychart labels
  is kept as written), gantt sections, sequence box colours and journey text.
- Meaning and error-position fixes against Mermaid 13 found by the new
  projections: a comment line inside a use case markdown string is cut; a
  wardley component name with `<br>` keeps it in its id, and a link between
  two components on the same point is left out; `union A,A` in a venn leaves
  the set as it is; cynefin strings read escapes as Mermaid's shared string
  rule does; a tree view name shows `fa:fa-car` as written. A ZenUML error at
  a quoted string or an annotator, and an agent flow's repeated quoted YAML
  key, are reported from the quote or `@`, where Mermaid reports them.
- A gantt task whose excluded days leave no working day fails only when it
  spans a day.
- A class diagram with namespaces or notes on cells no longer starts with
  blank rows and columns, and a class box on its top level keeps its last
  member above its bottom border.
- The first error is on Mermaid 13's line for every rejected corpus case.
- Errors in wardley, radar, usecase, xychart, gitgraph, treemap, packet, pie,
  cynefin, journey, gantt, mindmap, flowchart, block, c4 and sequence are
  reported at the token that did not fit, as Mermaid 13 reports them, rather
  than at the start of the statement; text that ends inside a shape or string
  is reported at its opener, and a header that starts with `flowchart`,
  `graph` or `block` but is none of them after that word: the first error is on
  Mermaid's column in all 2,561 rejected corpus cases, class included (was 1,957). A gantt task that is both `crit` and `done` (or `active`) is filled
  as done (or active) with the critical border, as in Mermaid 13.
  Architecture errors are at the token that does not fit. Unclosed front
  matter is one error at the end of the text, with no errors for its lines.
  An unclosed sequence `@{` and a C4 `$name` with no `=` also fail at the
  end of the text. Agentflow unknown shapes are at their `@{`. Flowchart shape
  data reports a YAML error before a bad shape, and kanban reports a tab in
  data indentation on its line. Block `accDescr {` fails at its text.
- Class diagram errors are on Mermaid 13's column in all 68 rejected corpus
  cases (was 9): `note` without a string fails at the token after it, an
  unclosed class body at its `{` and an unclosed note at its quote, an
  unclosed `click … call` at `call` or its `(`, an empty label at its `:`, a
  bad class name at its first bad character, and a label stop inside a
  `%%{…}%%` directive is skipped, as Mermaid cuts directives before lexing.
  A blank such as U+2028 after `classDiagram` ends the header word.
- Usecase runs its model checks after syntax errors too and reports invalid
  `json` tables as `InvalidJson` where the JSON goes wrong. Quotes in tag
  attributes no longer end a label string, and a statement that starts with
  `o--` or `x--` is rejected, as in Mermaid 13.
- Use case notes stay outside a system boundary, also when their use case is
  in it, as in Mermaid 13.
- Kanban: a repeated column id written with a shape gives the column its
  label (Mermaid 13 keeps the column where it was first written).
- Wardley maps draw the stages of the last `evolution` statement only.
- Ishikawa diagrams draw no front-matter title (the effect overrides it, as in
  Mermaid 13); it stays the scene heading.
- A flowchart `direction` outside every subgraph is a warning and ignored, as
  in Mermaid 13, instead of an error.
- Flowchart links read as Mermaid 13's lexer reads them: a line that starts
  with a link (`--> C`, `-- text --> C`, `-.-> C`, `x--> C`) continues the
  chain on the line above, and a dotted link may open with its dot (`.->`,
  `<.->`, `.-`, `x..-o`).
- A flowchart `class C* teal` styles the node named `C*`, as in Mermaid 13;
  it no longer fails the render. `*` is an id character there, not a pattern.
- A block span over 1,000 columns, or a `space` over 100,000 cells, is cut to
  that with one `BlockTruncated` (MD332) warning, as Mermaid 13 cuts it (its
  `BLOCK_TRUNCATED`). Spans over 64 columns no longer fail the render: the
  layouts cut them to 64 with a `ValueOutOfRange` warning, as they cut a
  `space`.
- Gantt axis ticks fall where Mermaid 13's d3 time scale puts them: about
  ten at round times, weeks starting on Sunday unless `weekday` says
  otherwise, and `tickInterval` steps counted as d3's `every` counts them.
- Class diagrams read `class.hierarchicalNamespaces`: when false, each written
  namespace is one flat group titled with its qualified name, as in Mermaid 13.
- Sequence diagrams draw a destroyed participant's bottom box on its
  destroying message, which ends at the box, as Mermaid 13 does when actors
  are mirrored; without mirrored actors the lifeline still ends in a cross.
- Git graphs tag a cherry-pick of a merge `cherry-pick:<id>|parent:<parent>`,
  as Mermaid 13 does.
- ZenUML `if` and `opt` frames head their condition with "if"
  (`alt [if ready]`), as Mermaid 13 does.
- The support matrix lists two more deliberate differences: `info` shows
  Diagramma's version, and chart axes leave out tick labels that would overlap.
- A mindmap `::icon()` that no glyph is found for (no icon resolver, or the
  resolver has none) is written as text in the node's icon slot, left of the
  label (above it in a circle) and fitted to the glyph square, as Mermaid 13
  shows it; it was left out. Pixel output only; the terminal keeps its subset.
- Class namespace titles are no longer broken inside words: as in Mermaid 13,
  a title is laid out on one line and its group widened to fit it, also when
  relations cross into the group. Only a host narrower than the title, or a
  title over 512 characters, wraps it.
- Gantt charts read `gantt.tickInterval` and `gantt.weekday` from front
  matter and `init` configuration. As in Mermaid 13, a `tickInterval` or
  `weekday` statement wins over them, a value must be a string that is not
  empty, and a weekday Mermaid doesn't know (written in other than lower case
  too) starts weeks on Sunday. A `tickInterval` whose count starts with 0 is
  not read, as in Mermaid 13.
- Gantt axes in the Mermaid 13 style label every tick, as Mermaid 13 does,
  repeating a date on ticks hours apart; a label is still left out where it
  would overlap the one before, and the last one may reach into the right
  padding. A task label that does not fit its bar goes right of it unless it
  would pass Mermaid's edge, 37.5 pixels past the axis, instead of being cut
  short or moved left at the axis's end.
- Flowchart edges between a subgraph and one of its own members are drawn
  through the subgraph's border, as in Mermaid 13, instead of being left out.
- A flowchart edge's generated id (`L_A_B_0`) takes `@{…}` metadata as a
  written id does, instead of making a stray node.
- Gantt axes use `gantt.axisFormat` from the configuration, and `%d` for
  `dateFormat D`, when no `axisFormat` statement is written.
- gitGraph draws its title, and draws commit ids, tags and branch names as
  written (only entity codes are decoded).
- A state takes its shape from its first mention: `A --> f` then
  `state f <<fork>>` keeps `f` a plain state, as in Mermaid 13.
- Requirement and element names read as plain labels when
  `markdownAlwaysOn` is off: tags draw and a quoted markdown string is
  still markdown.
- Treemap leaf labels fit as Mermaid 13 fits them: past 20 leaves small
  leaves keep a small label, cut with `...`; below it a label too wide for
  its leaf is left out rather than wrapped.
- JSON and YAML boxes are headed by their key (`geo`, `addresses[0]`), as
  in Mermaid 13, instead of their full path.
- C4 beta style colours with an alpha channel (`#ff000080`, `#cf0a`,
  `rgba()`, `hsla()`) are drawn over what lies under them, as Mermaid 13
  draws them, instead of being reported as not rendered.
- A short xychart keeps its axes: Mermaid 13's default 50% plot share is
  reserved when `plotReservedSpacePercent` is not written, so the title and
  axis parts are given up one by one, in Mermaid's order, instead of all the
  axes at once.
- Flowchart edges with `@{ step: n }` draw their step number in a badge
  beside the line when `flowchart.stepNumbers` is on, placed as Mermaid 13
  places it, instead of being reported as not rendered.
- Treemap SVG and PNG labels draw their tags, `\n` breaks and markdown
  strings (or every label under `markdownAlwaysOn`) in bold, italic, code
  and sub/superscript, as Mermaid 13 does; a section header keeps its first
  line with `...`, and sections whose names read alike keep their own colours.
- Gantt SVG and PNG section names and titles draw their tags and markdown
  strings (or every label under `markdownAlwaysOn`) in bold, italic and code,
  and bare backticks as written, as Mermaid 13 does; task texts are read the
  same way, and two sections whose names read alike keep their own bands.
- `theme: classic`, `classic-dark` and `auto` are read as Mermaid 13 reads
  them: `classic` is v12's lavender theme, `classic-dark` v12's dark theme and
  `auto` the default theme, with no warning.
- A kanban card's priority bar takes Mermaid 13's four colours under every
  theme (red, orange, blue and light blue); classic themes drew Very High and
  High alike in red and Low and Very Low alike in green.
- `sequence.hideUnusedParticipants` is read: a participant no message, note or
  activation names is not drawn, in pixels and in cells, and a box left with
  no participant takes no room.
- `gitGraph.mainBranchOrder` and `gitGraph.rotateCommitLabel` are read: the
  main branch takes its place among the ordered branches, and
  `rotateCommitLabel: false` sets commit labels level and centred under their
  commits instead of turned -45°.
- A `<sub>` or `<sup>` in a label no longer makes every line of the label
  about 1.8 em tall: as in Mermaid 13 the lines keep their line height and
  only the script run is shifted.
- First errors are reported where Mermaid 13 reports them in more sources:
  after a header keyword with text glued to it (`classDiagram-`,
  `erDiagram:`, `gantt-`, `json x`, `swimlane-beta`), at the opening
  brace or name of an unclosed state, block or ER group (a use case
  boundary at the end of the text), at the
  start of a flowchart link token, at a class label's quote or a bad
  namespace part, after a kanban shape-data value, at the `@{` of
  agentflow shape data holding `#`, and at ZenUML's assignment or target.
  Of the 1,074 rejected docs and fixture sources, 1,070 now match
  Mermaid's line (was 1,058) and 1,068 its line and column (was 1,019).
- A soft hyphen (U+00AD) measures nothing in the sans face, as Mermaid 13.0.0 measures it (core/src/text/table.ts
  isZeroWidth; Arimo's advance is 0): a git branch named `fea\u00ADture` has the box of `feature`, and a
  pie legend entry with one is 5 px narrower, as 13.0.0. The table gave it Arial's 333.

### Removed

- `CreateFlowchart` and `CreateSequence`, the builders' public constructors,
  `GetNode`, `GetSubgraph`, `GetParticipant`, `MermaidSource`, `Build()` and
  the `Ensure...Capacity` methods. Use the `MermaidDiagram` entry points,
  names, and `ToMermaid()` or `WriteTo(...)`.

### Breaking

Nothing has been published yet, so these are changes against earlier
development builds.

- `PixelLayoutOptions.EdgeSpacing` is 20 by default, as in Mermaid 13.0.0; it was 10. Lines that run past boxes stand further apart, so
  a diagram with such lines is a little larger. Set it to 10 for the drawing of before. The lanes of JSON and YAML stay 10 px apart,
  as in Mermaid, unless the host sets another spacing.
- `MermaidDocument.Diagnostics` and `HasErrors` say what the parse found and what the *last* layout or render reported. Before, each call
  added to what the earlier ones had said, so an error stayed after the diagram had drawn, and a flowchart over `MaxNodes` was listed once
  per call. Copy the list after a call to keep it. Several threads may lay out and render one document at the same time: each call collects its own
  list, and `Diagnostics` shows that of the call that ended last.
- A pixel layout past `PixelLayoutOptions.MaxVertices` reports `TooManyVertices` (MD359), whose message names the property and its value,
  instead of `LayoutFailed` (MD306, "The diagram does not fit the available width."), and a use case past `MaxNodes` or `MaxEdges`
  reports `TooManyNodes` or `TooManyEdges`. `TooManyVertices` is a limit: `IsLimit()` is true for it, and
  `MermaidException.Code` is `LIMIT`, no longer `UNSUPPORTED_FORMAT`. `LayoutFailed` stays for a layout no limit stops, and says why: a link
  that finds no way, in text too, where it was `DrawingTooLarge`, or a size no image can have. A `c4-beta` diagram refused for its layout
  reports an error, where it reported a warning and `HasErrors` was false.
- A diagram over a limit is told which: "At most 1,000 boxes are drawn (MaxNodes); this diagram has 1,204." instead of "Too many nodes for
  layout." The option is named where a host can raise the limit, and the diagram's own number is given where it is known. The same for links,
  statements, nesting, labels, identifiers, metadata, arguments and the length of the source. Codes, places and severities are as before.
- A graph in text drawn again for its size is no longer refused at widths past 1,717,986,918 columns: the width planned for it wrapped past `int`.
- A flowchart node whose label has no text (`A[" "]`) is as high as its padding, 24 px for a box, as in Mermaid 13. So is a state's (``state "``" as A``), 16 px. They had a line's height. A node with a label of invisible characters alone (`A["#nbsp;"]`) takes no minimum width.
- `A@{ label: "" }` keeps the node's text, as in Mermaid 13. It drew an empty box.
- The output limits of `PixelLayoutOptions.Security` (`Links`, `MaxOutputLength`, `MaxRasterPixels`) hold for whatever writes the scene:
  an `ImageRenderer` without a profile of its own, `SvgEncoder` and `Rasterize`. They held only for a profile on `ImageOptions` before.
  An `ImageOptions.Security` can narrow them and not widen them.
- `SourceTooLong` (MD372) and `DeadlineExceeded` (MD373) are limit codes as the others are: `DiagnosticCode.IsLimit()` is true, and
  `ToMermaidErrorCode()` and `MermaidException.Code` give `LIMIT`. They gave false and `UNSUPPORTED_FORMAT`.
- Swimlanes have Mermaid 13.0.0's spacing, so most are larger than before: LR and RL ones stand further apart the wider their boxes are
  than tall. Under `AvailableWidth` the boxes first stand closer together, as far as it takes, and only then do the texts wrap.
- C4's `Rel_U`, `Rel_D`, `Rel_L`, `Rel_R` and their long names no longer decide which side of a box a line attaches to
  in SVG and PNG: each takes the line `Rel` would, as in Mermaid 13.0.0. They still parse, and `Rel_Back` still
  reverses its arrow and `BiRel` keeps both heads. Lines forced onto the named sides ran round the boxes and through
  each other.
- Dash patterns are one type, `Diagramma.Rendering.StrokePattern` (any even number of lengths, an `Offset`,
  `Count`, an indexer, `Period`, `IsSolid`; an odd list given to it is repeated, and a `(dash, gap)` tuple converts to
  it). `GeometryStroke.Pattern` and `SceneStyle.StrokeDash` are `StrokePattern?` (they were `(float Dash, float Gap)?`),
  and `GeometryStroke.DashLength` and `GapLength` are removed: a null `Pattern` is the default, documented on it.
- `Diagramma.Rendering.CartesianPlot`, `CartesianPoint` and `Scene.Cartesian` are removed. Nothing filled them once
  xychart text became Mermaid 13's drawing, and no terminal or image path read them otherwise. `Series` and
  `SeriesKind` stay.
- `Diagramma.Rendering.RadarPlot` and `Scene.Radar` are removed. Nothing filled them once radar text became Mermaid 13's
  table, and no terminal or image path read them.
- `PixelLayoutOptions.GanttCulture` is now `PixelLayoutOptions.Culture`, one culture for every date and number a drawing
  shows rather than Gantt axes alone.

- Gantt axis dates no longer follow the machine's culture. `%a`, `%A`, `%b`, `%B`, `%c`, `%x`, `%X` and `%p` write
  Mermaid 13's English names and forms (`%x` is `1/5/2026`, `%X` is `2:07:09 PM`), and a typed `/` or `:` stays as typed,
  so a diagram draws the same on every machine. A host that wants localised axes sets
  `PixelLayoutOptions.Culture`.
- `PixelLayoutOptions` with `MaxNodes`, `MaxEdges` or `MaxDepth` set to
  their default values is no longer equal to the default options: a budget
  the host sets applies to every type, an unset one takes the type's own.
- `LabelFont.SansFamily` is Mermaid 13's default stack,
  `Arimo, Arial, "Liberation Sans", Helvetica, sans-serif`, and SVG labels
  ask for it; it was `Arial, Helvetica, "Liberation Sans", sans-serif`. The
  metrics are unchanged (Arimo has Arial's advances). `LabelFontKind` has
  three new members, so a switch over it needs their cases.
- `DiagnosticCode.AgentflowCallbackIgnored` (MD259) is removed: agentflow
  callbacks warn `CallbackIgnored` (MD350) once, as Mermaid 13 does.
- With `ImageLabels` off, labels draw as Mermaid 13's off path does: the
  payload of a `data:` URI in an `<img>`'s `src` is drawn as `…`, so the node
  keeps a readable size (#9282), and a markdown `![alt](url)` is shown as
  written, its `[alt](url)` no longer read as a link.

- `MermaidDiagram.Parse` throws `MermaidException`, shaped as Mermaid 13's
  `MermaidError`, instead of `FormatException` (syntax) and
  `NotSupportedException` (3xx codes): one type to catch, with `Code`
  (`SYNTAX`, `SEMANTIC`, `LIMIT`, `UNSUPPORTED_DIAGRAM`,
  `UNSUPPORTED_FORMAT`), `ShortMessage`, `Line`, `Column`, `Offset`, `Length`
  and the error `Diagnostics`, a breached limit first. `Message` is the first
  error's code frame and `(N more errors)`, as Mermaid's; it was
  `Diagnostic.ToString()`. A source over the length limit keeps a one-line
  message.
- `PixelLayoutOptions.MaxNodes` counts what Mermaid 13's `maxNodes` counts: a flowchart's
  or agentflow's nodes, a class diagram's classes, a state diagram's states, an ER diagram's
  entities. It counted their groups and notes too, so 6,000 nodes in 4,001 groups were
  refused. Groups and notes, each kind apart, may now be as many again; a host that relied
  on the sum gets up to that many more boxes. `MaxEdges` no longer counts the notes of a
  class or state diagram.
- A pixel ER or requirement diagram over `MaxNodes` or `MaxEdges` reports
  `TooManyNodes` or `TooManyEdges` (a limit), not `LayoutFailed`; a timeline
  label over `MaxLabelLength` reports `TextTooLong`, not `InvalidLabelText`.
- `accTitle` and `accDescr` before the diagram header are refused, as Mermaid
  13 refuses them: it looks for the header past front matter, directives and
  comments only, so such a text is no diagram (`ExpectedHeader` at the
  statement's line). Write them after the header.
- `MermaidDiagram.Parse` returns a `Scene` and throws when the source cannot
  be drawn: `FormatException` for a syntax error, `NotSupportedException` for
  an unsupported type or a renderer limit, with the first error in the
  message. The new `MermaidDiagram.TryParse(source, out scene, width)`
  returns false, as `Parse` used to return null.
- `JsonValue` and `JsonValueKind` are now `JsonDatum` and `JsonDatumKind`,
  and `SyntaxKind.JsonValue` is `SyntaxKind.JsonDatum` (same values): the old
  names clashed with `System.Text.Json`.
- `TextDecoration` is now `LabelDecoration` (WPF and Avalonia have a
  `TextDecoration`); members and values are unchanged.
- `SequenceActivation.Participant` and `SequenceDestroy.Participant` are now
  `TryGetParticipant(out participant)`: the statement does not add the
  participant it names, so it returns false when nothing else in the diagram
  does.
- `RailroadSyntax` is now `RailroadNotation`, and `RailroadDiagram.Syntax` is
  `RailroadDiagram.Notation`.
- `Imaging.ByteBuffer` and `Text.TextBufferWriter` are internal. Every API
  that writes output takes an `IBufferWriter<T>`; use
  `ArrayBufferWriter<byte>` or `ArrayBufferWriter<char>`.
- `FlowchartNodeShape` is a `ushort` enum (was `byte`) and names every
  Mermaid 13 flowchart shape: the 32 shapes that used to read as their nearest
  classic shape now have members of their own, numbered after `Cloud`
  (`Bang`, `Hourglass`, `Bolt`, ..., `Console`, `Browser`, `Person`). Code
  that switches on `FlowchartNode.Shape` should add them.
- `DiagramTheme` colour lists (`Pie`, `Git`, `Series`, `Scale`, `Venn`,
  `KanbanColumns`, `QuadrantFills`, `QuadrantTextColors`) are read-only
  copies made when the theme is created: casting one to an array no longer
  works, and changing the list a theme was built from no longer changes it.
- `KittyEncoder.Delete(..., bool free, bool quiet)` takes a `[Flags]
  KittyDeleteOptions` instead (`FreeData | Quiet` is the old default).
- `AgentflowNode.Parent` is replaced by
  `AgentflowNode.TryGetParent(out AgentflowNode parent)`.
- The builders are rewritten (see Added and Removed):
  `Node("api", "Order API")` replaces `Node("api").Label("Order API")`,
  `Edge("a", "b", "label")` replaces `a.ConnectTo(b).Label("label")`,
  `FlowchartArrow.Dotted` replaces `Stroke(...)`, `Call("a", "b", "text")`
  names both ends, `Reply` replaces `ThenReturn` and `ReturnTo`, and `Alt`,
  `Opt` and `Par` (taking a lambda; `OpenBlock`, `OpenBranch` and `OpenRect`
  for `using`) replace `Alternative`, `Optional` and `Parallel`. A name used
  but never added throws when the source is written. The outputs take
  `(theme, width, [protocol,] layout)`, so a `PixelLayoutOptions` is passed
  as `layout:`. `ToTerminal()` and `Arrange()` draw in Mermaid's theme, as
  `ToSvg()` and `ToPng()` did; pass `DiagramTheme.Default` for the old look.

### Internal

- The documentation is split: `docs/guide` for users, with every example run by a test, and `docs/internal` for notes.
- `tools/benchmarks` compares Diagramma with Mermaid 13.0.0 (in Node and in
  headless Chrome), mermaid-cli 12.2.0, the .NET renderers (Mermaider,
  ChartForgeX.Mermaid, Meziantou.Framework.Mermaid,
  DemaConsulting.CanvasNet.Mermaid), merman (CLI and WASI), mmdr,
  go-mermaid, pele and beautiful-mermaid. It measures support per type and
  per feature, BenchmarkDotNet warm throughput, cold start and peak working
  set, and Diagramma's build modes (JIT, Native AOT, browser-wasm and
  NetWasm). The tool sits outside the solution, and only the benchmark
  projects reference these packages; results are in
  `docs/internal/benchmarks/benchmarks-2026-12-22.md`.
- The meaning baseline gives every accept/reject difference its deliberate
  ruling, and agreement allows a ruled one, as it allows a ruled meaning
  difference: block `T.IdBlock` and gantt `T.Gantt` now qualify (49 of 56
  projected rows). C4's `$link` and sprite rows and railroad's 42 syntax
  rows are verified against Mermaid 13, and so are railroad's 8 configuration,
  11 theme, interaction and limits rows (63 of 70 rows implemented).
- The support matrix takes syntax rows to `implemented` from agreement with
  Mermaid 13 (`agreement.mjs`, run as `node meaning-corpus.mjs --agreement`):
  a row whose facts the meaning projection holds moves at the parser and the
  model when every meaning case using its token means the same, no
  accept/reject or error-position difference is at the token, and a case both
  sides reject at the same place probes it. 46 rows moved (parser 721
  implemented to 767 of 2,026); `conformance-corpus.mjs --record` keeps them.
- C4, kanban and mindmap support-matrix rows are verified against Mermaid 13
  row by row (tests, corpus cases, Edge probes): kanban 18, mindmap 5, C4 132
  of 134.
- `tools/profiling` is the profiling recipe: hostile sources at the size caps,
  per-type time, allocation and output hashes, and an EventPipe method
  ranking. Layered graphs test direct lines and settled routes only against
  the boxes and labels within reach (5,000-edge agentflow pixels 302 → 111
  ms), and the grid layout reuses its lattice crossing table (a grid
  flowchart at the caps allocates 113 → 80 MB). The box router keeps each grid
  step's cost for the rest of its search and, outside swimlanes, stops at the
  first earlier run along a step (an architecture with 4,000 random edges
  under compass: 450 → 52 s). Output is unchanged.
- Drawing hot paths at the caps, output byte-identical: a curve's hit line is
  sized once instead of grown in a list, line hops are gathered in flat
  per-thread buffers instead of a list per crossed run, a swimlane's edge
  order, port places and fast-path faces are worked out once instead of per
  pair (swimlane at the caps: pixels 424 → 277 ms, 455.7 → 248.1 MB), edges
  find the labels they stop at through a grid instead of among every label
  (ER at the caps 109 → 62 ms), an architecture's edge ends are bundled once
  instead of per end (179 → 78 ms), a class drawing's crossings are tracked
  by cell (class cells 23.0 → 11.0 MB), and a C4 drawing's arrowheads have a
  label grid of their own.
- Drawing hot paths, output byte-identical: an arc's step sines and cosines
  are kept for the last eight arcs in one fixed native block (state at the
  caps: arrange 83–100 → 66–74 M cycles), an SVG string is written through
  pooled chunks instead of a doubling buffer, an edge's hit line keeps a view
  of its drawn curve instead of a copy of its points, and line hops' lists and
  map are made at their size (class under swimlane, 2,000 random edges:
  1,072 → 719 MB allocated, peak 811 → 555 MB).
- A graph drawing records at its size, output byte-identical: the builder
  reserves room for its boxes, edges, hit areas and the shadows' points, and
  a new scene keeps the builder's arrays instead of copying them (state,
  8,515 states: 48.6 → 26.6 MB allocated per render, BenchmarkDotNet
  35.6–36.6 → 25.2–27.1 ms).
- A stroked outline's rows blend and clear only the spans its segments
  reached, not everything between its outermost pixels, output
  byte-identical (ZenUML, 50 nested fragments, PNG: 2,447–2,469 →
  1,940–2,007 ms).
- A swimlane drawing allocates the same on every call: the lanes' breadths
  are summed in a loop instead of LINQ, whose boxed list enumerator tier-1
  code sometimes kept off the heap and sometimes not (120 bytes a call
  apart, which failed an allocation test now and then). The state parser
  tries a keyword only where the token's first letter can start it
  (`state-large`, 8,515 states: parse 2.8–3.0 → 2.4–2.5 ms). Output
  byte-identical.
- Layout and drawing use no LINQ and enumerate no list through an
  interface, so a render allocates the same however warm the JIT is: the
  library has no implicit `System.Linq` using, layout, rendering, charts and
  the flowchart, class, sequence, block, architecture and C4 lowerings loop
  (with sums and extremes that keep Enumerable's float, NaN and overflow
  results), and a source-convention test keeps LINQ out of them. Block and
  architecture routes search with a heap that keeps PriorityQueue's order
  and its costs in an array of their own (`gen/block/nested` arrange,
  best of 7 on one core: 784 → 712 ms). Output byte-identical.
- A graph box drawn as a rectangle or an ellipse keeps its outline as the
  shape until an edge, a hit test or a raster needs its points, and so does
  its theme drop shadow, which SVG writes as a filter without them
  (`state-large`, 8,515 states: arrange 19.0 → 14.5 MB, best of 9 on one
  core 29.4 → 21.4 ms). Output byte-identical.
- A pie reserves its commands, labels and its donut rings' points before it
  draws them, instead of growing each from four by doubling (`bench-pie-10`
  arrange 53.0 → 37.3 KB, `pie-medium` 40.8 → 30.0 KB). Output
  byte-identical.
- A recorded drawing command is 72 bytes, not 88: its kind and flags share
  one word and its dash pattern is two floats and a flag rather than a
  nullable tuple, which had the runtime lay the whole command out
  (`state-large` arrange 14.5 → 14.0 MB). Output byte-identical.
- A filled outline's row whose four samples each cross it twice blends its
  shared whole pixels as one run without writing them into the coverage, so
  a wide fill no longer clears, adds to and scans its whole width every row
  (ZenUML, 50 nested fragments, PNG best of 3 on one core: 1,915 → 1,183
  ms). Output byte-identical.
- The grid engine lays a diagram out once where a wide one is tried again
  with tighter spacing: the grid reads no spacing, so a candidate that gives
  it the same boxes, edges and settings takes the first layout rather than
  routing every edge again (`layout: grid`, 10,000 random classes with
  5,000 relations: arrange 1,967 → 1,343 ms, 169 → 109 MB; a flowchart of
  10,000 nodes and 5,000 random edges 1,231 → 626 ms, 152 → 96 MB; best of
  3 on one core). Output byte-identical.
- The grid engine's route search reads a direction's arrays once per run
  rather than at every crossing, and looks a step up among the goals only on
  a crossing that has one (10,000 random classes with 5,000 relations under
  `layout: grid`: arrange 1,144 → 710 ms a pass, in-process trace). Output
  byte-identical.
- C4's label placer reads each cell of its grids over the elements, arrowheads
  and lines as one run once they are built, rather than following a list
  through entries put in all over the drawing (5,000 random relations among
  10,000 elements, with the relation cap raised for the measurement: arrange
  11,498 → 2,855 ms; 5,000 long lines down a column of 10,000: 9,790 → 4,962
  ms; best of 2 on one core under load). Output byte-identical.
- Architecture's compass routes test each stretch only against the services,
  junctions, groups and captions in the cells it passes, through a grid of
  cells over them, rather than against every one of them (10,000 services
  with 5,000 random edges, with the service cap raised for the measurement:
  arrange 2,275 → 910 ms, best of 3 on one core). Output byte-identical.
- Duplicated helpers across the lowerings live in one place each: the
  lowerings' Fail and Data helpers on MermaidDocument, the WCAG contrast
  ratio and readable-ink pick, the graph drop shadow and theme arrowhead, the
  theme role-setting cache and unreadable-variable warning, the direction
  keyword and layout flow, and the timeline and journey cell label lines.
  The output over the docs, grammar, fixture and end-to-end corpus is
  byte-identical, and allocations are unchanged.
- The C4 router and relation label placer test each route, lane, port and
  label place only against what lies near it, found in per-thread grids of
  cells over the drawing and a list of ports per box, instead of against
  every element, lane, claim and label. Their work budgets are still counted
  as before, and the output is byte-identical. Generated C4 diagrams with
  5,000 relations among 10,000 elements lay out in about 1 s instead of
  about 20 s (1,000 among 5,000: about 0.15 s instead of 1.3 s), allocating
  as much per drawing once the grids are warm.
- The layered layout keeps the order across clusters (the flat layout, its
  keys and port hints) in per-thread scratch instead of on every graph and
  every item, places each level, lays out the flat graph and joins routes in
  reused per-thread arrays, aligns only the layers whose neighbors moved,
  passes over route pieces whose bounds are apart when counting crossings, and
  sorts short spans without boxing their comparers. Pixel layout allocates
  less on every drawing (dagre issue 7213: 296 KB to 138 KB per arrange;
  subgraph_complex_mixed: 107 KB to 65 KB; plain flowcharts about 2.5 KB
  less) and the re-placed dagre-7213 lays out about 30% faster, with the same
  output.
- Agentflow keeps its right-angle route lists per thread between drawings,
  and the class, state and ER drawing reuses its trial outlines and the run
  list that breaks curves at labels: about 15 KB less per stepped class
  drawing and 3.6 KB less per agentflow drawing, with the same output. The
  graph types' text takes its line height from `LabelFont.LineHeight` instead
  of repeating 1.15 em.
- The visual review draws Mermaid 13's side on its theme's page (the `--_bg`
  its root declares) instead of white, as Diagramma draws its own, so a dark
  theme's translucent fills are compared over the same page; a classic-dark
  treemap scored 0.27 against Mermaid on white for drawing the same rects.
- The visual review counts, per pair, where edges cross and how many run
  straight, for Mermaid 13 and Diagramma (`edgeRoutes` in
  `tools/mermaid-comparison/visual-metrics.mjs`), and finds Mermaid 13's
  state, class, ER, requirement and usecase edge lines as well as
  flowchart's.
- A Mermaid 13.0.0 coverage inventory, the generated support matrix (a test
  fails when it drifts from its inputs) and a meaning-equivalence harness
  that compares Diagramma with Mermaid on the upstream corpus, Mermaid's
  documentation examples and the test fixtures; see
  `tools/mermaid-comparison`.
- Every diagram type now has a meaning projection: agentflow, ZenUML, event
  modeling, JSON/YAML, venn, use case, wardley, cynefin, tree view and info
  were added, so the meaning comparison covers 9,062 cases, up from 5,361.
- Error positions are gated per type on the documentation examples and test
  fixtures Mermaid 13 rejects as well as on the upstream corpus
  (`mermaid13-source-error-positions.json`, recorded by
  `conformance-corpus.mjs --record`).
- The visual review counts nodes and edges alike for both engines: kanban
  columns, block composites, use case notes and class lollipop interfaces
  count on both sides, a kanban ticket link and a class note anchor on
  neither.
- One cell router and layered layout shared by every graph type drawn on
  cells, about twice as fast as before; cleared builders refill without
  allocating.
- `tools/mermaid-comparison/visual-reviewed.json` records each flagged
  visual-review pair looked at with its verdict, and `visual-review.mjs`
  marks reviewed pairs and counts the flagged ones not yet reviewed.
  `deliberate-differences.json` adds the packet legend and crowded pie
  shares.
- The internal `DiagramTheme.ReduxStyle` flag is gone: `ThemeTokens` names
  its family (classic, redux, indigo, neo), and the theme reader asks that
  instead. Output is byte-identical.
