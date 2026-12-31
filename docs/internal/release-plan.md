# Release plan: Diagramma 0.1

What is still open. A new item goes under its heading, with its date. A finished one is removed here; the commit and the changelog say what was done.

## Goal

Support every diagram type in **Mermaid 13** so that a person who compares Diagramma's output with Mermaid's sees the **same
diagram**: the same things with the same labels, connected and grouped the same way, in the same order and direction. Exact
geometry, pixels, fonts and routes are not goals. The only reference is Mermaid 13.0.x as it ships; where it disagrees with
version 12, version 13 is right.

### Same meaning

What must match between Mermaid 13's model and Diagramma's syntax tree and scene:

| Fact | Examples | Must match |
|---|---|---|
| Elements | nodes, participants, classes, states, entities, tasks, commits, slices, cards, blocks | set of ids and kinds |
| Text | labels, titles, notes, member lists, descriptions | decoded text (whitespace-normalized; markdown reduced to text plus emphasis runs) |
| Relationships | edges, messages, relations, transitions, links between sets | endpoints, direction, arrow/line kind, label, cardinality/multiplicity |
| Grouping | subgraphs, boxes, namespaces, composite states, boundaries, lanes, sections | membership and nesting |
| Order | sequence statements, gantt tasks, git history, timeline periods, packet bits, kanban columns | authored order wherever order carries meaning |
| Direction / layout intent | `LR`/`TB`, per-subgraph direction, horizontal xychart | same orientation |
| Values | chart data, axis ranges, scores, dates and durations, bit ranges | same numbers after Mermaid's coercion |
| Meaningful styling | `classDef`/`class`/`style`, `:::`, critical/done/active, highlights | applied to the same elements; colors may be re-themed only where nobody authored them |
| Interaction | `click`, links, tooltips | exposed as metadata (never executed) |
| Acceptance | valid and invalid input | Mermaid accepts → Diagramma accepts; Mermaid rejects → Diagramma reports an error diagnostic |

**Readability floor** (our own requirement): no clipped text, no overlapping labels, and at least 8 px text in the default
layout. A narrow host that shrinks text is the host's decision.

### Tiers

- **Tier A, long-standing types** (the full gate for 0.1): flowchart, sequence, class, state, ER, gantt, pie, mindmap, timeline,
  gitGraph, journey, requirement, quadrant, classic C4, xychart, sankey, packet, block, kanban, architecture, radar, treemap, info.
- **Tier B, new in version 13 and still changing upstream** (ships as preview, with a written core): ZenUML, JSON/YAML, swimlane,
  treeView, venn, wardley, cynefin, usecase, railroad (4 grammars), ishikawa, eventmodeling, agentflow, c4-beta.

### Triage

- **Must:** whatever changes meaning, any difference in what is accepted, any crash or unreadable ordinary diagram.
- **Should:** settings and theme options that change the look alone.
- **Exception:** a deliberate difference, with its reason in `tools/mermaid-comparison/deliberate-differences.json`.

### Done for 0.1 when

1. Every tier A type passes the comparison of meaning on the upstream docs and the stock corpus, with no open `must` row in the
   [support matrix](support-matrix.md).
2. Every tier B type passes it for its written core. The rest is listed as preview, pending upstream or an exception.
3. The same sources are accepted as in Mermaid 13.0.x on all corpora, apart from listed exceptions.
4. The readability floor holds at the default width for all stock examples.
5. Everything under "Release" below is done.

## Release

Nothing runs on GitHub, and nothing is published, before the owner makes the repository public. No workflow has run there yet, so a first run may need a fix.

Before that:

- [ ] Rewrite the history of `main` (owner, 2026-12-31), at the owner's word. Older commits hold results of the large benchmark run, which are not published.
- [ ] Run `bench/Comparison` again and refresh its readme. The large run in `tools/benchmarks` is for our own work: its results are not published.

By the owner, in this order:

- [ ] Make the repository public and set the repository variable `CI` to `on`. `ci.yml` then tests on x64 and ARM64 on three systems, with the hash of every
      drawing, native code, the packages and the newest SDK, and compares with Mermaid 13 each week.
- [ ] Make the environments `nuget`, `marketplace` and `psgallery` (Settings > Environments), each with yourself as required reviewer: a publish job then
      waits for your approval. If a trusted publishing policy names an environment, it has to be this one.
- [ ] nuget.org's trusted publishing policy for `nuget.yml` needs a sign-in within 7 days to become permanent, so it will likely have lapsed on
      2027-01-05: start it again. It has to cover all six packages: `Diagramma`, `Diagramma.Editor`, `Diagramma.Markdig`,
      `Diagramma.EntityFrameworkCore`, `Diagramma.Blazor` and `Diagramma.Cli`.
- [ ] Actions > NuGet > `publish`, with the version (`check` tries it and publishes nothing). It leaves a draft of the GitHub release, to publish too.
- [ ] The Marketplace's policy (owner `trackd`, repository `Diagramma`, `vscode.yml`) lapses on 1 January 2027, 2:29 local time: make it again, then run
      `vscode.yml` with `publish`. Nothing is uploaded by hand. The version is that of `package.json`, or one more than the highest on the Marketplace.
- [ ] The secret `PSGALLERY_API_KEY` in the environment `psgallery`, then `powershell.yml` with `publish`. After that the guide's "Get the module" can
      say `Install-PSResource Diagramma`.

At the owner's word, after the packages:

- [ ] The pages and the editor on x64.se ([how](live-editor.md#on-x64se)), with `DIAGRAMMA_REF` at the commit of the release. The site has to send
      `frame-ancestors`. Nothing goes to trackd/web before that: it is public.
- [ ] Links from the gallery into the editor: `https://x64.se/diagramma/editor/#d=<source, deflate-raw, base64url>`.
- [ ] Register the module in trackd/web, in `input/Diagramma`. The workflow there records and publishes each release by itself; nothing is recorded here.

`Diagramma.AspNetCore` (owner, 2026-12-30) and `Diagramma.Fonts.Windows` are not published in 0.1. They stay in `src`, without pages in the API reference.

## Following upstream

- [ ] On each Mermaid 13.x release, run the inventory drift and the projection corpus again and record new or changed rows; changed
      rows of tier B go back to `partial` by themselves. None after 13.0.0 yet.
- [ ] A new feature of tier B is implemented once it has stayed the same over one upstream minor release, or once users ask for it;
      until then the support matrix lists it as "pending upstream".

## After 0.1

### Features

- [ ] Math and the hand-drawn look. In 0.1 a formula is shown as written, with a warning, and `look: handDrawn` draws the plain diagram.
      The branch `lane/math` has a design.
- [ ] `Watch-DiagramChart` in the PowerShell module, and a text output for charts.
- [ ] Clicks on boxes in `Diagramma.Blazor`, and `Diagramma.AspNetCore` as a package.
- [ ] The editor's element on npm; VS Code opening a picture as its diagram; previews of shared links.
- [ ] The command line compiled ahead (ReadyToRun): its first flowchart takes 83 ms in place of 226, but the download grows from about 2.6 MB to 9 MB, and
      each system needs a package of its own.
- [ ] An overload each of `Render` and `Arrange` with an `out` for that call's diagnostics: `MermaidDocument.Diagnostics` is the list of the last call.
- [ ] `Diagramma.Universal`, a module for PowerShell Universal (owner, 2026-12-30): `New-UDDiagram` with `-OnClick` and the app's light or dark theme.
- [ ] A call that escapes a label, and an id on `ScenePart` for links.
- [ ] More policies for narrow hosts, sooner if a stock example fails at the default width.
- [ ] A label that is italic only through its node's style is measured upright by a host font (`ILabelFontFace`).
- [ ] Parked, large or outside the library: the ELK and TALA layouts, the language service.

### Code

The pixels, the SVG and the text must not change.

- [ ] Split the largest files by `partial`: `GraphLayout`, `ThemeVariables`, `SequencePixelLayout`, `FlowchartPixelLayout`, `PixelScene`, `PixelGraph.Drawing`.
- [ ] `PixelScene`'s repeated scaling of strokes and points, and the ring and shadow point code, into shared helpers.
- [ ] Speed: the PNG encoder (most of the time from source to PNG), dense swimlanes (800 links in 42 boxes), the grid engine's lattice, and the first SVG
      with the JIT.
- [ ] Memory: 4,000 links to and fro under `tidy-tree` (702 MB), and composite states with regions 24 levels deep as text (386 MB).

## Not in 0.1

Terminal types beyond those drawn today, charts that Mermaid does not have beyond the small `ChartModel` of 0.1, pixel-identical output, copying faults
of the reference, running callbacks, and loading icon packs or CSS from outside (the host's resolvers stay the way to do it).
