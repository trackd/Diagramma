# Release plan: Diagramma 0.1

The first release is 0.1 (owner, 2026-12-29). Older notes that say "1.0" mean this one.

What is still open. What was planned and done up to 2026-12-28, with every measurement and reason, is in
[history/release-plan-2026-12.md](history/release-plan-2026-12.md). A number such as (h 324) is the line there where the item
begins; read it before starting, since most say what was tried.

A new item goes under its heading, with its date. A finished one is removed here; the commit and the changelog say what was done.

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

- **Tier A, long-standing types** (the full gate for 1.0): flowchart, sequence, class, state, ER, gantt, pie, mindmap, timeline,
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
5. The file splits and shared-code moves are done; tests and the AOT hash are unchanged.
6. Everything under "Release" below is done.

## Release

- [x] The guide's install section has the command that adds the package. The pages go online after the package does. (h 3127)
- [x] The source builds with the .NET 11 SDK from a project outside this repository (tried with 11.0.101): `AnalysisLevel` is 10.0's rules, no longer
      the newest the SDK has. CA1517 was wrong at 10 of its 13 places, where the method writes through `foreach (ref ...)` or to an
      element's field; the other three parameters are read-only now. (h 3130, h 1313)
- [x] The package, packed and used from a new project with the 10.0 and 11.0 SDKs. Its README has whole links, for nuget.org follows no relative ones.
- [x] The owner looked over every diagram type beside Mermaid 13 and found the comparisons good, with Mermaid's own faults left out on purpose
      (2026-12-29).
- [x] A review of the public API, before anything is published (owner, 2026-12-29): what is public at all, the entry points, names and shapes, and
      what could not be changed later. Read and decided ([review](reviews/public-api-review-2026-12-29.md)); every MUST and SHOULD is done.
- [x] `main` becomes one single commit (owner, 2026-12-29), and `lane/math` is put on it without the old history.
- [ ] The editor for others, in 0.1 (owner, 2026-12-29: "I want it in 0.1") ([design](live-editor.md), [guide](../guide/editor.md)):
  - [x] It moved under `src`: `Diagramma.Editor` and `Diagramma.Editor.Web`.
  - [x] The library has a small public API of its own, without JSON.
  - [x] The page became an element for any page, `<diagramma-editor>`.
  - [x] The guide page. `nuget.yml` packs `Diagramma.Editor` beside `Diagramma` and pushes both in one run with one version, and puts the element as a
        zip on a draft of the GitHub release. It has not run on GitHub yet. npm comes later.
  - [x] The extension for VS Code, on the element and the library's messages: `src/Diagramma.VSCode` ([guide](../guide/vscode.md),
        [design](live-editor.md#the-extension-for-vs-code)). Tried in VS Code 1.104 and 1.151 on Linux.
  - [x] The extension on Windows: `Build-Vsix.ps1`, then `tests/Run-ExtensionTest.ps1` (2026-12-31: 8 of 8 in an installed VS Code, with a profile of its own).
  - [ ] By the owner, once the repository is public: `vscode.yml` with `publish`. The first version goes through the workflow too, as fullscreen's did;
        nothing is uploaded by hand. The Marketplace's trusted publishing policy is made (owner `trackd`, repository `Diagramma`, `vscode.yml`), but it
        had to be used before 1 January 2027, 2:29 local time: on the day of the release, renew it or make it again first.
  - [x] The version of a publish: that of `package.json` if it is higher than every one on the Marketplace, or none is there yet (0.1.0 at first);
        otherwise the highest there with 1 added in the third place. `Get-NextVersion.ps1` chooses it for the package alone, and nothing is
        committed. For a new minor version, raise `package.json`.
- [ ] More for 0.1 (owner, 2026-12-29):
  - [x] Smaller SVG for every type, then time and memory of `state-large`; then the browser measured again.
  - [x] The editor: values by field and drag, a builder call for shared flowchart colours, opening files and Mermaid Live links, version history,
        embed code, the preview in its own tab, every type built from its bar, the C# view as a `dotnet run` file.
  - [x] Pictures that carry their Mermaid source, one-click fixes, a drawing of what changed between two versions.
  - [x] A README with a picture, the shortest call first, and an honest comparison. Its figures are renewed with the last benchmark run.
  - [x] `Diagramma.Cli`, the command `diagramma`: the basic options of Mermaid's own command, Markdown kept current with `--check`, an MCP server
        for AI assistants, and the projects of a solution as a diagram.
  - [x] `Diagramma.Markdig`: `src/Diagramma.Markdig` ([guide](../guide/markdown.md)).
  - [x] `Diagramma.EntityFrameworkCore`, an ER diagram from an EF Core model: `src/Diagramma.EntityFrameworkCore` ([guide](../guide/entity-framework.md)).
  - [x] `Diagramma.Blazor`, the component `<Diagram>`: `src/Diagramma.Blazor` ([guide](../guide/blazor.md)).
  - `Diagramma.AspNetCore`, a diagram as the answer to a request, is not published in 0.1 (owner, 2026-12-30): most apps need one line, which
    [the guide](../guide/aspnet-core.md) shows. It stays in `src/Diagramma.AspNetCore` with its tests, without pages in the API reference.
  - [ ] By the owner, before the first `publish`: nuget.org's trusted publishing policy covers every package that `nuget.yml` packs, which are
        `Diagramma`, `Diagramma.Editor`, `Diagramma.Markdig`, `Diagramma.EntityFrameworkCore`, `Diagramma.Blazor`
        and `Diagramma.Cli`.
- [ ] The PowerShell module, in 0.1 (owner, 2026-12-29: "add a binary PowerShell module under src/ as well with full functionality of the library"):
      `src/Diagramma.PowerShell` ([guide](../guide/powershell.md)).
  - [x] All that the command line can do (owner, 2026-12-30): `Compare-Diagram`, `Update-DiagramPicture` and `Start-DiagramServer`, solutions in
        `New-Diagram`, copies of Markdown in `Export-Diagram`, and `-Config` and `-Size`. Both share the code in `src/Shared`.
  - [x] Twelve commands, on the library's public API alone, with help and Pester tests against the built module.
  - [x] Any object, hashtable, JSON or deserialized object as classes, tables or a tree of its values, and types with those they lead to
        (owner, 2026-12-29: "better than what you have now"). An object of a class is drawn as its type is; only values made in PowerShell are read.
  - [x] The tests on Linux with PowerShell 7.6 (2026-12-29), all but those of the help, for PlatyPS could not be had there. The help is the same files
        on every system.
  - [ ] By the owner, once the repository is public: the environment `psgallery` with the secret `PSGALLERY_API_KEY`, then `powershell.yml` with
        `publish`. It has not run on GitHub yet. After that the guide's "Get the module" can say `Install-PSResource Diagramma`.
- [ ] The command line, in 0.1: `src/Diagramma.Cli`, the .NET tool `Diagramma.Cli` ([guide](../guide/command-line.md)).
  - [x] Drawing with mmdc's options, `docs`, `projects` and `mcp`, with tests. `nuget.yml` packs it beside the other two.
  - [x] `mcp` is written by hand: it answers after 90 ms and adds no dependency.
  - [x] `mcp` against a real client (2026-12-31): the official MCP Inspector 2.21.0 lists and calls the three tools of `diagramma mcp` and `Start-DiagramServer`, with the same answers.
  - The command stays one small package for every system in 0.1 (owner, 2026-12-31). Compiled ahead (ReadyToRun) its first flowchart takes 83 ms in
    place of 226, but the download grows from about 2.6 MB to 9 MB, and each system needs a package of its own. A candidate for later.
  - [x] The same pictures on Linux as on Windows with x64 (2026-12-30: 12,980 SVGs the same to the byte, the PNGs to the pixel): sines are taken in double precision for it (`Angle`), since two
        systems differ in the last bit of a single one. macOS and ARM are not tested.
  - [ ] By the owner, before the first `publish`: nuget.org's trusted publishing policy has to cover `Diagramma.Cli` too.
- [ ] nuget.org's policy for `nuget.yml` (made by the owner 2026-12-29) needs a sign-in within 7 days to become permanent. Nothing runs on
      GitHub while the repository is private (owner), so it will likely lapse on 2027-01-05. Once public: start it again on nuget.org's
      Trusted Publishing page, then run the workflow with `check`, which publishes nothing, or go straight to `publish`.
- [ ] Final check on Windows, by hand: `dotnet test tests/Diagramma.Fonts.Windows.Tests -c Release` (outside the solution). All 24 passed on 2026-12-30.
- [ ] Before the repository is public: rewrite the history of `main` again (owner, 2026-12-31), at the owner's word. Before that, take the results of the
      large benchmark run out of the notes in `history/`, for they are not published.
- [ ] At release, by the owner: make the repository public, set the repository variable `CI` to `on`, publish the packages (Actions > NuGet >
      `publish`, with the version; it refuses while the repository is private or on another branch) and the draft release it leaves, then the
      pages. The
      workflow (`.github/workflows/ci.yml`) is there and skips every job without the variable: tests, the hash of every drawing on x64
      and ARM64 on three systems, native code, the package, the newest SDK, and each week every comparison with Mermaid 13. It has not run on
      GitHub yet, so its first run may need a fix. (h 3132)
- [x] Last picture round: 1,528 sources (docs and Mermaid's own files) beside 13.0.0 at full size. Seven faults fixed (treemap headers and canvas, sankey width, packet labels, flat over nested theme variables, architecture labels and empty icons). A mindmap whose two cuts are equally even takes 13.0.0's, whose heights are added in the same order (274 of 281 such generated maps, from 248); circles and clouds, all of one size, may still differ.
- [x] A front matter title keeps its tags and markdown, as in 13.0.0 (`label-syntax-title`).
- [x] One label rule for every type (13.0.0 `labelSource`, D798), `markdownAlwaysOn` at every label place, and the styles in gantt, xychart, railroad, requirement and ER.
- [x] Thick outlines (`stroke-width: 10px`) have square outer corners, as in 13.0.0, in SVG and PNG alike.
- [x] An outline in the theme's gradient that is thicker than 2 px turns square corners in PNG too.
- [x] Last look before 0.1 (2026-12-31, `c3c8dd599`): 786 pairs of all 34 types beside 13.0.0 in its default theme, the two least alike of each type by eye.
  Links, crossings and boxes agree, 14 pairs were flagged and all of them known, and every difference seen has its ruling or comes from the page's width.
- [ ] A person looks over every type; each finding becomes a fix, a deliberate difference or accepted styling. Not started. (h 2061)
- [x] A benchmark that anyone can repeat: `bench/Comparison`, C# libraries alone, on the examples of Mermaid's documentation. Nothing goes to trackd/web before the owner's word, for that
      repository is public and this one is not. (h 4183)
- [x] Run the comparisons with one command that gives one summary: `npm run check` in `tools/mermaid-comparison`. CI later. (h 387)
- [ ] Run `bench/Comparison` again before a release and refresh its readme. The large run in `tools/benchmarks` is for our own work: its results are not published. (h 4084)

## Documentation

Asked for by the owner on 2026-12-30, to start when the public calls are final (lanes api-a and api-b) and to be in 0.1.

- [x] XML docs of every public type and member: what it does, its parameters, what it returns, what it throws, and an `<example>` on each
      call a user starts from. The compiler demands it: the exception for CS1591 in `.editorconfig` (Rendering, Text, Sixel, Layout) goes,
      and it holds for every published project. Examples in XML docs are compiled by a test, like those of the guide.
- [x] The XML files are in every NuGet package and beside the PowerShell module.
- [x] A reference for x64.se made from those XML files, a page per type with links between them, beside the guide. Made by our own script
      as the guide's copy is; the experimental syntax trees apart from the calls people start from. 203 pages; `tools/reference/MakeReference.cs`.
- [x] A gallery: every diagram type and chart with its picture, light and dark, its Mermaid text and its C# (`gallery.md` and four pages; `tools/readme/DrawGuide.cs` draws them).
- [ ] When the editor is online: links into it from the gallery, `https://x64.se/diagramma/editor/#d=<source, deflate-raw, base64url>`.
- [x] Options shown, not only listed: themes, layouts, line curves, limits and formats side by side.
- [x] Guides and help: first steps for C#, PowerShell, ASP.NET Core, Blazor, Markdown, EF Core, VS Code and the command line; common mistakes.
- [ ] Rewind recordings of the terminal (the scripts are ready in `docs/internal/recordings`; recorded at release, from the published module): pictures as sixel, text drawings, the PowerShell module, `diagramma compare`. The site has the way
      for it already (`input/<module>/examples`, `docs/add-module.md` in trackd/web), which records a published module.
- [ ] Nothing goes to trackd/web before the owner says so.

## Following upstream

- [ ] On each Mermaid 13.x release, run the inventory drift and the projection corpus again and record new or changed rows; changed
      rows of tier B go back to `partial` by themselves. None after 13.0.0 yet. (h 1588)
- [ ] A new feature of tier B is implemented once it has stayed the same over one upstream minor release, or once users ask for it;
      until then the support matrix lists it as "pending upstream". (h 1592)

## Drawings against 13.0.0

- [x] Faults of the drawing (clipping, overlap, contrast, small letters; `render-faults.test.mjs`), found by the generated sources. Accepted: a word of
      52 letters without a break meets another name on a wardley map of 300 px (3 of 100 sources), where every place is the map's meaning. Names on an
      inertia bar at full width are where the source's own `label [x, y]` puts them, as in 13.0.0. PNG of 5,000 sankey links near the pixel limit
      takes 3.1 s, 1.9 s of it the encoder: with PNG speed, below. (h 324)
- [x] Agentflow: the four gaps of rank placement, the room of a link to itself and an empty flow beside unlinked nodes were settled already
      (72 aimed drawings have the pages of 13.0.0, and of 183 generated ones the 16 that differ do so by label text, a straighter line or 2 px).
- [x] Agentflow: `font-size` in a style and the warnings on dropped properties were settled already (1,595 styled sources of `style-effects.mjs`, none
      differs without a ruling; pages and warnings of the same property in `style`, `classDef`, `linkStyle` and on a flow are those of 13.0.0).
- [x] Agentflow: `T.Interpolate` was settled already: 96 drawings with twelve curves in four directions have the pages of 13.0.0, and
      no curve strays more than 1 px from its line. (h 771)
- [x] Agentflow: `audit/configuration`: 108 drawings with fourteen keys. A `nodeSpacing` or `rankSpacing` of 0 was read as 50 (fixed);
      3 differ, by the ruling on the order of nodes. (h 772)
- [x] Agentflow: `audit/limits` was settled already: 100 nested flows are drawn and 101 refused in both, and the counts of links and of
      text are the limits listed in the support matrix. (h 772)
- [x] A blank line in a state's name, description or transition label goes, as in 13.0.0.
- [x] Requirement: the order of ranks and of tags was settled already; what differed was the room between ends on one side, a marker's width and 8 px. Of 200
      generated drawings with several relations, loops and long relations 81 pages differed, and 3 do now, by 1 px of rounding. (h 1005)
- [x] Bold letters past Latin-1 are measured at 1.1 times their regular width (every type); Latin-1 has Arimo's bold table. Accepted:
  Greek, Cyrillic, Polish and Czech words come within 4 % of a browser's, mostly wider, and Mermaid 13 gives every such letter one mean width.
- [x] A `font-size` in `em`, `ex`, `ch` or `%` of a style that comes to 1000 px or more of the theme's size warns, as one in pixels does.
- [x] ER: relationships across one to three frames and between two have the page sizes of 13.0.0, and an unknown theme name draws 13.0.0's
      default in seven types; both were settled already. An entity with attributes has no least width any more, as in 13.0.0.
- [x] Generated graph types (`generated-graph-sources.mjs`): of 3,200 sources (seed 13) none differs in meaning, and each that is read by us alone has a named ruling.
      The title has 13.0.0's colour in every theme. Two annotations, the italic title of a use case and a `;` behind a `#` colour are rulings; the name on two lines
      was the tool's reading. (h 1649)
- [x] Style properties (`style-effects.mjs`): a treemap leaf's size is in whole pixels, and a ZenUML group is painted in its colour with black or white
      words on it, as in 13.0.0. The end of an xychart's Hebrew label at the canvas is cut in 13.0.0 too. (h 1685)
- [x] Generated types that are not graphs (`generated-types.mjs`): seeds 4711 and 5150 (80 sources of each of 25 types, without event models and c4-beta) have
      13.0.0's sizes, but for rulings, math, a mindmap with two equally even cuts and a line height in one treemap. (h 1710)
- [x] ER relationships to their own subgraph under `layout: tidy-tree` and `grid`: the marks and the label have room of their own.
- [x] From the visual rounds: a label that starts with `fa:` is written as it stands, with a warning, in class, state, ER and requirement as in
      flowcharts, and markdown in requirement text is drawn as in 13.0.0. Line breaks in class titles, terminal labels on links back and on `<-->`, and ZenUML's text are settled. (h 1823)
- [x] Theme variables under a named theme (`generated-config.mjs --themes`): the last 4 of 14,508, all in state, are settled: a note's line takes
      `transitionColor`, `classic` keeps its own title band, and text that reads on an author's `mainBkg` is a ruling.
- [x] `ascii.padding: roomy` in text output. Boxes with compartments (class, requirement, ER attributes, JSON) stay compact, where 13.0.0 adds rows round each.
- [x] With an event model `curve`, line hops on the straight runs of the curved relations. (h 3809)
- [x] ER: names that break after signs and an empty subgraph were settled already: of the 142 sources in 13.0.0's own ER specs, the pages of all but one
      are the same, and that one is the ruling on a label of two words.
- [ ] Decide later: passes of 13.0.0 that change generated swimlanes alone. (h 2372)
- [ ] Policies for narrow hosts beyond those of mindmap, C4 grid, swimlane, packet and wardley wait until after 1.0, unless a stock
      example fails at the default width. (h 1413)
- [x] On a page that is too wide, ER with several relations in one gap is larger than 13.0.0's only by the room for whole cardinality marks, which is
      ruled ("an ER line that turns near its entity"): without that room 39 of 40 random pages at 420 px are 13.0.0's, and one is narrower.
- [x] `c4-beta` on a narrow page: the gaps close up and a sideways drawing turns down, as in 13.0.0; wrapping the texts after that is a
      ruling. Of 96 generated drawings none is wider than 13.0.0's at 380 px, where 58 run past the page and 84 of 13.0.0's.
- [x] The text output of a composite with an empty title keeps no row for it.
- [x] Very wide lines in PNG and sixel: the dashes of an open line over 8 px wide are outlines with the line's own corners, as in Chrome, and a tight
      curve is round at its outer side. A mitred corner at 1,000 px with `stroke-linecap:butt` is Chrome's; on a curve much tighter than the line is wide
      Chrome leaves out part of the stroke (at 1,000 px the whole crossbar that it draws at 200 px), and ours keeps SVG's shape.

## Terminal text

- [x] Parity with 13.0.0's text: C4 boxes without relations stand in its rows. A gantt's `Excluded` row, quadrant points with a style or class and
      emoji shortcodes were the same already; ZenUML's few columns more are its boxes and occurrences, a drawing of our own. (h 3276)
- [x] The triage of the known text differences (200 of 8,979 drawings): each names a ruling, and `text-causes.test.mjs` fails on one that does not. A
      treemap has 13's outlined tiles and numbered list; nine still differ, by a written 0 or a name used twice. Run `GeneratedTextTests` after
      each change of a text layout. (h 3315)
- [x] `src/Shared/Terminal.cs`, with which `diagramma` and `Show-Diagram` choose how to show a picture, asks the terminal: device attributes, kitty's query
      and the cell size in one question, 200 ms at most, then the environment variables. `TerminalAnswers` reads the answers and is tested without a
      console; `TerminalConsole` has the calls of the system. Not asked: tmux and screen (tmux 3.6 says "sixel" whatever terminal it runs in), SSH (an answer
      can come too late), VS Code on Windows (1.151 answers `?61;4c` also with `terminal.integrated.enableImages` off, its default), Apple's Terminal,
      CI and redirected input or output. Tried on Windows 11 in conhost, Windows Terminal 1.25 and VS Code, and on Ubuntu with xterm, screen, tmux and a
      pretended terminal; not on macOS. On Linux kernels without TIOCSTI a key that is typed during the question is lost.

## Code health and tests

- [ ] Split by `partial` files, moving code alone: `ThemeReader`, `PixelGraph`, `FlowchartSyntaxParser`, `SequencePixelLayout`,
      `ZenUmlSyntaxParser`, `EventModelingParser.Reader`, `ChartContent`. Check first what is left. (h 1422)
- [x] Drawing code that `FlowchartPixelLayout` and `PixelGraph` both have: the placing of group titles, the routes for line hops and the edges' text are
      shared (`GraphTitles`, `GraphDrawing`). How a box is drawn stays each one's own. (h 1445)
- [x] The lines through an `auto` title of an ER group, a namespace or a state are counted as 13.0.0 and the flowchart count them, the frame's own
      links included.
- [ ] One path for SVG, PNG and sixel: `PixelScene`'s scaling helpers and `SvgWriter`'s element tails; the 16-megapixel literal in
      `PixelScene.Rasterize`; a whole sixel frame of a cell scene is not the bytes `ImageRenderer` writes. For the owner: replace
      the cell rasterizer by `TextScene.Draw` (about 300 lines less, every cell image changes); whether SVG fits a label's glyphs into
      the laid-out width, as PNG does. (h 1515)
- [ ] Fold `PixelScene`'s repeated scaling of strokes and points, and the ring and shadow point code, into shared helpers. (h 4119)
- [ ] Prefer Mermaid's own suites where they cover a case; our own tests are for allocations, hostile input, rendering backends and the
      public API. (h 2124)
- [x] Code reached by no test: `ClearBeyond` and `PlaceHostEmpty` (TidyTree), `PastRoutes` (LaneFinish), `Same` (GridLayout); each has one now. (h 2130)
- [ ] Remove or merge tests in small, reviewed steps, with the same conformance and meaning numbers and the same hash. (h 2185)
- [x] `SwimlaneNarrowLayoutTests.Arrangement_AllocatesTheSameWhileTheJitTiersUp` failed when run alone (80 B a call): the JIT put a local dictionary in
      `LaneFinish.OpenTracks` on the stack once the code was hot. It is one for all drawings now, filled only for more than 8 links. The +88 B of
      loaded full runs was the pool trimmed under memory pressure, which `Allocations.Measure` allows for. (h 1244)

## Speed and memory

- [ ] Slow paths: `AgentflowRichLabel`; a grid for labels if 4,000 parallel edges ever matter (1.35 s). (h 1180)
- [ ] PNG beside SVG: the dated run on the quiet Windows machine with the Native AOT probes and the three native command lines; the
      Windows paths of `png.mjs` have not run; the guard on SVG labels covers the speed inputs alone. (h 3864)
- [x] PNG correctness: `png-check` at scale 2 and on the dark theme (`--scale 2`, `--theme dark`): lines and areas are the same in every case but
      a dot that the PNG drew for a dashed line of no length, now gone.
- [ ] PNG speed: deflate level, filters and colour type 2 are done (a third less time, files 14 % smaller together, 21 of 524 larger, the worst
      by 29 %). Parked: the other leads (checksums on ARM64, buffer sizes, `FillEdges`, tall narrow rasters) and what was measured are there. The pixels must not change. (h 4226)
- [ ] `state-large`, slower than it should be when last measured: the layout's node and box per state, the recorded commands, the
      parser's text buffers and the 5.6 MB SVG string. After Lay, `SortTotal`, `AlignLayer`, `Count` and `Sweep` lead in
      `gen/state/random`. (h 3902, h 3994, h 4123)
- [ ] Generated worst cases at Mermaid's caps: the search of block/nested's 250 edges and its PNG (about 250 ms), the PNG of
      `gen/sequence/deep` (about 1 s), the grid engine's lattice, C4 labels, architecture's `TryRoute`. (h 3986, h 4001, h 4008)
- [ ] Small charts: measure `pie-medium` again on a quiet machine. A styled overlap in a
      venn is still a polygon; sankey, radar and ishikawa have the largest polygons in SVG. (h 4026)
- [ ] Time to the first SVG with the JIT could be 50 to 80 ms shorter. (h 4081)
- [ ] Labelled links with a place of their own cost time and memory: tidy-tree with 4,000 links to and fro takes 702 MB, from 439; the
      lead is the 300 pieces a link is cut into. (h 4104)
- [ ] Clip rounded boxes by arc and segment, if the outline buffer shows up again. (h 4116)
- [ ] Searches with a lambda that captures, in code that draws; the places are listed there. (h 4125)
- [ ] `AddRange([...])` with a collection expression allocates in Railroad, EventModeling and Wardley. (h 4135)
- [ ] In optimised code `string.Create` with a formatted number can box 24 bytes each; about 40 places are left, and none was seen to grow
      with a drawing. (2026-12-28)
- [ ] Proposal: `ScenePart` could keep its link, callbacks and tooltip in an object made when needed, about 64 bytes a part. It is a
      public record, so equality and `with` must keep working. (h 4138)
- [ ] Diagramma in three builds beside Mermaid in the browser: all but `browser-wasm` with AOT, whose workload is not installed. (h 3734)
- [ ] FrankenMermaid: its licence grants no rights to Anthropic or anyone acting for it and counts benchmarking and analysis as use. So
      agents must not clone, read, build or run it. The author's written permission comes first, or the owner runs it by hand. (h 3742)

## After 1.0

- [ ] Math and the hand-drawn look. In 0.1 a formula is shown as written, with a warning, and `look: handDrawn` draws the plain diagram.
      `lane/math` has a design. (h 3558)
- [ ] An overload each of `Render` and `Arrange` with an `out` for that call's diagnostics. (h 4159)
- [ ] Fewer tries for the text of large swimlanes; tried, and no variant is free of losses. (h 3496)
- [ ] Swimlane speed on dense drawings: 800 links in 42 boxes took 883 ms, from 268 (2026-12-24, busy machine). (h 4164)
- [ ] Swimlane hubs of 500 boxes: more links through boxes and more crossings than in 13.0.0, accepted for 1.0. (h 4168)
- [ ] Memory of deeply nested text: composite states with regions, 24 levels, 386 MB at the peak. (h 4217)
- [ ] The layered layout costs more since it follows 13.0.0: use case median +21 %, class +5 %; not profiled. (h 4222)
- [x] The live editor for x64.se: code, drawing, a designer worked by mouse, templates, every export ([design](live-editor.md)). Tried as
      WebAssembly inside a local build of the site; it goes online with the pages. (h 4174)
- [ ] A label that is italic only through its node's style is measured upright by a host font (`ILabelFontFace`). (h 4231)
- [ ] Parked, large or outside the library: the ELK and TALA layout plugins, the language service. (h 3700)

## Named as left in finished items

Notes at the end of items that were ticked off. They were not checked again when this list was made (2026-12-28), and later work has
settled some, so check each one first.

- Meaning and reading:
  - facts without a projection: arrow and line kinds, styling, accessibility text, axis formats, c4-beta (h 309); event model box
    data and ZenUML fragments, references, dividers and groups (h 1128)
  - C4 `$link` and sprites (h 320)
  - a cut directive inside a name in wardley, railroad and cynefin; ZenUML not checked (h 1134)
  - a class statement without effect before another relation on its line; `class D c` before D exists (h 1301)
  - ZenUML's recovery lines: 4 on another line, 2 on another column (h 2176)
- Look:
  - `redux-dark` and `neo-dark` pies keep the classic dark palette (h 699); agentflow's gradient strips (h 793)
  - a venn title on an authored canvas (h 1038)
  - authored `emBox*` sizes, and the top axis of a horizontal xychart by 0.9 px (h 1271)
  - `ThemeVariables.Adjust` rounds at every step, 1 to 3 per channel (h 3591)
  - several settings at once: `rowOdd`, `rowEven` and `primaryTextColor` under a dark theme, journey faces, git `fontWeight`,
    an ink or stroke of `none`, the xychart palette written twice (h 3841)
- Messages:
  - `ASCII_DROPPED` for swimlanes in text (h 1637); `CONFIG_UNSAFE_VALUE` and `THEME_VARIABLE_DROPPED` (h 3236, h 3834)
  - 79 codes have no Mermaid name, and no diagnostic lists what was expected (h 3223)
- Settings and images:
  - `layout` and `theme` in a section, for types that do not read them (h 3237); fonts: bold widths, glyphs past Latin-1, flowchart
    `fontFamily` (h 3250)
  - SVG colours go to variables by value, not by role; the classes on parts cover six types (h 3155)
  - a limit on source and output length for pixels; an empty ER or requirement diagram under another engine (h 3177)
  - images in ZenUML, chart labels and table cells; the cap of 32 per label; no source position for the resolver (h 3209)
- Speed:
  - the heap of `PixelRouter.TryRoute`, line hops at the caps (450 MB), PNG of tall drawings, the cell router's search (h 1206)
  - memory of straight edges in lanes; the grid lattice; C4, block and ZenUML PNG; agentflow at 5,000 edges (h 1220)
  - a node with many links adds 6 d² widths (h 1782); C4 at its limit about 2 s, and crossings once its budget is spent (h 1805)
  - control-character checks in `ThemeReader`, event model, git and agentflow (h 1101, h 1105)
  - LINQ once a document in 35 files (h 3939)

## Not in 0.1

Terminal types beyond those drawn today, charts that Mermaid does not have beyond the small `ChartModel` of 0.1 (no text output), TextMate
and fullscreen integration, pixel-identical output, copying faults of the reference, running callbacks, and loading icon packs or CSS from outside (the host's resolvers stay the
way to do it).

### PowerShell Universal (deferred by the owner on 2026-12-30, after 0.1)

Nothing of it is in 0.1, the guide page included. From their documentation and our code; not tried on a server.

- PowerShell Universal runs on .NET 10 and PowerShell 7.6 since 2026.2, so `Diagramma` should load in it. `New-UDHtml -Markup` inserts SVG unchanged:
  `$source | Convert-Diagram -To Svg -Option @{ IdPrefix = 'net' }`, with an `IdPrefix` of its own for each diagram on a page.
- First step: a module of its own, `Diagramma.Universal`, tag `PowerShellUniversal`: `New-UDDiagram` with `-OnClick`, the app's light or dark theme and
  ids by itself. The server draws. It registers a JavaScript file with their `AssetService`, which exists only inside PowerShell Universal.
- With it: a guide page with recipes for apps, endpoints (`New-PSUApiResponse -ContentType`) and scripts, tried on a real server (developer licence, Devolutions account).
- Later: the editor as `New-UDDiagramEditor`. Open: how its WebAssembly file is served; Published Folders need a paid licence.
- Existing: ironmansoftware/ud-mermaid 0.0.1, Mermaid 9.4 in the browser, no click events.
