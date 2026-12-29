# Diagram types

Diagramma draws all types in this table, as pictures and as terminal text. The first line of a diagram names its type.

"Complete" means that every feature of the type in Mermaid 13 works. A **preview** type is new in Mermaid 13 and can still change
there, so its syntax and its look can change here too.

| Type | First line | State |
|---|---|---|
| Flowchart | `flowchart`, `graph` | complete |
| Sequence | `sequenceDiagram` | complete |
| Class | `classDiagram` | complete |
| State | `stateDiagram-v2`, `stateDiagram` | complete |
| Entity relationship | `erDiagram` | complete |
| Gantt | `gantt` | complete |
| Pie | `pie` | complete |
| XY chart | `xychart`, `xychart-beta` | complete |
| Quadrant chart | `quadrantChart` | complete |
| Radar chart | `radar-beta` | complete |
| Sankey | `sankey`, `sankey-beta` | complete |
| Treemap | `treemap`, `treemap-beta` | complete |
| Timeline | `timeline` | complete |
| User journey | `journey` | complete |
| Kanban | `kanban` | complete |
| Mindmap | `mindmap` | complete |
| Git graph | `gitGraph` | complete |
| Requirement | `requirementDiagram` | complete |
| Architecture | `architecture-beta` | complete |
| Block | `block`, `block-beta` | complete |
| C4 | `C4Context`, `C4Container`, `C4Component`, `C4Dynamic`, `C4Deployment`, `c4-beta` | complete |
| Packet | `packet`, `packet-beta` | complete |
| Info | `info` | complete |
| Agent flow | `agentflow`, `agentflow-beta` | preview |
| Cynefin | `cynefin`, `cynefin-beta` | preview |
| Event modeling | `eventmodeling` | preview |
| Ishikawa (fishbone) | `ishikawa`, `ishikawa-beta` | preview |
| JSON and YAML | `json`, `json-beta`, `yaml`, `yaml-beta` | preview |
| Railroad | `railroad-beta`, `railroad-ebnf-beta`, `railroad-abnf-beta`, `railroad-peg-beta` | preview |
| Swimlane | `swimlane-beta` | preview |
| Tree view | `treeView-beta` | preview |
| Use case | `usecase-beta` | preview |
| Venn | `venn-beta` | preview |
| Wardley map | `wardley-beta` | preview |
| ZenUML | `zenuml` | preview |

## What differs from Mermaid 13

Diagramma is meant to say the same as Mermaid 13. In these places it does something else on purpose:

- **Text stays readable.** Text that you put on a dark or light colour of your own turns white or black when the theme's text
  colour would be hard to read there.
- **Charts leave out what would overlap.** An axis keeps all its marks, but a number that would run into the next one isn't
  written. A pie chart does the same with its percentages.
- **Packet:** a text that is too long for its field is written in full below the drawing, with a number that points to it.
- **Sankey:** a column with many texts makes the drawing taller. Names can be written in any language, such as `Göteborg` or
  `東京`. Mermaid 13 refuses them, so you get a warning that other Mermaid tools won't draw the diagram.
- **Gantt:** times are clock times and don't depend on the time zone of the computer. If tasks wait for each other in a circle,
  you get an error and no chart. A task without a length is shown as a diamond.
- **Misspelled first lines are errors.** `kanban-beta` or `erDiagram-` is refused, where Mermaid reads the rest as content.
- **An empty diagram** is a small empty picture.
- **Moving flowcharts:** numbered steps show their numbers but don't move, because a picture stands still.
- **Pictures in a diagram** are shown only if your program provides them. Nothing is loaded from the internet.
- **Terminal text:** long labels continue on the next line and aren't cut. A flowchart that is far too wide is drawn from top
  to bottom.
- **Error messages** have their own words. The place of the error is the same.
- **`info`** shows the version of Diagramma.

## Not supported yet

- Math in labels. The formula is shown as you wrote it, with a warning.
- The hand-drawn look. The normal look is used, with a warning.
