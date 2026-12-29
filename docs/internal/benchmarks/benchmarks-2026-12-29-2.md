# Benchmarks, 2026-12-29 (second page): newest competitors, speed, support and correctness

This page repeats the comparison with the newest version of every competitor and tool, and adds a check of what the
drawings hold against Mermaid 13's own. The tool is in `tools/benchmarks` (recipe: its `README.md`). The raw results are
not kept; the tables at the end are what `report.mjs` wrote. The page before this one is `benchmarks-2026-12-29.md`.

**What was measured:** Diagramma at `e6da23cfb`, the first commit of the new main. Main has moved since (`6365b2c58`):
it also draws `chartforgex-doc-08`, a sankey that Mermaid 13 refuses. That is not in these numbers. "Last time" below
is the page before this one, where Diagramma was `aab1324aa`.

## Results in short

- **Support: level with Mermaid 13, ahead of everyone else.** Of the 231 valid sources Diagramma draws 229, the same ones
  as Mermaid 13. Next are merman 202, pele and mermaid-cli 175, mmdr 173, ChartForgeX 166, Meziantou 155, Mermaider 138,
  go-mermaid 130, CanvasNet 82, beautiful-mermaid 50. Only go-mermaid changed since last time (120 before). 152 of the
  sources are our own fixtures, which favours us. On the 48 independent examples **ChartForgeX, merman and mmdr
  draw 47 and Diagramma 46**, as it refuses the two that Mermaid 13 refuses.
- **Correctness: right, and by far the widest, but not alone.** Diagramma's drawings have 99.7 % of the words in Mermaid
  13's labels over all 229 sources. Meziantou has 99.9 % and CanvasNet's SVG 99.8 %, over the 153 and 82 they draw. On
  the 78 that all five .NET engines draw, those three are level at 99.8 %, with ChartForgeX at 97.6 % and Mermaider at
  97.5 %. The seven words Diagramma lacks are listed below: two come from one fault, the rest are
  rulings or our own version number.
- **Warm .NET speed (SVG): fastest or level on 14 of 19 inputs.** The larger the diagram, the clearer the lead:
  `bench-flow-200` takes 1.00 ms, against 2.04 for Meziantou, 8.55 for Mermaider and 58.0 for ChartForgeX.
  - **Where we lose.** Meziantou's mean is lower on four small inputs (`class-medium`, `er-medium`, `flowchart-medium`,
    `sequence-medium`), all within the error. Mermaider is 4 times faster on `state-large` (5.63 against 22.1 ms), but
    its SVG has none of the state labels.
  - **Competitors have caught up some.** ChartForgeX 5.7.3 is up to 19 times faster than 5.5.0 (`bench-class-20` 64.9 →
    3.36 ms). Meziantou 1.0.21 allocates about half of what 1.0.18 did on the classic flowchart and class inputs.
  - Diagramma still allocates least on every input but `state-large`, where Mermaider draws the states without their labels.
- **Diagramma itself is no faster and no slower than last time.** Some first figures were higher; they did not repeat (see
  "Measured again"). Allocation is the same to the kilobyte.
- **Against Mermaid 13 in Chrome (SVG), warm:** Diagramma (.NET, JIT) is faster on 17 of the 18 inputs both ran, and on
  `flowchart-large` the two are level (36.9 ±4.5 against 34.5 ms; 24.5 when repeated). pele, in JavaScript, is close to
  Mermaid 13 and faster than it on `sequence-large` and `class-large`.
- **Cold start (SVG).** Native AOT has the first SVG in 24–29 ms on the small inputs with 11–13 MiB, first of the .NET
  engines on 15 of 19 inputs. **The Go and Rust programs are sooner:** go-mermaid 13–16 ms, merman 17–24 ms, and mmdr
  under 20 ms on most small inputs. Under JIT, Meziantou or Mermaider is sooner on 12 of 19 inputs.
- **Size: not our strength.** Brotli, Native AOT: Meziantou 2789 KiB, Mermaider 4176, Diagramma 5036, CanvasNet 6962,
  ChartForgeX 9117. NetWasm: Meziantou 1262, Mermaider 1431, Diagramma 2946, ChartForgeX 4638, CanvasNet 5331.
  Mermaid 13's own `mermaid.min.js` is 724.
- **In the browser Mermaid 13 is still faster and four times smaller.** It takes 0.36 / 1.93 ms for Flow10 / Flow200;
  Diagramma on NetWasm takes 0.60 / 4.00 (4.80 last time), the fastest of the .NET engines on both.
- **PNG: fastest .NET engine on all six inputs**, 2.36–43.3 ms warm against 8.7–210 for ChartForgeX and 12.2–53.5 for
  CanvasNet, with 30 to 215 times less allocation.
  - ChartForgeX's PNG path is 1.8 to 9 times faster than last time, so our lead over it has shrunk.
  - From process start (Native AOT): Diagramma 27–87 ms, CanvasNet 43–97, ChartForgeX 102–310, merman 48–187, mmdr 83–467.
    **go-mermaid is sooner on four of the six** (21–136 ms).
  - Mermaid 13 in a warm Chrome takes 58–141 ms per PNG, and its files are 0.54–0.76 times the size of ours.

## Versions: what moved

Each package was looked up at its own source (NuGet, npm, crates.io, the Go proxy, GitHub releases) on 2026-12-29.
"Used" is what every number on this page was made with.

| Package | Last time | Newest now | Its date | Used | Why not the newest |
| --- | --- | --- | --- | --- | --- |
| Mermaid | 13.0.0 | 13.0.0 | 2026-12-16 | 13.0.0 | |
| @mermaid-js/mermaid-cli | 12.2.0 | 12.2.0 | 2026-11-02 | 12.2.0 | |
| – the Mermaid inside it | 12.4.1 | 12.4.1 (newest 12.x) | 2026-12-01 | 12.4.1 | mermaid-cli has no release on Mermaid 13 yet |
| Mermaider | 0.20.2 | 0.20.2 | 2026-12-17 | 0.20.2 | |
| ChartForgeX.Mermaid | 5.5.0 | **5.7.3** | 2026-12-24 | 5.7.3 | |
| Meziantou.Framework.Mermaid | 1.0.18 | **1.0.21** | 2026-12-28 | 1.0.21 | |
| DemaConsulting.CanvasNet.Mermaid and .Viewer | 0.3.0 | **0.4.2** | 2026-12-26 | 0.4.2 | |
| merman (CLI and WASI module) | 0.13.1 | **0.14.0** | 2026-12-26 | 0.14.0 | |
| mmdr (mermaid-rs-renderer) | 0.3.1 | 0.3.1 | 2026-07-06 | 0.3.1 | |
| go-mermaid | 0.3.0 | **0.4.3** | 2026-12-23 | 0.4.3 | |
| pele | 1.13.0 | 1.13.0 | 2026-10-31 | 1.13.0 | |
| beautiful-mermaid | 1.1.3 | 1.1.3 | 2026-02-26 | 1.1.3 | |
| BenchmarkDotNet | 0.15.8 | 0.16.0-preview.2; stable 0.15.8 | 2026-09-23; 2025-11-30 | 0.15.8 | the newer one is a preview; timing stays on the stable release |
| Puppeteer | 25.19.0 | **26.3.0** | 2026-12-17 | 26.3.0 | mermaid-cli asks for 25.x; `package.json` overrides that, and it runs |
| Chrome headless shell | 158.0.8127.88 | **160.0.8195.19** (Puppeteer's pin) | with Puppeteer 26.3.0 | 160.0.8195.19 | |
| NetWasm SDK | 0.17.1 | **0.18.1** | 2026-12-27 | 0.18.1 | |
| .NET SDK / runtime | 10.0.405 / 10.0.16 | the same (newest of 10.0) | | 10.0.405 / 10.0.16 | |

- **CanvasNet can be compared as SVG now.** Its Mermaid package still only rasterises in public, but the Viewer package
  beside it writes SVG. That is the row `canvasnet-svg`; `canvasnet` stays the raster path.
- The 48 independent examples still come from the Mermaider 0.20.2 and ChartForgeX 5.5.0 documentation, so the sources
  are the same 236 as last time. The corpus was rebuilt and is identical, file by file.
- merman and go-mermaid passed their published SHA-256 checks. mmdr publishes none.
- Naiad and FrankenMermaid are left out.

## Correctness: how it is measured

"Renders" only says that an SVG came out. This part asks whether the drawing says and holds what Mermaid 13's own drawing
does. The reference is Mermaid 13.0.0 in Chrome, on the 229 sources it draws. All drawings, Mermaid's and Diagramma's too,
open in the same headless Chrome and go through the same rules (`correctness.mjs`; its header has them in full):

- **Whole labels.** A label is one text element of Mermaid's drawing. It is whole when the engine's text spells it, in
  order and in one place; it may be wrapped differently or set in capitals.
- **Label words.** The share of the words of Mermaid's labels that are somewhere in the drawing.
- **Words added.** Words in the drawing that no label of Mermaid's accounts for, per 100 words of Mermaid's.
- **Raw syntax.** Drawings that show source syntax or character codes (`&amp;`, `<br>`, `**`, `:::`) where Mermaid's does not.
- **Off the canvas.** Words with more than a tenth of their box outside the SVG's own edge.
- **Over each other.** Words that cover more than 15 % of a word of another line.
- **Shapes and links.** Counted from the engine's own markup for flowchart, sequence, class, state and ER, and only where
  that markup names them. merman (but for state and ER), go-mermaid and mmdr's shapes have no cell. Class diagrams with a
  note are left out, since engines differ in whether a note is a class.
- **Left out on both sides:** numbers the engine works out itself (axis ticks, percentages, dates), as each may choose
  its own. Diagramma's drawings are written with `SvgOptions.DataAst`, which adds invisible regions for the counts and
  changes nothing that shows.

**What it does not see:** colours, themes, line styles, arrowheads, the direction of a layout, and lines through labels.

### Does it tell the truth? One median source per type, looked at

For each of the 36 types, the source of median length was drawn by Mermaid 13 and the five .NET engines side by side.
The numbers held: every label scored missing was missing or different, and every added word was there. Where a number
misleads:

- **Too harsh on "whole", fair on "words".**
  - Pie: Mermaider and ChartForgeX write `Build 60 · 60%` where Mermaid writes `Build [60]`. All is there, but only 1 label
    of 4 is whole.
  - Requirement: both write `Type simulation` in two columns, without the colon. 2 of 10 whole.
  - Sankey: ChartForgeX writes 560.344 where Mermaid rounds to 560.34. 0 of 4 whole.
- **Too kind.**
  - Event modelling: Meziantou scores full marks, but one of its arrows runs straight through the word "Middle".
  - Swimlane: ChartForgeX and Meziantou lay it out left to right where Mermaid 13 goes top to bottom. Not scored.
  - Venn: Mermaider overlaps two sets that the source does not join. Not scored.
  - XY chart: Mermaider ignores the dark theme. Not scored.
  - Class: ChartForgeX, Mermaider and Meziantou draw an association with a filled arrowhead, Mermaid with an open one.
  - Wardley: ChartForgeX's links are almost too faint to see.
- **One drawing can carry a whole column.** All 46 of Mermaider's overlapping words are in `fixture-sequence-notes`,
  where it puts six notes on one row. That is why the table counts drawings first.
- **Mermaid is not always the better drawing.** In the same pictures it runs its arrow through the cynefin labels and its
  line through "Kettle" in the Wardley map. Diagramma moves those clear. Three words of Mermaid's own are off its canvas
  (`fixture-json-line-height`, `fixture-json-presentation-fonts`); none of Diagramma's are.
- The gantt picture shows a "today" line for Diagramma alone. That is this harness, which pins Diagramma's clock to
  2026-01-07 so that runs repeat.

### Diagramma's own differences

Diagramma differs from Mermaid 13 on 5 of the 229 sources. Four are rulings in `deliberate-differences.json` or the
project's own version number:

| Source | Difference | Ruling |
| --- | --- | --- |
| `fixture-info` | shows its own version, not 13.0.0 | deliberate |
| `fixture-yaml-core-strings`, `fixture-yaml-grammar-pairs` | YAML comments and pairs | deliberate |
| `chartforgex-doc-11` (packet) | writes a letter in the narrow field and the full label below, where Mermaid cuts it to `Re…` | deliberate |

**Faults of Diagramma's to fix:**

1. **Agentflow, `fixture-agentflow-label-wraps`.** `**co\u00adoperate** and *save*` with `wrappingWidth: 80`: Mermaid breaks
   at the soft hyphen (`**co-` / `operate**`); Diagramma keeps `**cooperate**` on one line, about 84 px wide, over the
   width it was given. The label has no `labelType`, and the existing test only covers `labelType: markdown`.
2. **`SvgOptions.DataAst`, `fixture-sequence` and `probe-state-fork-choice`.** The ids are not all Mermaid's, though
   `support-matrix.md` says they are. In a sequence diagram Mermaid writes `p:User`, `m:User>API` and `note:1`; Diagramma writes
   `n:User` and `e:User>API`, and nothing for the note. In a state diagram the start and end nodes (`n:[*]start`,
   `n:[*]end`) and their links have no id at all.

### The words Diagramma lacks

Mermaid 13's labels on the 229 sources have 2,228 words. Diagramma's drawings lack seven of them, 0.3 %, in four sources:

| Source | Words lacking | Cause |
| --- | --- | --- |
| `fixture-agentflow-label-wraps` | `co`, `operate` | **Fault**: the word is not broken at its soft hyphen, so it reads `cooperate` |
| `fixture-info` | `v13`, `0` | Deliberate: `info` shows Diagramma's version |
| `fixture-yaml-core-strings` | `ignored`, twice | Deliberate: a YAML comment is a comment, not part of the value |
| `chartforgex-doc-11` | `re` | Deliberate: Mermaid cuts `Ready` to `Re…`; Diagramma writes it in full under the packet |

`fixture-yaml-grammar-pairs` is the fifth source that differs. It lacks no word; two labels are put together differently.
The fault costs no letter: it is a line break that is not taken.

## Measured again

Three of Diagramma's figures came out higher than last time, although its code for them had hardly changed. They were run again on
the quiet machine straight after, with the same builds. The tables below keep the first figures.

| Figure | Last time | This run | Again |
| --- | ---: | ---: | ---: |
| SVG `flowchart-large`, JIT | 25.7 ms | 36.9 ±4.53 | 24.5 ±0.91 |
| SVG `class-large`, JIT | 16.3 ms | 20.1 ±2.76 | 16.8 ±1.76 |
| PNG `bench-flow-50`, JIT | 10.2 ms | 14.4 | 10.1 ±0.20 |
| PNG `bench-flow-50`, AOT, warm | 11.1 ms | 14.4 | 10.6 |
| PNG `bench-sequence-20`, AOT, warm | 9.4 ms | 13.4 | 9.0 |
| Interpreted `browser-wasm`, Flow200 | 24.9 ms | 31.7 | 19.4 and 15.4 |

So there is no slowdown. It also shows how far one run can be off: up to 50 % on the largest inputs. The interpreted
browser build is the least steady: its batches fall from about 50 to 18 ms within one run as the runtime warms up.

## What NetWasm 0.18.1 changes for the live editor

The editor on main is built with NetWasm 0.17.1. It was published twice from `6365b2c58`, with 0.17.1 and with 0.18.1, and both builds ran turn
about in the same headless Chrome (6 fresh pages each; median, with the lowest and highest):

| | 0.17.1 | 0.18.1 |
| --- | ---: | ---: |
| `Editor.wasm`, raw / brotli | 14,541 / 2,965 KiB | 14,267 / 2,943 KiB |
| Opening the module | 140 ms (137–160) | 127 ms (122–138) |
| `render`, `bench-flow-10` | 0.68 ms (0.67–0.71) | 0.67 ms (0.64–0.68) |
| `render`, `bench-flow-200` | 6.23 ms (5.82–6.34) | 5.65 ms (5.64–5.89) |
| `render`, `bench-sequence-20` | 0.82 ms (0.81–0.86) | 0.78 ms (0.77–0.81) |
| `render`, `bench-class-20` | 0.85 ms (0.83–0.87) | 0.80 ms (0.77–0.84) |
| `render`, `bench-pie-10` | 0.38 ms (0.37–0.40) | 0.37 ms (0.34–0.38) |

- **Answers are the same.** `render`, `model`, `csharp` and `png` were called on 293 sources: 1,172 answers, identical but for
  `render`'s own `ms` field.
- **Exported names are the same**: `Editor.d.mts`, `interop.json` and the 124 exports of the module. Only the hashed names of
  some `netwasm.runtime.*.mjs` files and the internal `Editor.wasm.type-symbols` differ.
- The only edit needed was the version in `Diagramma.Editor.csproj`. The page itself (worker, panels) was not tried on 0.18.1.

So the step is small and safe by these checks: about 1 % smaller, 9 % sooner open and up to 9 % faster.

## Environment and load

| | |
| --- | --- |
| CPU, RAM | AMD Ryzen 7 3700X, 8 cores / 16 threads; 32 GB |
| OS | Windows 11 Pro 10.0.26300, default power plan, nothing pinned to cores |
| .NET | SDK 10.0.405, runtime 10.0.16, Release, `InvariantGlobalization` |
| Node, browser | v26.13.0; Chrome headless shell 160.0.8195.19 |

One serial run, 10:00 to 11:25, with no build, test or other lane of this project running. Total CPU was sampled every 15 s
and includes the benchmark's own work:

| Stage | Time | CPU % average | CPU % highest |
| --- | --- | ---: | ---: |
| BenchmarkDotNet, SVG, `bench-*` | 10:00–10:08 | 26 | 99 |
| BenchmarkDotNet, SVG, per type | 10:08–10:13 | 32 | 98 |
| BenchmarkDotNet, PNG | 10:13–10:24 | 25 | 98 |
| JavaScript engines, first part | 10:24–10:37 | 26 | 53 |
| JavaScript engines, second part, native CLIs, .NET probes | 10:37–11:01 | 15 | 48 |
| Browser builds | 11:01–11:17 | 12 | 35 |
| PNG probes, browsers and CLIs | 11:18–11:25 | 17 | 31 |

The samples above 90 % are BenchmarkDotNet building its own runners. The desktop app and its background processes stayed open,
and a few short git and file commands ran during the PNG probes.

## Method and caveats

The method is the last page's, "Method" and "Caveats", with these additions:

- **Fidelity is now judged in part**, in the correctness tables. The support table still only says that an SVG came out.
- **Support counts here are of valid sources.** Some engines also draw invalid probes that they should refuse: mmdr 4 of 5,
  beautiful-mermaid 3, go-mermaid 2, ChartForgeX 1.
- **`canvasnet-svg`** is in the support, correctness and warm `bench-*` tables. CanvasNet's cold start, Native AOT, browser and
  PNG rows are its raster path.
- Warm .NET and browser figures come from different harnesses; read them as ratios.
- The per-type rows use 7 iterations. Below 0.1 ms their error is often as wide as the figure.
- mermaid-cli hung on `flowchart-large` again. Its process was ended after 7 minutes without output, so its large inputs
  show as errors, the ones after `flowchart-large` because of that stop.
- merman's WASI build stops at its own cap of 16,384 font measurements on four large inputs. Mermaider, Meziantou,
  ChartForgeX and CanvasNet refuse some large inputs by their own limits; CanvasNet draws no raster over 8,192 px a side.
- merman's PNGs of `bench-flow-50` and `bench-flow-200` are scaled down to 4,096 px high, so not like for like.
- `browser-wasm` AOT was skipped: it needs a machine-wide workload install.

## Tables

### Support summary

| Engine | Fixtures (renders) | Feature probes (renders) | Invalid probes rejected | Independent docs (renders) | Errors | Wrong type | Unsupported |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-node | 152/152 | 31/31 | 5/5 | 46/48 | 2 | 0 | 0 |
| mermaid13-chrome | 152/152 | 31/31 | 5/5 | 46/48 | 2 | 0 | 0 |
| diagramma | 152/152 | 31/31 | 5/5 | 46/48 | 2 | 0 | 0 |
| mermaid-cli | 98/152 | 31/31 | 5/5 | 46/48 | 4 | 0 | 52 |
| mermaider | 66/152 | 28/31 | 5/5 | 44/48 | 6 | 0 | 87 |
| chartforgex | 88/152 | 31/31 | 4/5 | 47/48 | 12 | 0 | 53 |
| meziantou | 78/152 | 31/31 | 5/5 | 46/48 | 0 | 0 | 76 |
| canvasnet | 33/152 | 28/31 | 5/5 | 21/48 | 0 | 0 | 149 |
| canvasnet-svg | 33/152 | 28/31 | 5/5 | 21/48 | 0 | 0 | 149 |
| merman | 124/152 | 31/31 | 5/5 | 47/48 | 18 | 0 | 11 |
| merman-wasi | 122/152 | 29/31 | 5/5 | 47/48 | 21 | 0 | 12 |
| mmdr | 95/152 | 31/31 | 1/5 | 47/48 | 58 | 0 | 0 |
| go-mermaid | 61/152 | 30/31 | 3/5 | 39/48 | 11 | 0 | 90 |
| pele | 98/152 | 31/31 | 5/5 | 46/48 | 2 | 0 | 54 |
| beautiful-mermaid | 15/152 | 22/31 | 2/5 | 13/48 | 181 | 0 | 0 |

### Support per diagram type (valid sources that render / valid sources of that type)

| Type | n | M13 Node | M13 Chrome | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet | canvasnet SVG | merman | merman WASI | mmdr | go-mermaid | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| agentflow | 21 | **21** | **21** | **21** | 20 | – | 11 | – | – | – | 20 | 19 | 19 | – | **21** | – |
| architecture | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | – | **3** | **3** | **3** | **3** | **3** | – |
| block | 4 | **4** | **4** | **4** | **4** | **4** | **4** | **4** | – | – | **4** | **4** | **4** | **4** | **4** | – |
| c4 | 5 | **5** | **5** | **5** | 4 | 4 | **5** | **5** | – | – | 4 | 4 | **5** | **5** | 4 | – |
| class | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | 6 | **7** | 6 |
| cynefin | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | – | **1** | **1** | **1** | – | **1** | – |
| er | 5 | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** |
| eventmodeling | 4 | **4** | **4** | **4** | **4** | – | 3 | **4** | – | – | **4** | **4** | – | – | **4** | – |
| flowchart | 28 | **28** | **28** | **28** | **28** | 24 | **28** | **28** | **28** | **28** | **28** | 26 | **28** | 26 | **28** | 23 |
| gantt | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | 3 | **6** | – |
| git | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – |
| info | 1 | **1** | **1** | **1** | **1** | – | – | – | – | – | **1** | **1** | – | – | **1** | – |
| ishikawa | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | – | **1** | **1** | **1** | – | **1** | – |
| journey | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | – | **3** | **3** | **3** | **3** | **3** | – |
| json | 25 | **25** | **25** | **25** | – | – | – | – | – | – | 10 | 10 | 1 | – | – | – |
| kanban | 5 | 4 | 4 | 4 | 4 | 4 | 4 | **5** | – | – | **5** | **5** | **5** | **5** | 4 | – |
| mindmap | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | – |
| packet | 5 | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | 2 | **5** | – |
| pie | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | – |
| quadrant | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | – | **3** | **3** | **3** | **3** | **3** | – |
| radar | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | – | **3** | **3** | **3** | **3** | **3** | – |
| railroad | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | – | **1** | **1** | **1** | – | **1** | – |
| requirement | 2 | **2** | **2** | **2** | **2** | **2** | **2** | **2** | – | – | **2** | **2** | **2** | **2** | **2** | – |
| sankey | 6 | 5 | 5 | 5 | 5 | **6** | **6** | **6** | – | – | 5 | 5 | **6** | **6** | **6** | – |
| sequence | 11 | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | 7 |
| state | 4 | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** |
| swimlane | 2 | **2** | **2** | **2** | **2** | – | **2** | **2** | – | – | **2** | **2** | **2** | – | **2** | – |
| timeline | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | – | – | **7** | **7** | **7** | **7** | **7** | – |
| treemap | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | – | – | **6** | **6** | **6** | 5 | **6** | – |
| treeview | 2 | **2** | **2** | **2** | **2** | **2** | **2** | **2** | – | – | **2** | **2** | **2** | – | **2** | – |
| usecase | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | – | **1** | **1** | **1** | – | **1** | – |
| venn | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | – | **3** | **3** | **3** | – | **3** | – |
| wardley | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | – | **1** | **1** | **1** | – | **1** | – |
| xychart | 10 | **10** | **10** | **10** | **10** | **10** | **10** | **10** | – | – | **10** | **10** | **10** | **10** | **10** | 5 |
| yaml | 27 | **27** | **27** | **27** | – | – | – | – | – | – | 16 | 15 | – | – | – | – |
| zenuml | 2 | **2** | **2** | **2** | **2** | – | **2** | – | – | – | **2** | **2** | **2** | 1 | – | – |

### Feature probes

R renders, E errors, W wrong type, U unsupported. For the invalid probes, R means the engine accepted invalid source.

| Probe | M13 Node | M13 Chrome | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet | canvasnet SVG | merman | merman WASI | mmdr | go-mermaid | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| flow-basic | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-subgraph | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-shapes-v11 | R | R | R | R | E | R | R | R | R | R | R | R | R | R | R |
| flow-markdown | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-classdef | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-style-linkstyle | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-click | R | R | R | R | E | R | R | R | R | R | R | R | R | R | R |
| flow-edge-ids | R | R | R | R | E | R | R | R | R | R | R | R | E | R | R |
| flow-elk | R | R | R | R | R | R | R | R | R | R | U | R | R | R | E |
| sequence-loop | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| sequence-activation-notes | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| sequence-autonumber-box | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| class-members | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| class-generics-annotations | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| state-composite | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| state-fork-choice | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| er | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| pie | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| gantt | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| mindmap | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| timeline | R | R | R | R | R | R | R | U | U | R | R | R | R | R | E |
| xychart | R | R | R | R | R | R | R | U | U | R | R | R | R | R | R |
| block | R | R | R | R | R | R | R | U | U | R | R | R | R | R | E |
| packet | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| accessibility | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| frontmatter-title | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| frontmatter-theme | R | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| init-directive | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| comments | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| unicode-labels | R | R | R | R | R | R | R | R | R | R | E | R | R | R | R |
| entity-codes | R | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| invalid-unclosed (invalid) | E | E | E | E | E | U | E | E | E | E | E | R | E | E | R |
| invalid-header (invalid) | U | U | E | U | U | U | U | U | U | E | E | E | U | U | E |
| invalid-sequence (invalid) | E | E | E | E | E | R | E | E | E | E | E | R | R | E | R |
| invalid-pie (invalid) | E | E | E | E | E | E | E | E | E | E | E | R | E | E | E |
| invalid-class (invalid) | E | E | E | E | E | E | E | E | E | E | E | R | R | E | R |

### Correctness against Mermaid 13

#### Every source Mermaid 13 draws

| Engine | Drawn | Label words | Whole labels | Words added per 100 | Drawings with raw syntax | Words off the canvas: drawings (words) | Words over each other: drawings (words) | Drawings with nothing to note |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-node | 229/229 | 100.0% | 99.9% | 0.0 | 0 | 2 (3) | 0 | 226/229 |
| diagramma | 229/229 | 99.7% | 99.6% | 0.4 | 0 | 0 | 0 | 224/229 |
| mermaid-cli | 175/229 | 99.1% | 98.7% | 1.2 | 0 | 1 (1) | 0 | 164/175 |
| mermaider | 137/229 | 97.0% | 89.1% | 9.9 | 3 | 0 | 1 (46) | 95/137 |
| chartforgex | 164/229 | 95.1% | 88.5% | 13.0 | 1 | 0 | 0 | 99/164 |
| meziantou | 153/229 | 99.9% | 99.2% | 0.2 | 0 | 0 | 1 (3) | 147/153 |
| canvasnet-svg | 82/229 | 99.8% | 99.8% | 0.2 | 0 | 0 | 0 | 81/82 |
| merman | 201/229 | 96.4% | 96.8% | 2.0 | 0 | 1 (1) | 0 | 179/201 |
| merman-wasi | 197/229 | 96.7% | 96.9% | 1.6 | 0 | 1 (1) | 0 | 175/197 |
| mmdr | 171/229 | 89.0% | 78.2% | 22.8 | 14 | 0 | 2 (4) | 88/171 |
| go-mermaid | 128/229 | 94.5% | 86.5% | 8.4 | 2 | 4 (9) | 2 (12) | 84/128 |
| pele | 174/229 | 99.1% | 95.7% | 3.1 | 0 | 1 (1) | 1 (2) | 152/174 |
| beautiful-mermaid | 50/229 | 85.5% | 86.5% | 13.9 | 5 | 0 | 0 | 21/50 |

#### The independent examples alone (other projects' documentation, not our fixtures or probes)

| Engine | Drawn | Label words | Whole labels | Words added per 100 | Drawings with raw syntax | Words off the canvas: drawings (words) | Words over each other: drawings (words) | Drawings with nothing to note |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-node | 46/46 | 99.8% | 99.7% | 0.2 | 0 | 0 | 0 | 45/46 |
| diagramma | 46/46 | 99.8% | 99.7% | 0.6 | 0 | 0 | 0 | 45/46 |
| mermaid-cli | 46/46 | 99.6% | 99.1% | 0.8 | 0 | 1 (1) | 0 | 43/46 |
| mermaider | 43/46 | 97.2% | 91.7% | 8.8 | 2 | 0 | 0 | 30/43 |
| chartforgex | 45/46 | 95.8% | 88.3% | 13.6 | 0 | 0 | 0 | 28/45 |
| meziantou | 44/46 | 99.8% | 99.7% | 0.4 | 0 | 0 | 0 | 43/44 |
| canvasnet-svg | 21/46 | 99.4% | 99.3% | 0.6 | 0 | 0 | 0 | 20/21 |
| merman | 46/46 | 99.6% | 99.1% | 0.2 | 0 | 1 (1) | 0 | 44/46 |
| merman-wasi | 46/46 | 99.6% | 99.1% | 0.2 | 0 | 1 (1) | 0 | 44/46 |
| mmdr | 45/46 | 87.5% | 79.6% | 10.5 | 3 | 0 | 0 | 23/45 |
| go-mermaid | 37/46 | 92.5% | 88.1% | 3.2 | 0 | 1 (1) | 1 (2) | 26/37 |
| pele | 45/46 | 99.4% | 96.3% | 1.7 | 0 | 0 | 0 | 40/45 |
| beautiful-mermaid | 13/46 | 84.3% | 87.2% | 6.5 | 1 | 0 | 0 | 6/13 |

#### The sources all five .NET engines draw

| Engine | Drawn | Label words | Whole labels | Words added per 100 | Drawings with raw syntax | Words off the canvas: drawings (words) | Words over each other: drawings (words) | Drawings with nothing to note |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | 78/78 | 99.8% | 99.8% | 0.5 | 0 | 0 | 0 | 77/78 |
| mermaider | 78/78 | 97.5% | 90.2% | 13.5 | 1 | 0 | 1 (46) | 54/78 |
| chartforgex | 78/78 | 97.6% | 92.6% | 10.8 | 0 | 0 | 0 | 53/78 |
| meziantou | 78/78 | 99.8% | 99.3% | 0.3 | 0 | 0 | 0 | 76/78 |
| canvasnet-svg | 78/78 | 99.8% | 99.8% | 0.2 | 0 | 0 | 0 | 77/78 |

#### Label words and whole labels per type

Each cell: the share of Mermaid 13's label words in the drawings / the share of its labels that are whole, over the sources the engine draws. – draws none.

| Type | n | M13 Node | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet SVG | merman | merman WASI | mmdr | go-mermaid | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| agentflow | 21 | 100 / 100 | 99 / 98 | 96 / 92 | – | 95 / 80 | – | – | 91 / 88 | 96 / 90 | 90 / 66 | – | 96 / 91 | – |
| architecture | 3 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – |
| block | 4 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – |
| c4 | 5 | 100 / 100 | 100 / 100 | 100 / 100 | 92 / 74 | 71 / 62 | 100 / 100 | – | 100 / 100 | 100 / 100 | 87 / 62 | 77 / 63 | 95 / 70 | – |
| class | 7 | 100 / 100 | 100 / 100 | 100 / 100 | 94 / 74 | 100 / 78 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 96 / 92 | 100 / 100 | 100 / 100 | 86 / 80 |
| cynefin | 1 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 13 / 11 | – | 100 / 100 | – |
| er | 5 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 |
| eventmodeling | 4 | 100 / 100 | 100 / 100 | 97 / 97 | – | 78 / 51 | 100 / 100 | – | 100 / 97 | 100 / 97 | – | – | 100 / 100 | – |
| flowchart | 28 | 100 / 100 | 100 / 100 | 100 / 100 | 98 / 96 | 93 / 96 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 93 / 87 | 100 / 98 | 100 / 100 | 81 / 87 |
| gantt | 6 | 100 / 100 | 100 / 100 | 100 / 100 | 90 / 79 | 88 / 86 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 76 / 72 | 81 / 71 | 100 / 100 | – |
| git | 3 | 100 / 100 | 100 / 100 | 100 / 100 | 96 / 95 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 96 / 95 | 75 / 78 | 100 / 100 | – |
| info | 1 | 100 / 100 | 33 / 0 | 0 / 0 | – | – | – | – | 0 / 0 | 0 / 0 | – | – | 33 / 0 | – |
| ishikawa | 1 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 85 / 83 | – | 100 / 100 | – |
| journey | 3 | 100 / 100 | 100 / 100 | 100 / 96 | 100 / 92 | 95 / 84 | 100 / 92 | – | 100 / 96 | 100 / 96 | 100 / 92 | 100 / 88 | 100 / 96 | – |
| json | 25 | 100 / 100 | 100 / 100 | – | – | – | – | – | 76 / 87 | 75 / 87 | 53 / 0 | – | – | – |
| kanban | 4 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 97 / 83 | 100 / 50 | 100 / 100 | – |
| mindmap | 6 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – |
| packet | 5 | 97 / 97 | 97 / 97 | 97 / 97 | 93 / 93 | 97 / 97 | 97 / 97 | 97 / 97 | 97 / 97 | 97 / 97 | 83 / 34 | 60 / 60 | 97 / 97 | – |
| pie | 7 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 62 | 100 / 62 | 100 / 91 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 25 | 100 / 100 | – |
| quadrant | 3 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – |
| radar | 3 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 78 / 26 | 95 / 94 | 100 / 100 | – |
| railroad | 1 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 66 | 100 / 100 | – | 100 / 100 | 100 / 100 | 66 / 33 | – | 100 / 66 | – |
| requirement | 2 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 20 | 94 / 20 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | 94 / 60 | 100 / 20 | – |
| sankey | 5 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 97 / 81 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | 70 / 27 | 100 / 100 | – |
| sequence | 11 | 100 / 100 | 100 / 100 | 100 / 100 | 99 / 93 | 100 / 96 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 99 / 98 | 100 / 100 | 100 / 100 | 70 / 68 |
| state | 4 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 |
| swimlane | 2 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | – |
| timeline | 7 | 100 / 100 | 100 / 100 | 100 / 97 | 100 / 93 | 100 / 93 | 100 / 93 | – | 100 / 97 | 100 / 97 | 81 / 82 | 100 / 93 | 100 / 97 | – |
| treemap | 6 | 100 / 100 | 100 / 100 | 100 / 100 | 82 / 76 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 85 / 79 | 100 / 100 | 100 / 100 | – |
| treeview | 2 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 76 | 100 / 100 | – | 100 / 100 | 100 / 100 | 91 / 69 | – | 100 / 100 | – |
| usecase | 1 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 66 / 66 | – | 100 / 100 | – |
| venn | 3 | 100 / 100 | 100 / 100 | 100 / 100 | 70 / 78 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 82 / 85 | – | 100 / 100 | – |
| wardley | 1 | 100 / 100 | 100 / 100 | 100 / 100 | – | 90 / 90 | 100 / 100 | – | 100 / 100 | 100 / 100 | 27 / 30 | – | 100 / 100 | – |
| xychart | 10 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | 100 / 100 | – | 100 / 100 | 100 / 100 | 97 / 95 | 95 / 95 | 100 / 100 | 96 / 95 |
| yaml | 27 | 100 / 100 | 99 / 98 | – | – | – | – | – | 92 / 92 | 91 / 91 | – | – | – | – |
| zenuml | 2 | 100 / 100 | 100 / 100 | 96 / 89 | – | 96 / 94 | – | – | 96 / 89 | 96 / 89 | 23 / 5 | 100 / 100 | – | – |

#### Shapes and links

Drawings whose count equals Mermaid 13's / drawings counted, shapes then links. A blank is an engine whose SVG does not mark them.

| Type | M13 Node | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet SVG | merman | mmdr | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| flowchart | 28/28, 28/28 | 28/28, 28/28 | 28/28, 28/28 | 24/24, 24/24 | 28/28, 28/28 | 28/28, 28/28 | 28/28, 28/28 |  | ·, 27/28 | 28/28, 28/28 | 19/23, 20/23 |
| sequence | 11/11, 11/11 | 11/11, 11/11 | 11/11, 11/11 | 11/11, 11/11 | 11/11, 11/11 | 11/11, 11/11 | 11/11, 11/11 |  | ·, 11/11 | 11/11, 11/11 | 7/7, 7/7 |
| class | 6/6, 6/6 | 6/6, 6/6 | 6/6, 6/6 | 6/6, 6/6 | 6/6, 6/6 | 6/6, 6/6 | 6/6, 6/6 |  | ·, 6/6 | 6/6, 6/6 | 4/5, 5/5 |
| state | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | 4/4, 4/4 | ·, 4/4 | 4/4, 4/4 | 4/4, 4/4 |
| er | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | 5/5, 5/5 | ·, 5/5 | 5/5, 5/5 | 5/5, 5/5 |

### .NET warm throughput (BenchmarkDotNet, JIT, MemoryDiagnoser)

Mean ms per render ± the 99.9% confidence-interval half-width. – means the engine rejects or cannot render that input, or it was not run (the per-type set ran only for the three fastest engines).

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet | canvasnet-svg |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 0.08 ±0.00 | 0.44 ±0.00 | 0.16 ±0.00 | 3.36 ±0.71 | 34.9 ±3.51 | 12.0 ±1.82 |
| bench-flow-10 | 0.04 ±0.00 | 0.40 ±0.03 | 0.10 ±0.01 | 3.03 ±0.48 | 11.3 ±0.26 | 6.47 ±0.60 |
| bench-flow-200 | 1.00 ±0.13 | 8.55 ±1.23 | 2.04 ±0.04 | 58.0 ±5.87 | – | – |
| bench-flow-50 | 0.20 ±0.01 | 1.19 ±0.04 | 0.42 ±0.00 | 9.85 ±1.59 | 42.5 ±2.93 | 19.9 ±2.46 |
| bench-pie-10 | 0.03 ±0.00 | 0.23 ±0.00 | 0.03 ±0.00 | 2.45 ±0.42 | 18.7 ±1.55 | 4.89 ±0.94 |
| bench-sequence-20 | 0.08 ±0.00 | 0.46 ±0.02 | 0.12 ±0.00 | 2.52 ±0.47 | 16.5 ±0.65 | 9.83 ±0.24 |
| class-large | 20.1 ±2.76 | 305 ±35.5 | – | – | – | – |
| class-medium | 0.10 ±0.09 | 0.80 ±0.46 | 0.07 ±0.05 | – | – | – |
| er-medium | 0.08 ±0.10 | 0.57 ±0.37 | 0.04 ±0.00 | – | – | – |
| flowchart-large | 36.9 ±4.53 | – | – | – | – | – |
| flowchart-medium | 0.08 ±0.09 | 0.41 ±0.21 | 0.04 ±0.00 | – | – | – |
| gantt-medium | 0.04 ±0.01 | 0.20 ±0.02 | 0.06 ±0.05 | – | – | – |
| mindmap-medium | 0.03 ±0.00 | 0.20 ±0.03 | 0.03 ±0.01 | – | – | – |
| pie-medium | 0.02 ±0.00 | 0.10 ±0.05 | 0.03 ±0.04 | – | – | – |
| sequence-large | 9.79 ±3.51 | 54.4 ±23.8 | – | – | – | – |
| sequence-medium | 0.09 ±0.07 | 0.25 ±0.10 | 0.06 ±0.02 | – | – | – |
| state-large | 22.1 ±3.41 | 5.63 ±0.38 | – | – | – | – |
| state-small | 0.03 ±0.02 | 0.38 ±0.29 | 0.07 ±0.05 | – | – | – |
| xychart-medium | 0.03 ±0.00 | 0.11 ±0.07 | 0.05 ±0.00 | – | – | – |

Managed allocation, KiB per render:

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet | canvasnet-svg |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 99.7 | 594 | 327 | 4514 | 9126 | 12145 |
| bench-flow-10 | 55.4 | 333 | 191 | 2671 | 4428 | 6575 |
| bench-flow-200 | 1008 | 5500 | 3271 | 48914 | – | – |
| bench-flow-50 | 255 | 1279 | 842 | 11962 | 16203 | 20570 |
| bench-pie-10 | 38.2 | 231 | 64.2 | 2791 | 4602 | 4916 |
| bench-sequence-20 | 122 | 420 | 203 | 3376 | 14681 | 13157 |
| class-large | 14772 | 83026 | – | – | – | – |
| class-medium | 40.3 | 258 | 97.3 | – | – | – |
| er-medium | 36.6 | 465 | 81.1 | – | – | – |
| flowchart-large | 30038 | – | – | – | – | – |
| flowchart-medium | 29.0 | 182 | 68.4 | – | – | – |
| gantt-medium | 34.9 | 121 | 61.0 | – | – | – |
| mindmap-medium | 32.7 | 133 | 53.1 | – | – | – |
| pie-medium | 16.2 | 86.2 | 36.3 | – | – | – |
| sequence-large | 9149 | 40540 | – | – | – | – |
| sequence-medium | 34.6 | 151 | 69.3 | – | – | – |
| state-large | 21275 | 1081 | – | – | – | – |
| state-small | 21.1 | 167 | 82.1 | – | – | – |
| xychart-medium | 32.6 | 105 | 72.2 | – | – | – |

### JavaScript per-render time and heap

Median of 5 batch means in ms (± 95% CI over batches), measured inside the runtime (inside the page for Chrome). mermaid-cli is timed end to end per call (it opens a page per render). E: error or timeout.

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 1.39 ±0.60 | 0.38 ±0.32 | 735 ±58.3 | 0.38 ±0.24 | 5.74 ±2.95 | 5.52 ±1.28 |
| bench-flow-50 | 0.65 ±0.73 | 0.68 ±0.04 | 902 ±54.4 | 1.30 ±0.23 | 21.6 ±3.71 | 15.3 ±1.56 |
| bench-flow-200 | 2.65 ±0.64 | 2.05 ±0.45 | 1425 ±49.3 | 2.22 ±1.35 | 71.8 ±12.8 | 54.2 ±1.82 |
| bench-sequence-20 | 1.12 ±0.38 | 0.37 ±0.14 | 382 ±25.1 | 0.22 ±0.12 | 0.21 ±0.05 | 38.5 ±1.57 |
| bench-class-20 | 1.31 ±0.35 | 0.35 ±0.26 | 768 ±71.0 | 0.37 ±0.22 | 6.70 ±1.56 | 16.3 ±1.28 |
| bench-pie-10 | 0.31 ±0.10 | 0.13 ±0.08 | 473 ±29.9 | 0.08 ±0.04 | E | 2.54 ±0.02 |
| class-medium | 0.54 ±0.15 | 0.28 ±0.23 | 773 ±54.2 | 0.26 ±0.11 | 3.26 ±0.91 | 5.83 ±0.28 |
| er-medium | 0.43 ±0.21 | 0.24 ±0.07 | 685 ±51.7 | 0.16 ±0.08 | 3.34 ±0.33 | 3.51 ±0.27 |
| flowchart-medium | 0.70 ±0.25 | 0.22 ±0.09 | 619 ±43.1 | 0.22 ±0.10 | 4.13 ±0.60 | 2.06 ±0.20 |
| gantt-medium | 0.56 ±0.28 | 0.26 ±0.08 | 284 ±7.75 | 0.15 ±0.08 | E | 1.68 ±0.02 |
| mindmap-medium | 0.43 ±0.16 | 0.17 ±0.07 | 446 ±15.0 | 0.09 ±0.02 | E | 2.81 ±0.09 |
| pie-medium | 0.11 ±0.02 | 0.07 ±0.03 | 459 ±33.8 | 0.05 ±0.01 | E | 0.92 ±0.04 |
| sequence-medium | 0.38 ±0.03 | 0.20 ±0.10 | 338 ±2.42 | 0.16 ±0.02 | E | 5.92 ±0.10 |
| state-small | 0.44 ±0.10 | 0.17 ±0.06 | 728 ±66.0 | 0.20 ±0.05 | 3.23 ±0.42 | 1.58 ±0.16 |
| flowchart-large | 55.6 ±35.3 | 34.5 ±1.23 | E | 35.4 ±2.94 | E | E |
| class-large | 53.1 ±10.3 | 32.8 ±4.24 | E | 19.5 ±2.07 | E | E |
| state-large | 55.5 ±12.2 | 34.7 ±3.85 | E | 34.5 ±4.94 | E | E |
| sequence-large | 24.5 ±5.55 | 25.8 ±2.47 | E | 10.2 ±1.52 | E | E |
| pie-large | 0.40 ±0.08 | 0.33 ±0.06 | E | 0.28 ±0.07 | E | 5.84 ±0.19 |

V8 sampled allocation, KiB per render (4 KiB sampling interval, collected objects included, DOM and native memory excluded; not comparable with .NET managed allocation):

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 350 | 155 | 92628 | 217 | 2419 | 47.0 |
| bench-flow-50 | 1000 | 550 | 92801 | 905 | 9937 | 100 |
| bench-flow-200 | 2954 | 1728 | 93251 | 3114 | 38110 | 297 |
| bench-sequence-20 | 626 | 286 | 44224 | 180 | 222 | 38.9 |
| bench-class-20 | 641 | 353 | 91960 | 340 | 3513 | 82.3 |
| bench-pie-10 | 134 | 77.1 | 55457 | 69.8 | E | 8.61 |
| class-medium | 261 | 117 | 91984 | 176 | 1112 | 38.2 |
| er-medium | 177 | 98.9 | 91419 | 113 | 1162 | 17.6 |
| flowchart-medium | 162 | 96.2 | 92627 | 133 | 1343 | 33.7 |
| gantt-medium | 143 | 70.2 | 39684 | 65.0 | E | 9.11 |
| mindmap-medium | 175 | 69.6 | 54888 | 37.8 | E | 36.5 |
| pie-medium | 52.0 | 26.3 | 55358 | 25.1 | E | 10.2 |
| sequence-medium | 171 | 81.5 | 41199 | 64.9 | E | 32.5 |
| state-small | 138 | 76.7 | 91731 | 121 | 1179 | 31.0 |
| flowchart-large | 60306 | 28713 | E | 40111 | E | E |
| class-large | 55599 | 31123 | E | 20349 | E | E |
| state-large | 66285 | 33372 | E | 45393 | E | E |
| sequence-large | 32727 | 19660 | E | 13576 | E | E |
| pie-large | 338 | 195 | E | 169 | E | 18.0 |

Errors and timeouts:

- mermaid-cli flowchart-large: timeout after 120 s
- mermaid-cli class-large: exit 1: 
- mermaid-cli state-large: exit 1: 
- mermaid-cli sequence-large: exit 1: 
- mermaid-cli pie-large: exit 1: 
- beautiful-mermaid bench-pie-10: Invalid mermaid header: "pie title Allocation". Expected "graph TD", "flowchart LR", "stateDiagram-v2", etc.
- beautiful-mermaid gantt-medium: Invalid mermaid header: "---". Expected "graph TD", "flowchart LR", "stateDiagram-v2", etc.
- beautiful-mermaid mindmap-medium: Invalid mermaid header: "---". Expected "graph TD", "flowchart LR", "stateDiagram-v2", etc.
- beautiful-mermaid pie-medium: Invalid mermaid header: "---". Expected "graph TD", "flowchart LR", "stateDiagram-v2", etc.
- beautiful-mermaid sequence-medium: Invalid mermaid header: "---". Expected "graph TD", "flowchart LR", "stateDiagram-v2", etc.
- beautiful-mermaid flowchart-large: Node ran out of heap (V8 heap limit)
- beautiful-mermaid class-large: Node ran out of heap (V8 heap limit)
- beautiful-mermaid state-large: Node ran out of heap (V8 heap limit)
- beautiful-mermaid sequence-large: Node ran out of heap (V8 heap limit)
- beautiful-mermaid pie-large: Node ran out of heap (V8 heap limit)
- merman-wasi flowchart-large: MERMAN_RESOURCE_LIMIT_EXCEEDED: resource limit `native_font_measurements` exceeded during native-font-measurement: actual=16385 maximum=16384 cause=ceiling; sim
- merman-wasi class-large: MERMAN_RESOURCE_LIMIT_EXCEEDED: resource limit `native_font_measurements` exceeded during native-font-measurement: actual=16385 maximum=16384 cause=ceiling; sim
- merman-wasi state-large: MERMAN_RESOURCE_LIMIT_EXCEEDED: resource limit `native_font_measurements` exceeded during native-font-measurement: actual=16385 maximum=16384 cause=ceiling; sim
- merman-wasi sequence-large: MERMAN_RESOURCE_LIMIT_EXCEEDED: resource limit `native_font_measurements` exceeded during native-font-measurement: actual=16385 maximum=16384 cause=ceiling; sim

### Rust and Go CLIs

Median wall time in ms per process (creation to exit, so process start-up is included) ± 95% CI over 7 runs, then peak working set in MiB. go-mermaid marginal: the extra ms per render when 10 inputs share one process. mmdr self: its own `--timing` total (parse, layout, render).

| Input | merman ms | mmdr ms | mmdr self ms | go-mermaid ms | go-mermaid marginal | merman MiB | mmdr MiB | go-mermaid MiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 20.7 ±0.85 | 74.3 ±10.8 | 67.4 | 12.9 ±0.34 | 0.81 | 13.1 | 8.02 | 9.43 |
| bench-flow-50 | 21.3 ±0.89 | 152 ±2.37 | 140 | 13.9 ±0.28 | 6.91 | 13.1 | 8.19 | 9.66 |
| bench-flow-200 | 23.7 ±1.31 | 273 ±6.05 | 257 | 15.9 ±0.79 | 8.78 | 13.3 | 8.41 | 11.0 |
| bench-sequence-20 | 17.9 ±1.31 | 18.2 ±0.48 | 9.18 | 13.4 ±0.31 | 6.07 | 12.0 | 6.27 | 9.50 |
| bench-class-20 | 18.3 ±0.32 | 15.8 ±0.54 | 7.08 | 13.7 ±0.37 | 5.85 | 13.4 | 7.04 | 9.45 |
| bench-pie-10 | 16.8 ±0.80 | 9.63 ±0.38 | 0.94 | 13.1 ±0.21 | 0.79 | 11.6 | 6.18 | 9.25 |
| class-medium | 18.4 ±1.11 | 11.5 ±0.20 | 2.85 | 15.7 ±0.62 | 0.56 | 13.9 | 6.93 | 9.56 |
| er-medium | 17.5 ±0.54 | 13.9 ±0.35 | 5.17 | 14.0 ±1.52 | 0.71 | 13.4 | 6.87 | 9.38 |
| flowchart-medium | 17.5 ±0.13 | 31.7 ±1.25 | 22.4 | 13.3 ±0.53 | 0.78 | 14.0 | 8.10 | 9.42 |
| gantt-medium | 17.3 ±0.65 | 9.51 ±0.16 | 0.84 | E |  | 12.5 | 6.17 |  |
| mindmap-medium | 18.9 ±0.62 | 9.48 ±0.08 | 0.87 | 15.8 ±0.57 | 0.69 | 12.6 | 6.26 | 9.23 |
| pie-medium | 20.3 ±1.08 | 9.58 ±1.15 | 0.97 | 15.4 ±1.00 | 0.80 | 12.0 | 6.15 | 9.23 |
| sequence-medium | 18.2 ±1.27 | 11.2 ±0.70 | 1.61 | 13.6 ±0.61 | 0.74 | 12.9 | 6.29 | 9.23 |
| state-small | 17.4 ±0.73 | 10.1 ±0.28 | 1.15 | 14.3 ±0.73 | 0.86 | 13.3 | 6.81 | 9.29 |
| flowchart-large | 95.7 ±2.10 | 305 ±4.94 | 270 | 54.5 ±2.57 | 33.4 | 34.8 | 25.0 | 23.7 |
| class-large | 129 ±6.60 | 1948 ±47.5 | 1915 | 99.5 ±2.34 | 79.2 | 42.5 | 15.8 | 22.6 |
| state-large | 221 ±14.0 | 17.7 ±0.18 | 9.28 | 333 ±27.4 | 275 | 55.9 | 6.14 | 27.0 |
| sequence-large | 53.3 ±1.45 | 53151 ±3008 | 52903 | 34.6 ±3.75 | 16.7 | 21.5 | 13.3 | 19.4 |
| pie-large | 16.6 ±1.27 | 9.95 ±0.26 | 1.17 | 14.9 ±1.65 | 1.02 | 11.5 | 6.12 | 9.29 |

### .NET cold start, JIT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 282 ±25.8 / 0.30 / 34.4 | 360 ±4.39 / 1.07 / 40.1 | 284 ±11.5 / 0.55 / 39.0 | 785 ±27.3 / 6.13 / 57.9 | 536 ±11.6 / 25.9 / 49.6 |
| bench-flow-50 | 282 ±12.5 / 1.23 / 34.8 | 376 ±30.9 / 4.58 / 41.1 | 283 ±5.99 / 2.27 / 39.8 | 639 ±7.36 / 34.6 / 60.2 | 767 ±11.3 / 72.9 / 59.1 |
| bench-flow-200 | 291 ±12.1 / 5.77 / 35.9 | 408 ±22.3 / 35.6 / 44.9 | 329 ±22.2 / 8.39 / 42.5 | 779 ±14.9 / 157 / 89.3 | E |
| bench-sequence-20 | 224 ±3.99 / 0.58 / 32.9 | 241 ±12.4 / 1.71 / 36.4 | 227 ±10.8 / 0.73 / 37.8 | 617 ±43.7 / 11.1 / 54.9 | 479 ±11.2 / 68.0 / 54.0 |
| bench-class-20 | 294 ±10.0 / 0.74 / 35.3 | 370 ±19.9 / 1.67 / 40.2 | 275 ±8.31 / 0.87 / 39.1 | 772 ±41.9 / 18.3 / 57.7 | 724 ±15.0 / 58.7 / 56.0 |
| bench-pie-10 | 280 ±11.0 / 0.18 / 32.7 | 176 ±1.89 / 0.81 / 34.5 | 257 ±13.7 / 0.20 / 38.4 | 599 ±32.0 / 15.9 / 54.5 | 495 ±36.3 / 41.2 / 46.1 |
| class-medium | 375 ±26.4 / 0.32 / 35.6 | 473 ±25.4 / 0.90 / 40.3 | 279 ±12.9 / 0.34 / 38.9 | 672 ±175 / 7.48 / 56.4 | 572 ±27.8 / 43.8 / 50.9 |
| er-medium | 304 ±2.23 / 0.24 / 35.4 | 302 ±22.4 / 1.34 / 36.9 | 268 ±2.08 / 0.26 / 38.7 | 593 ±7.95 / 5.41 / 55.3 | 516 ±15.8 / 33.5 / 48.4 |
| flowchart-medium | 293 ±2.65 / 0.20 / 34.7 | 376 ±6.62 / 0.66 / 40.2 | 284 ±15.9 / 0.25 / 38.8 | 808 ±29.6 / 4.21 / 55.7 | 504 ±13.7 / 21.0 / 47.7 |
| gantt-medium | 313 ±7.50 / 0.20 / 40.4 | 189 ±5.04 / 0.39 / 34.4 | 268 ±3.17 / 0.23 / 39.8 | 520 ±47.3 / 1.36 / 53.2 | 433 ±10.9 / 42.5 / 48.6 |
| mindmap-medium | 316 ±1.99 / 0.19 / 40.2 | 193 ±3.88 / 0.41 / 34.7 | 240 ±1.82 / 0.17 / 38.7 | 584 ±50.7 / 9.24 / 57.5 | 424 ±17.2 / 22.3 / 47.8 |
| pie-medium | 346 ±18.7 / 0.11 / 39.1 | 225 ±8.52 / 0.32 / 34.3 | 277 ±2.53 / 0.14 / 39.9 | 455 ±10.5 / 3.37 / 52.8 | 455 ±14.0 / 31.9 / 44.8 |
| sequence-medium | 375 ±27.7 / 0.24 / 40.2 | 248 ±15.7 / 0.52 / 36.2 | 290 ±11.8 / 0.27 / 39.5 | 571 ±73.7 / 2.73 / 53.4 | 430 ±8.42 / 35.7 / 47.3 |
| state-small | 303 ±5.25 / 0.17 / 35.4 | 350 ±24.0 / 0.57 / 39.7 | 284 ±8.76 / 0.26 / 39.1 | 599 ±61.5 / 3.10 / 55.8 | 488 ±11.3 / 12.5 / 47.7 |
| flowchart-large | 544 ±48.3 / 72.8 / 77.4 | E | E | E | E |
| class-large | 442 ±10.2 / 67.5 / 65.0 | 1065 ±98.0 / 403 / 83.1 | E | 3228 ±299 / 841 / 226 | E |
| state-large | 683 ±59.1 / 84.3 / 77.4 | 238 ±9.87 / 18.8 / 38.6 | E | E | E |
| sequence-large | 396 ±19.8 / 39.4 / 54.6 | 431 ±20.0 / 109 / 64.0 | E | 1569 ±24.2 / 305 / 127 | E |
| pie-large | 206 ±2.15 / 0.43 / 32.8 | 194 ±13.2 / 1.96 / 34.9 | 248 ±8.82 / 0.42 / 38.5 | 459 ±14.9 / 14.8 / 54.4 | 505 ±9.13 / 52.7 / 48.7 |

### .NET cold start, Native AOT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 24.2 ±1.04 / 0.13 / 11.8 | 27.9 ±0.89 / 0.53 / 14.9 | 31.4 ±2.09 / 0.21 / 14.0 | 82.8 ±1.20 / 2.96 / 30.9 | 41.1 ±1.60 / 12.4 / 20.6 |
| bench-flow-50 | 24.9 ±0.34 / 0.35 / 12.1 | 30.5 ±1.95 / 1.85 / 16.0 | 35.1 ±1.17 / 0.97 / 14.7 | 88.7 ±1.30 / 14.0 / 33.5 | 90.6 ±8.05 / 56.5 / 29.4 |
| bench-flow-200 | 25.9 ±1.64 / 1.23 / 13.1 | 39.8 ±1.10 / 10.0 / 20.0 | 37.3 ±1.70 / 3.08 / 17.5 | 168 ±12.3 / 59.1 / 59.9 | E |
| bench-sequence-20 | 24.4 ±0.51 / 0.15 / 11.5 | 27.1 ±1.26 / 0.81 / 13.7 | 32.3 ±1.93 / 0.27 / 13.8 | 75.9 ±0.89 / 3.53 / 28.9 | 53.7 ±1.01 / 25.1 / 26.7 |
| bench-class-20 | 27.2 ±1.24 / 0.16 / 11.9 | 28.7 ±0.47 / 0.87 / 15.2 | 30.1 ±0.43 / 0.35 / 14.1 | 81.0 ±7.27 / 4.94 / 30.7 | 86.5 ±5.83 / 43.3 / 26.8 |
| bench-pie-10 | 26.8 ±0.58 / 0.06 / 11.4 | 26.6 ±0.81 / 0.42 / 13.3 | 31.8 ±1.53 / 0.09 / 13.6 | 74.8 ±1.29 / 2.93 / 28.8 | 52.7 ±0.65 / 25.4 / 19.6 |
| class-medium | 29.0 ±1.23 / 0.15 / 12.1 | 28.4 ±0.76 / 0.63 / 15.0 | 29.4 ±0.85 / 0.17 / 13.9 | 74.3 ±2.77 / 2.88 / 29.3 | 42.2 ±0.41 / 13.5 / 21.7 |
| er-medium | 25.4 ±2.25 / 0.07 / 12.1 | 27.5 ±2.06 / 0.71 / 14.3 | 32.4 ±1.97 / 0.10 / 13.7 | 72.5 ±4.06 / 1.40 / 28.5 | 35.5 ±0.42 / 8.55 / 19.3 |
| flowchart-medium | 27.6 ±1.02 / 0.07 / 11.9 | 28.1 ±1.02 / 0.32 / 14.8 | 30.0 ±0.54 / 0.10 / 13.8 | 72.3 ±1.24 / 1.30 / 28.6 | 35.0 ±2.32 / 5.03 / 18.5 |
| gantt-medium | 25.0 ±0.76 / 0.08 / 12.5 | 27.0 ±2.09 / 0.19 / 13.2 | 29.8 ±1.48 / 0.13 / 14.0 | 70.8 ±0.63 / 0.64 / 26.9 | 39.4 ±0.75 / 11.1 / 21.0 |
| mindmap-medium | 25.2 ±0.86 / 0.06 / 12.4 | 26.8 ±0.53 / 0.21 / 13.2 | 29.7 ±2.07 / 0.06 / 13.8 | 78.9 ±4.95 / 4.39 / 30.6 | 34.3 ±1.14 / 5.98 / 19.7 |
| pie-medium | 24.7 ±0.81 / 0.03 / 12.0 | 26.6 ±0.59 / 0.14 / 13.1 | 29.7 ±2.19 / 0.05 / 13.8 | 71.4 ±1.80 / 1.27 / 27.0 | 46.9 ±3.52 / 19.3 / 18.2 |
| sequence-medium | 28.5 ±1.20 / 0.11 / 12.4 | 26.6 ±0.19 / 0.28 / 13.5 | 29.9 ±0.34 / 0.14 / 13.8 | 72.0 ±1.22 / 1.18 / 27.1 | 35.2 ±2.44 / 10.1 / 20.0 |
| state-small | 24.4 ±0.54 / 0.05 / 12.0 | 28.9 ±1.27 / 0.31 / 14.7 | 29.7 ±0.78 / 0.09 / 13.9 | 74.7 ±4.61 / 1.42 / 29.2 | 35.1 ±2.81 / 3.66 / 18.8 |
| flowchart-large | 62.1 ±1.10 / 30.2 / 47.9 | E | E | E | E |
| class-large | 52.9 ±5.12 / 20.4 / 35.8 | 612 ±9.95 / 561 / 59.9 | E | 1079 ±18.8 / 998 / 184 | E |
| state-large | 65.9 ±0.73 / 31.1 / 46.6 | 35.5 ±0.85 / 7.99 / 15.0 | E | E | E |
| sequence-large | 37.1 ±0.90 / 11.7 / 23.7 | 96.2 ±1.74 / 63.2 / 40.2 | E | 444 ±3.25 / 368 / 80.8 | E |
| pie-large | 23.6 ±0.58 / 0.14 / 11.5 | 27.2 ±0.16 / 1.05 / 13.6 | 29.9 ±0.22 / 0.16 / 13.7 | 79.0 ±1.78 / 5.37 / 28.0 | 62.5 ±1.18 / 33.1 / 22.2 |

### Build modes: payload, start-up, render time, memory

Payload: brotli (q11) / gzip (-9) KiB of what ships: the published directory for JIT (framework-dependent, so the shared runtime is not counted) and Native AOT; the files the page fetched for the browser builds. Start-up: JIT/AOT, ms from process creation to the first SVG of Flow10; browser, ms from navigation to ready with a cold cache (median of 5). Render: warm ms per render, Flow10 / Flow200. Memory: JIT/AOT, peak working set MiB of the Flow10 cold process; browser, JS heap MiB after the renders (WebAssembly linear memory is not in it).

| Engine | Mode | Payload KiB br / gz | Start-up ms | Render ms Flow10 / Flow200 | Memory MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| diagramma | JIT | 1702 / 2119 | 282 | 0.30 / 5.77 | 34.4 |
| diagramma | Native AOT | 5036 / 6660 | 24.2 | 0.13 / 1.23 | 11.8 |
| diagramma | browser-wasm, interpreted | 3125 / 3823 | 171 | 5.93 / 31.7 | 11.9 |
| diagramma | NetWasm 0.18.1 | 2946 / 4218 | 219 | 0.60 / 4.00 | 10.2 |
| diagramma | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| mermaider | JIT | 528 / 667 | 360 | 1.07 / 35.6 | 40.1 |
| mermaider | Native AOT | 4176 / 5587 | 27.9 | 0.53 / 10.0 | 14.9 |
| mermaider | browser-wasm, interpreted | 2369 / 2895 | 142 | 18.9 / 150 | 14.9 |
| mermaider | NetWasm 0.18.1 | 1431 / 2101 | 248 | 7.20 / 101 | 12.9 |
| mermaider | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| meziantou | JIT | 3314 / 3829 | 284 | 0.55 / 8.39 | 39.0 |
| meziantou | Native AOT | 2789 / 3665 | 31.4 | 0.21 / 3.08 | 14.0 |
| meziantou | browser-wasm, interpreted | 3156 / 3644 | 139 | 8.78 / 38.3 | 8.71 |
| meziantou | NetWasm 0.18.1 | 1262 / 1789 | 180 | 0.90 / 7.60 | 9.11 |
| meziantou | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| chartforgex | JIT | 2865 / 3496 | 785 | 6.13 / 157 | 57.9 |
| chartforgex | Native AOT | 9117 / 12332 | 82.8 | 2.96 / 59.1 | 30.9 |
| chartforgex | browser-wasm, interpreted | 4245 / 5120 | 167 | 68.4 / 690 | 10.6 |
| chartforgex | NetWasm 0.18.1 | 4638 / 6926 | 510 | 11.7 / 158 | 10.4 |
| chartforgex | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| canvasnet | JIT | 5382 / 7984 | 536 | 25.9 / E | 49.6 |
| canvasnet | Native AOT | 6962 / 10318 | 41.1 | 12.4 / E | 20.6 |
| canvasnet | browser-wasm, interpreted | 6398 / 9174 | 210 | 240 / E | 7.89 |
| canvasnet | NetWasm 0.18.1 | 5331 / 8224 | 376 | 26.5 / E | 10.5 |
| canvasnet | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| Mermaid 13.0.0 | mermaid.min.js in Chrome | 724 / 921 | 94.0 | 0.36 / 1.93 |  |
| merman 0.14.0 | WASI module (Node host; no browser build) | 6162 / 8940 |  | see the JS table (merman-wasi) |  |

Browser-build renders per input (warm ms per render, inside the page):

| Build | bench-flow-10 | bench-flow-200 | bench-sequence-20 | bench-class-20 | bench-pie-10 |
| --- | ---: | ---: | ---: | ---: | ---: |
| mermaid13 (mermaid.min.js) | 0.36 | 1.93 | 0.36 | 0.34 | 0.14 |
| NetWasm 0.18.1 canvasnet | 26.5 | E | 48.9 | 73.0 | 40.5 |
| NetWasm 0.18.1 chartforgex | 11.7 | 158 | 11.1 | 14.5 | 11.0 |
| NetWasm 0.18.1 diagramma | 0.60 | 4.00 | 0.60 | 0.70 | 0.40 |
| NetWasm 0.18.1 mermaider | 7.20 | 101 | 10.5 | 7.80 | 4.80 |
| NetWasm 0.18.1 meziantou | 0.90 | 7.60 | 0.60 | 0.60 | 0.30 |
| wasm-interp-canvasnet | 240 | E | 384 | 592 | 338 |
| wasm-interp-chartforgex | 68.4 | 690 | 56.7 | 59.2 | 61.5 |
| wasm-interp-diagramma | 5.93 | 31.7 | 3.59 | 3.05 | 1.41 |
| wasm-interp-mermaider | 18.9 | 150 | 10.7 | 9.89 | 4.94 |
| wasm-interp-meziantou | 8.78 | 38.3 | 4.13 | 3.94 | 1.75 |

### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)

Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.

| Input | Engine | Mean | Allocated | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | canvasnet | 41.64 ms | 10.43 MiB | 101×2780 | 36.0 KiB | 53.9% |
| bench-class-20 | chartforgex | 14.81 ms | 16.69 MiB | 167×1693 | 29.0 KiB | 31.6% |
| bench-class-20 | diagramma | 5.92 ms | 238.3 KiB | 93×2615 | 42.4 KiB | 57.8% |
| bench-flow-10 | canvasnet | 12.18 ms | 5.01 MiB | 137×1110 | 15.2 KiB | 46.9% |
| bench-flow-10 | chartforgex | 8.72 ms | 10.72 MiB | 197×1253 | 17.0 KiB | 41.5% |
| bench-flow-10 | diagramma | 2.36 ms | 123.0 KiB | 168×958 | 17.3 KiB | 51.0% |
| bench-flow-200 | canvasnet |  |  |  |  |  |
| bench-flow-200 | chartforgex | 210 ms | 200.37 MiB | 197×22533 | 343.7 KiB | 42.3% |
| bench-flow-200 | diagramma | 43.27 ms | 2.16 MiB | 168×18077 | 368.1 KiB | 49.6% |
| bench-flow-50 | canvasnet | 53.50 ms | 19.36 MiB | 137×5270 | 75.2 KiB | 48.4% |
| bench-flow-50 | chartforgex | 50.65 ms | 49.73 MiB | 197×5733 | 84.1 KiB | 42.1% |
| bench-flow-50 | diagramma | 14.40 ms | 548.6 KiB | 168×4562 | 87.8 KiB | 49.8% |
| bench-pie-10 | canvasnet | 21.77 ms | 5.91 MiB | 564×450 | 55.1 KiB | 46.5% |
| bench-pie-10 | chartforgex | 24.42 ms | 14.50 MiB | 820×460 | 36.4 KiB | 21.4% |
| bench-pie-10 | diagramma | 5.24 ms | 202.3 KiB | 564×450 | 55.8 KiB | 46.1% |
| bench-sequence-20 | canvasnet | 23.99 ms | 18.14 MiB | 450×1931 | 62.4 KiB | 9.3% |
| bench-sequence-20 | chartforgex | 77.88 ms | 88.97 MiB | 960×3204 | 97.9 KiB | 3.5% |
| bench-sequence-20 | diagramma | 9.24 ms | 424.0 KiB | 450×1904 | 87.4 KiB | 10.3% |

### Diagramma PNG cost split

Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.

| Input | Arrange | Rasterize | Scene to PNG | Encode (difference) | Encode share of source to PNG | Allocated arrange / scene to PNG | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 68.0 µs | 2.06 ms | 4.97 ms | 2.91 ms | 58% | 70.5 KiB / 167.8 KiB | 93×2615 | 42.4 KiB |
| bench-flow-10 | 39.8 µs | 633.6 µs | 2.13 ms | 1.49 ms | 69% | 44.8 KiB / 78.3 KiB | 168×958 | 17.3 KiB |
| bench-flow-200 | 764.0 µs | 13.03 ms | 49.99 ms | 36.96 ms | 73% | 811.2 KiB / 1.36 MiB | 168×18077 | 368.1 KiB |
| bench-flow-50 | 248.1 µs | 4.05 ms | 12.10 ms | 8.05 ms | 65% | 206.3 KiB / 342.3 KiB | 168×4562 | 87.8 KiB |
| bench-pie-10 | 15.8 µs | 1.71 ms | 5.42 ms | 3.71 ms | 68% | 21.1 KiB / 181.2 KiB | 564×450 | 55.8 KiB |
| bench-sequence-20 | 61.4 µs | 2.44 ms | 11.39 ms | 8.96 ms | 78% | 82.2 KiB / 341.8 KiB | 450×1904 | 87.4 KiB |

### PNG cold start (.NET probes, fresh process per run)

| Engine | Mode | Input | Process to first PNG ms | First PNG ms | Warm PNG ms | Allocated per PNG | Peak working set cold / warm | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | jit | bench-flow-10 | 315.7 | 212.1 | 6.05 | 123.0 KiB | 37.00 MiB / 39.38 MiB | 168×958 | 17.3 KiB |
| diagramma | jit | bench-flow-50 | 344.9 | 252.6 | 23.25 | 548.6 KiB | 40.83 MiB / 54.08 MiB | 168×4562 | 87.8 KiB |
| diagramma | jit | bench-flow-200 | 459.1 | 385.7 | 85.58 | 2.16 MiB | 52.64 MiB / 91.69 MiB | 168×18077 | 368.1 KiB |
| diagramma | jit | bench-sequence-20 | 282.5 | 181.1 | 21.28 | 424.0 KiB | 39.41 MiB / 55.10 MiB | 450×1904 | 87.4 KiB |
| diagramma | jit | bench-class-20 | 336.0 | 236.3 | 13.32 | 238.3 KiB | 37.90 MiB / 45.11 MiB | 93×2615 | 42.4 KiB |
| diagramma | jit | bench-pie-10 | 252.6 | 157.0 | 12.75 | 202.4 KiB | 36.56 MiB / 41.64 MiB | 564×450 | 55.8 KiB |
| chartforgex | jit | bench-flow-10 | 632.6 | 532.8 | 23.82 | 10.80 MiB | 64.35 MiB / 82.77 MiB | 197×1253 | 17.0 KiB |
| chartforgex | jit | bench-flow-50 | 757.4 | 674.2 | 129.53 | 50.26 MiB | 92.92 MiB / 189.11 MiB | 197×5733 | 84.1 KiB |
| chartforgex | jit | bench-flow-200 | 1170.5 | 1174.2 | 266.25 | 201.21 MiB | 203.49 MiB / 450.16 MiB | 197×22533 | 343.7 KiB |
| chartforgex | jit | bench-sequence-20 | 649.6 | 549.3 | 149.33 | 89.13 MiB | 132.95 MiB / 329.46 MiB | 960×3204 | 97.9 KiB |
| chartforgex | jit | bench-class-20 | 633.8 | 533.2 | 43.02 | 16.85 MiB | 64.99 MiB / 84.18 MiB | 167×1693 | 29.0 KiB |
| chartforgex | jit | bench-pie-10 | 555.9 | 439.3 | 64.49 | 14.53 MiB | 64.91 MiB / 89.68 MiB | 820×460 | 36.4 KiB |
| canvasnet | jit | bench-flow-10 | 539.1 | 443.1 | 69.33 | 5.14 MiB | 51.09 MiB / 67.04 MiB | 137×1110 | 15.2 KiB |
| canvasnet | jit | bench-flow-50 | 939.0 | 825.2 | 92.04 | 19.66 MiB | 63.05 MiB / 119.23 MiB | 137×5270 | 75.2 KiB |
| canvasnet | jit | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | jit | bench-sequence-20 | 512.3 | 405.2 | 57.63 | 18.28 MiB | 58.58 MiB / 82.76 MiB | 450×1931 | 62.4 KiB |
| canvasnet | jit | bench-class-20 | 772.4 | 669.3 | 84.67 | 10.54 MiB | 57.85 MiB / 69.68 MiB | 101×2780 | 36.0 KiB |
| canvasnet | jit | bench-pie-10 | 483.1 | 416.2 | 41.60 | 6.02 MiB | 48.47 MiB / 58.46 MiB | 564×450 | 55.1 KiB |
| diagramma | aot | bench-flow-10 | 27.3 | 3.2 | 2.20 | 123.0 KiB | 13.25 MiB / 15.67 MiB | 168×958 | 17.3 KiB |
| diagramma | aot | bench-flow-50 | 44.5 | 17.5 | 14.41 | 548.5 KiB | 16.57 MiB / 26.34 MiB | 168×4562 | 87.8 KiB |
| diagramma | aot | bench-flow-200 | 87.2 | 56.1 | 55.37 | 2.16 MiB | 26.90 MiB / 58.36 MiB | 168×18077 | 368.1 KiB |
| diagramma | aot | bench-sequence-20 | 42.3 | 14.6 | 13.36 | 424.0 KiB | 16.14 MiB / 23.98 MiB | 450×1904 | 87.4 KiB |
| diagramma | aot | bench-class-20 | 35.1 | 6.7 | 5.50 | 261.7 KiB | 13.79 MiB / 18.94 MiB | 93×2615 | 42.4 KiB |
| diagramma | aot | bench-pie-10 | 31.6 | 6.4 | 7.71 | 202.3 KiB | 13.32 MiB / 17.30 MiB | 564×450 | 55.8 KiB |
| chartforgex | aot | bench-flow-10 | 101.7 | 74.1 | 12.10 | 11.33 MiB | 37.29 MiB / 54.30 MiB | 197×1253 | 17.0 KiB |
| chartforgex | aot | bench-flow-50 | 134.5 | 101.0 | 53.94 | 52.28 MiB | 65.84 MiB / 126.59 MiB | 197×5733 | 84.1 KiB |
| chartforgex | aot | bench-flow-200 | 309.5 | 275.1 | 266.76 | 209.56 MiB | 150.58 MiB / 401.23 MiB | 197×22533 | 343.7 KiB |
| chartforgex | aot | bench-sequence-20 | 173.0 | 138.8 | 83.54 | 90.55 MiB | 100.14 MiB / 242.41 MiB | 960×3204 | 97.9 KiB |
| chartforgex | aot | bench-class-20 | 148.0 | 89.1 | 22.07 | 17.66 MiB | 38.49 MiB / 54.86 MiB | 167×1693 | 29.0 KiB |
| chartforgex | aot | bench-pie-10 | 102.1 | 67.8 | 24.63 | 14.95 MiB | 38.50 MiB / 61.86 MiB | 820×460 | 36.4 KiB |
| canvasnet | aot | bench-flow-10 | 43.4 | 18.7 | 14.04 | 5.08 MiB | 21.57 MiB / 31.02 MiB | 137×1110 | 15.2 KiB |
| canvasnet | aot | bench-flow-50 | 96.8 | 70.2 | 63.14 | 19.59 MiB | 32.89 MiB / 64.07 MiB | 137×5270 | 75.2 KiB |
| canvasnet | aot | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | aot | bench-sequence-20 | 62.0 | 36.1 | 31.63 | 18.24 MiB | 30.89 MiB / 47.06 MiB | 450×1931 | 62.4 KiB |
| canvasnet | aot | bench-class-20 | 79.6 | 52.2 | 47.00 | 10.51 MiB | 28.28 MiB / 36.08 MiB | 101×2780 | 36.0 KiB |
| canvasnet | aot | bench-pie-10 | 56.9 | 31.8 | 29.19 | 5.96 MiB | 21.54 MiB / 29.37 MiB | 564×450 | 55.1 KiB |

### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)

Memory is the resident size of the browser and its child processes after the renders, not a peak.

| Engine | Input | First PNG ms | Warm PNG ms | Browser memory | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-10 | 95 | 58.6 | 284.20 MiB | 168×956 | 11.0 KiB | 50.5% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-50 | 66 | 66.7 | 350.45 MiB | 168×4556 | 53.4 KiB | 49.2% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-200 | 156 | 140.9 | 495.98 MiB | 168×18056 | 217.2 KiB | 48.9% |
| mermaid13-chrome 13.0.0, element screenshot | bench-sequence-20 | 85 | 66.7 | 498.79 MiB | 450×1895 | 47.2 KiB | 10.0% |
| mermaid13-chrome 13.0.0, element screenshot | bench-class-20 | 72 | 60.7 | 548.92 MiB | 93×2612 | 24.2 KiB | 57.4% |
| mermaid13-chrome 13.0.0, element screenshot | bench-pie-10 | 72 | 58.3 | 549.83 MiB | 564×450 | 42.4 KiB | 46.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-10 | 664 | 705.7 | 177.52 MiB | 168×911 | 14.8 KiB | 14.8% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-50 | 818 | 833.9 | 180.67 MiB | 168×4311 | 73.8 KiB | 14.9% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-200 | 1487 | 1500.3 | 179.52 MiB | 168×17061 | 304.8 KiB | 15.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-sequence-20 | 453 | 416.9 | 182.84 MiB | 450×1977 | 91.6 KiB | 10.7% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-class-20 | 979 | 766.6 | 184.95 MiB | 94×2517 | 29.9 KiB | 53.3% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-pie-10 | 383 | 453.2 | 184.52 MiB | 562×450 | 49.2 KiB | 45.6% |

### PNG from native CLIs (one process per PNG)

| Engine | Input | Process ms | Peak working set | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| mmdr 0.3.1 | bench-flow-10 | 153.7 | 10.77 MiB | 145×1035 | 15.9 KiB | 47.9% |
| mmdr 0.3.1 | bench-flow-50 | 239.0 | 15.60 MiB | 147×4653 | 75.3 KiB | 51.0% |
| mmdr 0.3.1 | bench-flow-200 | 467.2 | 31.95 MiB | 156×15678 | 300.5 KiB | 50.5% |
| mmdr 0.3.1 | bench-sequence-20 | 117.4 | 15.77 MiB | 450×2013 | 63.6 KiB | 9.4% |
| mmdr 0.3.1 | bench-class-20 | 90.2 | 11.66 MiB | 109×3132 | 36.4 KiB | 52.6% |
| mmdr 0.3.1 | bench-pie-10 | 83.0 | 9.26 MiB | 442×360 | 30.2 KiB | 49.8% |
| merman 0.14.0 | bench-flow-10 | 48.2 | 19.00 MiB | 196×1031 | 14.8 KiB | 50.6% |
| merman 0.14.0 | bench-flow-50 | 99.4 | 21.36 MiB | 165×4096 | 63.9 KiB | 49.5% |
| merman 0.14.0 | bench-flow-200 | 187.3 | 21.91 MiB | 42×4096 | 48.8 KiB | 54.4% |
| merman 0.14.0 | bench-sequence-20 | 120.9 | 21.79 MiB | 450×2011 | 63.1 KiB | 9.0% |
| merman 0.14.0 | bench-class-20 | 83.5 | 20.86 MiB | 96×2627 | 43.8 KiB | 52.8% |
| merman 0.14.0 | bench-pie-10 | 60.2 | 17.14 MiB | 562×450 | 39.9 KiB | 46.7% |
| go-mermaid 0.4.3 | bench-flow-10 | 20.8 | 13.48 MiB | 124×994 | 13.8 KiB | 35.8% |
| go-mermaid 0.4.3 | bench-flow-50 | 41.9 | 20.77 MiB | 124×4674 | 70.4 KiB | 37.6% |
| go-mermaid 0.4.3 | bench-flow-200 | 135.6 | 44.31 MiB | 132×18474 | 302.2 KiB | 37.1% |
| go-mermaid 0.4.3 | bench-sequence-20 | 47.2 | 21.29 MiB | 336×1924 | 79.3 KiB | 10.0% |
| go-mermaid 0.4.3 | bench-class-20 | 31.2 | 16.13 MiB | 108×2345 | 33.6 KiB | 35.1% |
| go-mermaid 0.4.3 | bench-pie-10 | 26.0 | 13.56 MiB | 492×303 | 32.1 KiB | 35.5% |

### Draws the diagram

A PNG counts when at least 0.2% of its pixels are drawn (neither transparent nor the most common colour); an SVG when it contains at least 50% of the input's label words. A row that fails is not a render, however fast.

| Engine | PNG outputs that draw | SVG outputs with the labels | Failing |
| --- | ---: | ---: | ---: |
| canvasnet | 24/24 | – |  |
| canvasnet-svg | – | 22/24 | gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels) |
| chartforgex | 64/64 | 61/67 | architecture-small.svg (38% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), pie-large.svg (16% of labels), treemap-large.svg (1% of labels) |
| diagramma | 70/70 | 85/90 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), info-small.svg (0% of labels), treemap-large.svg (1% of labels) |
| go-mermaid | 6/6 | – |  |
| mermaid-cli | 6/6 | – |  |
| mermaid13-chrome | 6/6 | – |  |
| mermaider | – | 59/64 | architecture-small.svg (25% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), state-large.svg (0% of labels), treemap-large.svg (1% of labels) |
| merman | 6/6 | – |  |
| meziantou | – | 57/62 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), packet-large.svg (0% of labels), venn-large.svg (30% of labels) |
| mmdr | 6/6 | – |  |
