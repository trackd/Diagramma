# Benchmarks, 2026-12-30: newest competitors, speed, support and correctness

This page repeats the comparison with the newest version of every competitor and tool. The tool is in `tools/benchmarks`
(recipe: its `README.md`). The raw results are not kept; the tables at the end are what `report.mjs` wrote. The page before
this one is `benchmarks-2026-12-29-2.md`, "last time" below, where Diagramma was `e6da23cfb`.

**What was measured:** Diagramma at `f896ee344`.

## Results in short

- **Support: ahead of everyone.** Of the 231 valid sources Diagramma draws 230: the 229 that Mermaid 13 draws and one sankey
  that Mermaid 13 refuses. Next are merman 202, pele and mermaid-cli 175, mmdr 173, ChartForgeX 166, Meziantou 155,
  Mermaider 138, go-mermaid 130, CanvasNet 82, beautiful-mermaid 50; none of these changed. 152 of the sources are our own
  fixtures, which favours us. On the 48 independent examples Diagramma, ChartForgeX, merman and mmdr all draw 47.
- **Correctness: right, and by far the widest, but not alone.** Diagramma's drawings have 99.8 % of the words in Mermaid 13's
  labels over all 229 sources (99.7 % last time). Meziantou has 99.9 % and CanvasNet's SVG 99.8 %, over the 153 and 82 they
  draw. On the 78 that all five .NET engines draw, those three are level at 99.8 %.
- **Warm .NET speed (SVG): fastest on all but two of 19 inputs, once warmed up.** `bench-flow-200` takes 0.71 ms (1.00 last
  time), against 2.03 for Meziantou, 8.51 for Mermaider and 47.5 for ChartForgeX.
  - **Where we lose.** Mermaider is 3 times faster on `state-large` (5.49 against 16.1 ms), but its SVG has none of the
    state labels. On `bench-pie-10` Meziantou is level with us.
  - In the table below Meziantou's mean is also lower on six small inputs. That run has only two warm-up rounds, and Diagramma's
    error there is about as wide as its figure. With full warm-up Diagramma is the faster on all six (see "Measured again").
  - Diagramma allocates least on every input but `state-large`, and less than last time: 526 KiB for `bench-flow-200` (1008).
- **Against Mermaid 13 in Chrome (SVG), warm:** Diagramma (.NET, JIT) is faster on all 18 inputs both ran.
- **Cold start, Native AOT: first of the .NET engines on 18 of 19 inputs**, 24–30 ms on the small ones with 11–13 MiB. The
  lead over Mermaider is often only 2–4 ms. Mermaider is first on `state-large`. **The Go and Rust programs are sooner:** go-mermaid
  13–16 ms, merman 17–21, and mmdr under 20 ms on most small inputs (32–290 ms on flowcharts).
- **Cold start, JIT: a loss, and slightly worse than last time.** Meziantou or Mermaider is sooner on 16 of 19 inputs (12 last
  time): `bench-flow-10` takes 318 ms against 286 for Meziantou, `gantt-medium` 347 against 193 for Mermaider. Run turn about with last
  time's build, Diagramma has become 4–7 % slower to start (12–22 ms).
- **Size: not our strength, but better.** Brotli, Native AOT: Meziantou 2789 KiB, Mermaider 4175, Diagramma 4824 (5036 last
  time), CanvasNet 6962, ChartForgeX 9122. NetWasm: Meziantou 1198, Mermaider 1368, Diagramma 2568 (2946), ChartForgeX 4322,
  CanvasNet 5273. Mermaid 13's own `mermaid.min.js` is 724.
- **In the browser Mermaid 13 is still faster on a text it has seen, and three and a half times smaller.** It takes 0.37 / 1.79 ms for Flow10 /
  Flow200; Diagramma on NetWasm takes 0.40 / 2.90 (0.60 / 4.00 last time), the fastest of the .NET engines on both.
  - Mermaid keeps the analysis of a text it has drawn. When every label is new, the two are level on `bench-flow-200` (2.12 against 2.18 ms),
    Diagramma is ahead on the other flowcharts, the sequence and the class diagrams, and Mermaid on the pie.
  - While one label is typed, Mermaid is ahead on `bench-flow-200` (1.83 against 2.12 ms), `flowchart-large` (41 against 46) and the pie.
- **PNG: fastest .NET engine on all six inputs**, 1.68–32.4 ms warm (2.36–43.3 last time) against 10.4–200 for ChartForgeX and
  12.9–52.9 for CanvasNet, with 30 to 230 times less allocation.
  - From process start (Native AOT): Diagramma 27–68 ms, CanvasNet 44–98, ChartForgeX 91–343, merman 50–188, mmdr 88–469.
    **go-mermaid is sooner on four of the six** (24–125 ms).
  - Mermaid 13 in a warm Chrome takes 58–149 ms per PNG, but its files are 0.62–0.93 times the size of ours.

## Versions: what moved

Each package was looked up at its own source (NuGet, npm, crates.io, the Go proxy, GitHub releases) on 2026-12-30. Only one moved:
**Meziantou.Framework.Mermaid, 1.0.21 to 1.0.22** (published that day). Its support, correctness, speed and allocation are as last time.

| Package | Used | Note |
| --- | --- | --- |
| Mermaid | 13.0.0 | |
| @mermaid-js/mermaid-cli | 12.2.0 | holds Mermaid 12.4.1; no release on Mermaid 13 yet |
| Mermaider | 0.20.2 | |
| ChartForgeX.Mermaid | 5.7.3 | |
| Meziantou.Framework.Mermaid | **1.0.22** | 1.0.21 last time |
| DemaConsulting.CanvasNet.Mermaid and .Viewer | 0.4.2 | |
| merman (CLI and WASI module) | 0.14.0 | |
| mmdr (mermaid-rs-renderer) | 0.3.1 | |
| go-mermaid | 0.4.3 | |
| pele | 1.13.0 | |
| beautiful-mermaid | 1.1.3 | |
| BenchmarkDotNet | 0.15.8 | 0.16.0-preview.2 exists; timing stays on the stable release |
| Puppeteer, Chrome headless shell | 26.3.0, 160.0.8195.19 | |
| NetWasm SDK | 0.18.1 | |
| .NET SDK / runtime | 10.0.405 / 10.0.16 | |

merman and go-mermaid passed their published SHA-256 checks; mmdr's file has the digest that GitHub shows for it. Naiad and
FrankenMermaid are left out.

## Correctness

How it is measured, and what it does not see, is on the page before this one. The pictures were not judged one by one again; two sheets
(`fixture-sequence`, `probe-state-fork-choice`) were looked at, and agree with their scores.

Both faults named last time are gone: a label breaks at its soft hyphen, and sequence and state diagrams have Mermaid's own ids.
What is left of Diagramma's differences, on 4 of the 229 sources, is deliberate. Of the 2,228 words in Mermaid 13's labels five are lacking:

| Source | Words lacking | Why |
| --- | --- | --- |
| `fixture-info` | `v13`, `0` | `info` shows Diagramma's own version |
| `fixture-yaml-core-strings` | `ignored`, twice | a YAML comment is a comment, not part of the value |
| `chartforgex-doc-11` | `re` | Mermaid cuts `Ready` to `Re…`; Diagramma writes it in full under the packet |
| `fixture-yaml-grammar-pairs` | none | two labels are put together differently |

## Measured again

The first run (19:28–22:53) was disturbed until about 21:40: 38–52 % CPU in the .NET stages, against 25–32 % last time, and small figures
up to half as high again. What was running is not known, as only the total was recorded. The run also lost all native and .NET cold-start
rows after mmdr hung on `railroad-large`, because `run.mjs` stopped at its timeout; it now records such a row as an error.

So these were measured again on the quieter machine, and **the tables below hold the new figures**: all of BenchmarkDotNet, Mermaid 13 in Node and in Chrome,
the native programs and the .NET cold start. The cold starts were taken twice more, as the first repeat was itself disturbed (39 % CPU, every
engine 10–35 % slow). The other rows are from the quiet part of the first run, but for mermaid-cli's, which began in the busy part.

**Small inputs, warm.** The per-type run has 2 warm-up and 7 measured rounds. With BenchmarkDotNet's own warm-up and up to 20 rounds:

| Input | Diagramma | Meziantou |
| --- | ---: | ---: |
| `class-medium` | 0.044 ±0.001 ms | 0.056 ±0.001 |
| `er-medium` | 0.031 ±0.001 | 0.042 ±0.000 |
| `flowchart-medium` | 0.028 ±0.003 | 0.037 ±0.001 |
| `sequence-medium` | 0.038 ±0.001 | 0.043 ±0.001 |
| `mindmap-medium` | 0.026 ±0.000 | 0.028 ±0.001 |
| `pie-medium` | 0.015 ±0.000 | 0.020 ±0.000 |
| `state-small` | 0.021 ±0.000 | 0.043 ±0.001 |

**Cold start, JIT.** Diagramma came out up to 37 % slower than last time (`gantt-medium` 429 against 313 ms) while Meziantou stood still. The
three fastest engines were timed again (these are the JIT rows of the table), and last time's commit was built the same way and run turn about with this one, 21 processes each:

| Input | `e6da23cfb` | `f896ee344` |
| --- | ---: | ---: |
| `bench-flow-10` | 286 ms | 298 |
| `bench-flow-50` | 289 | 307 |
| `gantt-medium` | 315 | 331 |
| `mindmap-medium` | 323 | 345 |
| `class-medium` | 333 | 346 |
| `bench-sequence-20` | 228 | 240 |

So most of the jump was that run; 4–7 % is real. The cause was not looked for. `Diagramma.dll` has grown from 5,079 to 5,493 KiB.

## Environment and load

| | |
| --- | --- |
| CPU, RAM | AMD Ryzen 7 3700X, 8 cores / 16 threads; 32 GB |
| OS | Windows 11 Pro 10.0.26300, High performance power plan, nothing pinned to cores |
| .NET | SDK 10.0.405, runtime 10.0.16, Release, `InvariantGlobalization` |
| Node, browser | v26.13.0; Chrome headless shell 160.0.8195.19 |

One stage at a time, with no build or test of this project beside it. The CPU column includes the benchmark's own work, and in the
BenchmarkDotNet stages the building of its runners:

| Stage, as used in the tables | Time | CPU % average | CPU % highest |
| --- | --- | ---: | ---: |
| BenchmarkDotNet, SVG, `bench-*` | 22:58–23:05 | 23 | 99 |
| BenchmarkDotNet, SVG, per type | 23:05–23:10 | 28 | 99 |
| BenchmarkDotNet, PNG | 23:10–23:21 | 30 | 98 |
| Mermaid 13 in Node, then in Chrome | 23:48–23:49 | 34, 25 | 42 |
| pele, beautiful-mermaid, merman-wasi | 22:07–22:15 | about 12 | |
| Browser builds | 22:26–22:44 | 8 | 25 |
| PNG probes, browsers and CLIs | 22:45–22:52 | 20 | 72 |
| .NET cold start (AOT) and native programs | 23:51–00:05 | 13 | 28 |

The desktop's own programs stayed open. The JIT rows of the three fastest engines (00:09–00:14) and the two small tables above were taken after these, without a load log.

## Method and caveats

The method is the last page's, with these additions:

- **Diagramma is timed without the Mermaid source in its SVG** (`IncludeSource = false`), as no other engine writes it. It is on by default
  now, so a default SVG is larger by its source.
- Warm .NET and browser figures come from different harnesses; read them as ratios.
- Counts of shapes and links in Diagramma's sequence diagrams were 0 until `counters.json` was brought up to the ids Diagramma now writes.
- mermaid-cli did not finish `flowchart-large` or `state-large` in 120 s. mmdr takes about a minute for `sequence-large`; that one row is from the disturbed repeat (67 s, 53 last time).
- The editor's module gave no drawing for the three large texts in "as the text changes".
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
| diagramma | 152/152 | 31/31 | 5/5 | 47/48 | 1 | 0 | 0 |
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
| sankey | 6 | 5 | 5 | **6** | 5 | **6** | **6** | **6** | – | – | 5 | 5 | **6** | **6** | **6** | – |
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
| diagramma | 229/229 | 99.8% | 99.6% | 0.3 | 0 | 0 | 0 | 225/229 |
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
| agentflow | 21 | 100 / 100 | 100 / 100 | 96 / 92 | – | 95 / 80 | – | – | 91 / 88 | 96 / 90 | 90 / 66 | – | 96 / 91 | – |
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
| bench-class-20 | 0.09 ±0.00 | 0.65 ±0.18 | 0.16 ±0.00 | 3.24 ±0.56 | 33.1 ±3.46 | 11.6 ±1.13 |
| bench-flow-10 | 0.04 ±0.00 | 0.30 ±0.02 | 0.10 ±0.00 | 2.70 ±0.33 | 10.2 ±1.18 | 6.11 ±0.78 |
| bench-flow-200 | 0.71 ±0.01 | 8.51 ±1.24 | 2.03 ±0.05 | 47.5 ±8.91 | – | – |
| bench-flow-50 | 0.17 ±0.00 | 1.26 ±0.18 | 0.43 ±0.00 | 12.0 ±1.91 | 49.3 ±5.19 | 14.4 ±0.62 |
| bench-pie-10 | 0.03 ±0.00 | 0.23 ±0.01 | 0.03 ±0.00 | 2.31 ±0.46 | 17.7 ±0.26 | 3.68 ±0.05 |
| bench-sequence-20 | 0.08 ±0.00 | 0.53 ±0.10 | 0.13 ±0.00 | 2.74 ±0.50 | 16.0 ±0.10 | 9.82 ±0.18 |
| class-large | 12.4 ±0.28 | 287 ±12.6 | – | – | – | – |
| class-medium | 0.11 ±0.12 | 0.79 ±0.50 | 0.05 ±0.00 | – | – | – |
| er-medium | 0.09 ±0.09 | 0.51 ±0.33 | 0.04 ±0.00 | – | – | – |
| flowchart-large | 17.8 ±1.54 | – | – | – | – | – |
| flowchart-medium | 0.08 ±0.08 | 0.36 ±0.15 | 0.04 ±0.00 | – | – | – |
| gantt-medium | 0.04 ±0.02 | 0.20 ±0.09 | 0.07 ±0.05 | – | – | – |
| mindmap-medium | 0.03 ±0.02 | 0.22 ±0.06 | 0.03 ±0.00 | – | – | – |
| pie-medium | 0.03 ±0.02 | 0.10 ±0.05 | 0.03 ±0.02 | – | – | – |
| sequence-large | 7.87 ±0.20 | 53.6 ±14.5 | – | – | – | – |
| sequence-medium | 0.09 ±0.07 | 0.26 ±0.08 | 0.04 ±0.00 | – | – | – |
| state-large | 16.1 ±0.25 | 5.49 ±0.06 | – | – | – | – |
| state-small | 0.08 ±0.08 | 0.38 ±0.26 | 0.07 ±0.06 | – | – | – |
| xychart-medium | 0.04 ±0.02 | 0.11 ±0.08 | 0.08 ±0.05 | – | – | – |

Managed allocation, KiB per render:

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet | canvasnet-svg |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 90.6 | 594 | 327 | 4514 | 9165 | 12148 |
| bench-flow-10 | 36.1 | 332 | 191 | 2671 | 4430 | 6581 |
| bench-flow-200 | 526 | 5499 | 3271 | 48894 | – | – |
| bench-flow-50 | 137 | 1281 | 842 | 11966 | 16233 | 20582 |
| bench-pie-10 | 35.3 | 231 | 64.2 | 2791 | 4602 | 4916 |
| bench-sequence-20 | 92.3 | 420 | 203 | 3376 | 14681 | 13151 |
| class-large | 8753 | 83026 | – | – | – | – |
| class-medium | 33.6 | 258 | 97.3 | – | – | – |
| er-medium | 32.9 | 464 | 81.1 | – | – | – |
| flowchart-large | 11577 | – | – | – | – | – |
| flowchart-medium | 26.8 | 182 | 68.4 | – | – | – |
| gantt-medium | 32.9 | 121 | 60.0 | – | – | – |
| mindmap-medium | 29.8 | 133 | 53.1 | – | – | – |
| pie-medium | 16.7 | 86.2 | 36.3 | – | – | – |
| sequence-large | 7372 | 40540 | – | – | – | – |
| sequence-medium | 29.9 | 151 | 69.3 | – | – | – |
| state-large | 10059 | 1081 | – | – | – | – |
| state-small | 19.4 | 167 | 82.1 | – | – | – |
| xychart-medium | 29.1 | 105 | 72.2 | – | – | – |

### JavaScript per-render time and heap

Median of 5 batch means in ms (± 95% CI over batches), measured inside the runtime (inside the page for Chrome). mermaid-cli is timed end to end per call (it opens a page per render). E: error or timeout.

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 2.02 ±1.54 | 0.38 ±0.29 | 704 ±16.6 | 0.33 ±0.22 | 5.92 ±2.78 | 5.66 ±1.29 |
| bench-flow-50 | 1.12 ±0.62 | 0.64 ±0.10 | 888 ±20.0 | 1.05 ±0.13 | 20.3 ±3.97 | 15.7 ±1.62 |
| bench-flow-200 | 2.57 ±0.65 | 1.86 ±0.33 | 1350 ±55.0 | 2.67 ±0.71 | 72.0 ±10.8 | 53.5 ±3.76 |
| bench-sequence-20 | 0.80 ±0.49 | 0.40 ±0.14 | 367 ±5.32 | 0.25 ±0.10 | 0.19 ±0.05 | 38.9 ±0.96 |
| bench-class-20 | 1.35 ±0.51 | 0.41 ±0.34 | 775 ±21.3 | 0.39 ±0.26 | 6.91 ±1.55 | 15.6 ±1.29 |
| bench-pie-10 | 0.32 ±0.09 | 0.16 ±0.09 | 385 ±8.62 | 0.08 ±0.04 | E | 2.55 ±0.02 |
| class-medium | 0.55 ±0.21 | 0.30 ±0.25 | 749 ±72.5 | 0.30 ±0.06 | 3.29 ±0.35 | 5.83 ±0.35 |
| er-medium | 0.38 ±0.12 | 0.24 ±0.07 | 699 ±32.4 | 0.11 ±0.05 | 3.02 ±0.47 | 3.21 ±0.11 |
| flowchart-medium | 0.29 ±0.10 | 0.22 ±0.09 | 677 ±23.5 | 0.21 ±0.04 | 4.03 ±0.77 | 1.93 ±0.09 |
| gantt-medium | 0.34 ±0.20 | 0.23 ±0.07 | 288 ±12.4 | 0.14 ±0.03 | E | 1.57 ±0.12 |
| mindmap-medium | 0.32 ±0.14 | 0.17 ±0.07 | 449 ±30.3 | 0.07 ±0.01 | E | 2.81 ±0.21 |
| pie-medium | 0.15 ±0.02 | 0.06 ±0.04 | 429 ±28.6 | 0.05 ±0.01 | E | 0.90 ±0.04 |
| sequence-medium | 0.32 ±0.02 | 0.18 ±0.10 | 359 ±65.3 | 0.17 ±0.02 | E | 6.08 ±0.30 |
| state-small | 0.44 ±0.12 | 0.17 ±0.06 | 731 ±51.7 | 0.18 ±0.06 | 3.73 ±0.25 | 1.57 ±0.12 |
| flowchart-large | 62.7 ±10.9 | 35.4 ±3.23 | E | 34.8 ±5.75 | E | E |
| class-large | 59.6 ±6.39 | 39.7 ±3.23 | 61109 ±803 | 19.0 ±2.47 | E | E |
| state-large | 48.6 ±6.33 | 41.3 ±2.72 | E | 33.0 ±4.24 | E | E |
| sequence-large | 29.1 ±14.5 | 26.4 ±2.32 | 4762 ±49.4 | 10.5 ±1.51 | E | E |
| pie-large | 0.36 ±0.12 | 0.22 ±0.09 | 388 ±7.82 | 0.18 ±0.03 | E | 5.81 ±0.26 |

V8 sampled allocation, KiB per render (4 KiB sampling interval, collected objects included, DOM and native memory excluded; not comparable with .NET managed allocation):

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 324 | 162 | 92781 | 233 | 2390 | 52.7 |
| bench-flow-50 | 946 | 569 | 92857 | 949 | 9797 | 98.6 |
| bench-flow-200 | 2961 | 1725 | 93295 | 3099 | 38309 | 299 |
| bench-sequence-20 | 635 | 292 | 44291 | 157 | 214 | 40.5 |
| bench-class-20 | 646 | 351 | 91806 | 390 | 3520 | 84.7 |
| bench-pie-10 | 157 | 72.4 | 55403 | 65.9 | E | 12.7 |
| class-medium | 266 | 127 | 91779 | 155 | 1164 | 38.2 |
| er-medium | 183 | 102 | 91042 | 115 | 1110 | 21.6 |
| flowchart-medium | 184 | 84.6 | 92122 | 129 | 1406 | 34.5 |
| gantt-medium | 163 | 93.6 | 39544 | 48.4 | E | 9.11 |
| mindmap-medium | 153 | 69.6 | 54603 | 53.6 | E | 38.9 |
| pie-medium | 50.5 | 33.3 | 55285 | 19.4 | E | 9.28 |
| sequence-medium | 159 | 75.9 | 41341 | 58.5 | E | 26.0 |
| state-small | 161 | 78.5 | 91807 | 124 | 1143 | 28.6 |
| flowchart-large | 60805 | 28765 | E | 40057 | E | E |
| class-large | 54613 | 31168 | 101302 | 21659 | E | E |
| state-large | 66826 | 33153 | E | 45405 | E | E |
| sequence-large | 34415 | 19736 | 45494 | 12661 | E | E |
| pie-large | 333 | 194 | 55184 | 168 | E | 17.2 |

Errors and timeouts:

- mermaid-cli flowchart-large: timeout after 120 s
- mermaid-cli state-large: timeout after 120 s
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
| bench-flow-10 | 18.3 ±0.67 | 71.6 ±1.53 | 62.3 | 13.4 ±0.17 | 0.80 | 13.0 | 8.02 | 9.41 |
| bench-flow-50 | 17.8 ±0.54 | 153 ±14.8 | 142 | 14.3 ±0.54 | 6.82 | 13.2 | 8.19 | 9.79 |
| bench-flow-200 | 20.1 ±1.39 | 290 ±6.76 | 264 | 15.9 ±0.38 | 8.94 | 13.2 | 8.49 | 11.0 |
| bench-sequence-20 | 17.2 ±0.70 | 19.8 ±2.23 | 9.04 | 13.6 ±0.30 | 6.61 | 11.9 | 6.26 | 9.36 |
| bench-class-20 | 18.2 ±0.92 | 16.1 ±0.80 | 7.10 | 14.4 ±0.63 | 6.37 | 13.4 | 6.96 | 9.66 |
| bench-pie-10 | 16.6 ±0.31 | 9.54 ±0.37 | 0.98 | 13.3 ±0.33 | 0.76 | 11.5 | 6.17 | 9.27 |
| class-medium | 19.0 ±0.96 | 11.3 ±1.09 | 2.64 | 14.9 ±1.04 | 0.64 | 13.9 | 6.98 | 9.47 |
| er-medium | 17.8 ±0.24 | 14.0 ±0.85 | 5.09 | 13.8 ±0.67 | 0.71 | 13.5 | 6.85 | 9.43 |
| flowchart-medium | 18.0 ±0.41 | 32.0 ±0.49 | 22.2 | 14.2 ±1.11 | 0.74 | 13.9 | 8.20 | 9.36 |
| gantt-medium | 17.9 ±0.50 | 9.41 ±1.36 | 0.98 | E |  | 12.3 | 6.18 |  |
| mindmap-medium | 18.2 ±0.64 | 9.23 ±0.35 | 1.02 | 13.3 ±0.80 | 1.01 | 12.5 | 6.25 | 9.25 |
| pie-medium | 17.4 ±0.94 | 9.37 ±0.25 | 1.03 | 14.3 ±0.43 | 0.65 | 12.1 | 6.14 | 9.23 |
| sequence-medium | 19.0 ±1.05 | 9.88 ±0.49 | 1.15 | 13.6 ±0.87 | 0.92 | 12.8 | 6.26 | 9.39 |
| state-small | 20.6 ±1.55 | 9.91 ±0.22 | 1.38 | 15.3 ±1.26 | 0.70 | 13.2 | 6.82 | 9.17 |
| flowchart-large | 96.7 ±1.68 | 306 ±16.1 | 275 | 58.5 ±3.48 | 31.9 | 34.6 | 24.9 | 23.6 |
| class-large | 131 ±5.78 | 1968 ±36.4 | 1940 | 116 ±2.72 | 79.2 | 42.8 | 15.9 | 21.6 |
| state-large | 230 ±15.4 | 18.2 ±0.45 | 9.29 | 287 ±12.9 | 260 | 56.0 | 6.14 | 25.3 |
| sequence-large | 54.4 ±1.71 | 67218 ±2713 | 65696 | 35.8 ±3.24 | 17.3 | 21.3 | 13.3 | 20.0 |
| pie-large | 16.8 ±0.34 | 9.94 ±0.91 | 1.43 | 13.2 ±0.42 | 0.90 | 11.5 | 6.12 | 9.14 |

### .NET cold start, JIT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 318 ±7.23 / 0.28 / 34.7 | 365 ±9.27 / 1.06 / 40.1 | 286 ±2.50 / 0.59 / 39.0 | 626 ±14.9 / 6.39 / 57.9 | 535 ±7.96 / 43.5 / 49.5 |
| bench-flow-50 | 304 ±7.99 / 1.03 / 35.0 | 379 ±10.6 / 4.83 / 41.0 | 293 ±9.00 / 2.31 / 39.7 | 641 ±7.99 / 31.1 / 60.4 | 770 ±6.57 / 79.1 / 59.1 |
| bench-flow-200 | 305 ±3.15 / 3.60 / 35.7 | 391 ±4.85 / 30.7 / 45.0 | 296 ±3.00 / 8.72 / 42.5 | 794 ±19.4 / 154 / 89.1 | E |
| bench-sequence-20 | 240 ±2.05 / 0.56 / 33.3 | 226 ±9.59 / 1.72 / 36.4 | 231 ±2.59 / 0.74 / 37.8 | 480 ±22.0 / 8.35 / 54.8 | 487 ±11.0 / 68.0 / 54.0 |
| bench-class-20 | 324 ±9.03 / 0.54 / 35.7 | 344 ±10.6 / 1.69 / 40.0 | 284 ±6.65 / 0.89 / 39.1 | 594 ±10.2 / 10.3 / 57.6 | 730 ±9.40 / 70.5 / 56.3 |
| bench-pie-10 | 233 ±2.34 / 0.25 / 33.4 | 180 ±6.28 / 0.83 / 34.5 | 254 ±4.79 / 0.20 / 38.4 | 460 ±15.7 / 9.86 / 54.5 | 497 ±22.2 / 62.6 / 46.2 |
| class-medium | 348 ±1.35 / 0.32 / 36.0 | 375 ±5.73 / 0.85 / 40.2 | 313 ±15.3 / 0.33 / 38.9 | 626 ±11.7 / 6.18 / 56.5 | 568 ±8.95 / 73.3 / 50.8 |
| er-medium | 334 ±5.85 / 0.24 / 35.8 | 263 ±8.75 / 1.38 / 36.7 | 282 ±9.35 / 0.26 / 38.7 | 589 ±9.02 / 3.29 / 55.5 | 515 ±5.76 / 30.8 / 48.4 |
| flowchart-medium | 316 ±11.6 / 0.20 / 35.0 | 390 ±15.9 / 0.65 / 40.3 | 291 ±10.8 / 0.24 / 38.9 | 635 ±16.7 / 2.82 / 55.8 | 501 ±8.50 / 20.6 / 47.6 |
| gantt-medium | 347 ±10.5 / 0.22 / 42.0 | 193 ±9.22 / 0.39 / 34.5 | 274 ±8.04 / 0.23 / 39.6 | 506 ±9.76 / 1.36 / 53.1 | 450 ±12.2 / 52.1 / 48.6 |
| mindmap-medium | 345 ±14.9 / 0.20 / 42.0 | 197 ±1.72 / 0.42 / 34.8 | 248 ±11.8 / 0.17 / 38.7 | 581 ±16.4 / 9.39 / 57.4 | 429 ±7.01 / 23.3 / 47.7 |
| pie-medium | 288 ±7.72 / 0.12 / 41.0 | 181 ±7.07 / 0.27 / 34.2 | 283 ±10.5 / 0.15 / 39.9 | 456 ±11.6 / 3.35 / 52.8 | 456 ±7.52 / 32.5 / 44.7 |
| sequence-medium | 352 ±7.04 / 0.24 / 41.8 | 218 ±6.57 / 0.54 / 36.2 | 267 ±6.51 / 0.28 / 39.4 | 488 ±13.6 / 2.69 / 53.4 | 427 ±3.57 / 35.4 / 47.2 |
| state-small | 334 ±12.1 / 0.18 / 35.8 | 372 ±17.7 / 0.53 / 39.7 | 287 ±5.93 / 0.27 / 39.2 | 613 ±15.3 / 3.15 / 55.8 | 503 ±23.5 / 12.1 / 47.8 |
| flowchart-large | 513 ±15.3 / 48.4 / 63.8 | E | E | E | E |
| class-large | 441 ±11.4 / 41.5 / 55.0 | 859 ±10.4 / 338 / 82.7 | E | 3187 ±87.4 / 907 / 224 | E |
| state-large | 598 ±5.28 / 46.8 / 65.7 | 245 ±5.35 / 17.6 / 38.6 | E | E | E |
| sequence-large | 328 ±2.39 / 34.1 / 53.1 | 357 ±15.5 / 118 / 63.8 | E | 1558 ±155 / 301 / 128 | E |
| pie-large | 240 ±11.1 / 0.43 / 33.2 | 181 ±14.6 / 2.02 / 34.8 | 269 ±8.20 / 0.41 / 38.5 | 461 ±9.03 / 14.8 / 54.3 | 518 ±16.7 / 47.1 / 48.7 |

### .NET cold start, Native AOT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 24.1 ±0.24 / 0.07 / 11.8 | 28.9 ±0.92 / 0.53 / 14.9 | 34.6 ±2.62 / 0.21 / 13.9 | 78.1 ±2.04 / 3.31 / 30.8 | 41.5 ±1.13 / 12.4 / 20.5 |
| bench-flow-50 | 27.6 ±0.65 / 0.32 / 12.1 | 31.1 ±1.90 / 1.89 / 15.9 | 31.2 ±0.32 / 0.88 / 14.7 | 89.3 ±1.40 / 13.7 / 33.5 | 88.2 ±1.56 / 56.9 / 29.4 |
| bench-flow-200 | 29.7 ±0.96 / 1.07 / 12.7 | 39.6 ±0.79 / 10.3 / 19.9 | 34.8 ±1.64 / 3.68 / 17.5 | 145 ±1.73 / 57.8 / 59.9 | E |
| bench-sequence-20 | 27.2 ±0.25 / 0.19 / 11.5 | 27.3 ±0.55 / 0.82 / 13.7 | 33.4 ±0.52 / 0.27 / 13.7 | 76.9 ±0.97 / 3.64 / 28.9 | 54.8 ±2.75 / 23.6 / 26.8 |
| bench-class-20 | 24.0 ±0.40 / 0.16 / 11.9 | 28.3 ±0.51 / 1.02 / 15.3 | 33.3 ±0.99 / 0.37 / 14.1 | 82.5 ±4.82 / 4.99 / 30.7 | 76.1 ±2.84 / 43.6 / 26.8 |
| bench-pie-10 | 24.0 ±0.36 / 0.06 / 11.4 | 27.2 ±0.51 / 0.41 / 13.3 | 32.2 ±1.99 / 0.09 / 13.6 | 75.8 ±0.97 / 2.86 / 28.8 | 53.0 ±0.60 / 25.8 / 19.5 |
| class-medium | 24.0 ±0.24 / 0.09 / 12.0 | 32.0 ±0.86 / 0.49 / 15.0 | 30.0 ±0.35 / 0.13 / 13.9 | 74.8 ±1.79 / 2.44 / 29.4 | 43.9 ±3.69 / 13.7 / 21.8 |
| er-medium | 24.1 ±0.69 / 0.10 / 11.9 | 28.2 ±0.83 / 0.56 / 14.3 | 30.0 ±1.25 / 0.10 / 13.9 | 80.5 ±5.22 / 1.35 / 28.6 | 35.8 ±0.38 / 8.23 / 19.3 |
| flowchart-medium | 24.5 ±0.62 / 0.09 / 11.9 | 27.8 ±0.62 / 0.33 / 14.8 | 29.9 ±0.71 / 0.10 / 13.8 | 74.1 ±1.77 / 1.31 / 28.7 | 33.1 ±1.34 / 5.28 / 18.5 |
| gantt-medium | 25.4 ±0.45 / 0.06 / 12.5 | 26.8 ±0.85 / 0.20 / 13.2 | 29.9 ±1.36 / 0.09 / 13.9 | 71.1 ±1.10 / 0.62 / 26.8 | 39.8 ±2.55 / 11.0 / 21.0 |
| mindmap-medium | 24.6 ±0.72 / 0.07 / 12.4 | 26.8 ±0.37 / 0.20 / 13.3 | 30.3 ±1.65 / 0.07 / 13.6 | 78.0 ±3.14 / 4.36 / 30.6 | 34.5 ±1.30 / 6.13 / 19.7 |
| pie-medium | 24.7 ±0.51 / 0.03 / 12.0 | 27.0 ±0.92 / 0.13 / 13.1 | 33.5 ±1.88 / 0.08 / 13.7 | 71.9 ±2.92 / 1.01 / 26.9 | 46.5 ±0.89 / 20.0 / 18.1 |
| sequence-medium | 25.1 ±1.18 / 0.07 / 12.3 | 27.9 ±2.12 / 0.27 / 13.5 | 30.6 ±1.05 / 0.10 / 13.8 | 72.0 ±0.74 / 1.18 / 27.1 | 39.7 ±2.56 / 7.47 / 19.8 |
| state-small | 24.7 ±0.76 / 0.05 / 11.9 | 27.8 ±0.78 / 0.28 / 14.7 | 33.0 ±1.69 / 0.09 / 13.9 | 73.7 ±5.45 / 1.39 / 29.2 | 31.7 ±0.63 / 3.72 / 18.8 |
| flowchart-large | 54.2 ±3.03 / 24.1 / 34.8 | E | E | E | E |
| class-large | 44.3 ±0.49 / 17.5 / 25.8 | 631 ±10.7 / 566 / 59.9 | E | 1074 ±13.1 / 1005 / 185 | E |
| state-large | 52.0 ±0.65 / 23.1 / 34.1 | 35.5 ±0.57 / 8.05 / 15.1 | E | E | E |
| sequence-large | 37.1 ±0.49 / 10.8 / 22.0 | 99.5 ±7.54 / 64.2 / 40.2 | E | 445 ±19.7 / 364 / 80.9 | E |
| pie-large | 26.6 ±1.75 / 0.13 / 11.4 | 27.9 ±1.87 / 1.17 / 13.6 | 29.7 ±0.79 / 0.23 / 13.7 | 77.1 ±0.84 / 5.27 / 28.0 | 62.3 ±0.43 / 33.7 / 22.1 |

### Build modes: payload, start-up, render time, memory

Payload: brotli (q11) / gzip (-9) KiB of what ships: the published directory for JIT (framework-dependent, so the shared runtime is not counted) and Native AOT; the files the page fetched for the browser builds. Start-up: JIT/AOT, ms from process creation to the first SVG of Flow10; browser, ms from navigation to ready with a cold cache (median of 5). Render: warm ms per render, Flow10 / Flow200. Memory: JIT/AOT, peak working set MiB of the Flow10 cold process; browser, JS heap MiB after the renders (WebAssembly linear memory is not in it).

| Engine | Mode | Payload KiB br / gz | Start-up ms | Render ms Flow10 / Flow200 | Memory MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| diagramma | JIT | 1829 / 2288 | 318 | 0.28 / 3.60 | 34.7 |
| diagramma | Native AOT | 4824 / 6361 | 24.1 | 0.07 / 1.07 | 11.8 |
| diagramma | browser-wasm, interpreted | 3057 / 3743 | 172 | 5.55 / 12.8 | 10.5 |
| diagramma | NetWasm 0.18.1 | 2568 / 3552 | 136 | 0.40 / 2.90 | 3.04 |
| diagramma | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| mermaider | JIT | 528 / 667 | 365 | 1.06 / 30.7 | 40.1 |
| mermaider | Native AOT | 4175 / 5587 | 28.9 | 0.53 / 10.3 | 14.9 |
| mermaider | browser-wasm, interpreted | 2369 / 2895 | 145 | 17.9 / 119 | 13.7 |
| mermaider | NetWasm 0.18.1 | 1368 / 1996 | 170 | 4.50 / 40.9 | 4.46 |
| mermaider | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| meziantou | JIT | 3322 / 3837 | 286 | 0.59 / 8.72 | 39.0 |
| meziantou | Native AOT | 2789 / 3665 | 34.6 | 0.21 / 3.68 | 13.9 |
| meziantou | browser-wasm, interpreted | 3157 / 3647 | 141 | 8.56 / 38.2 | 9.00 |
| meziantou | NetWasm 0.18.1 | 1198 / 1672 | 133 | 1.00 / 6.40 | 2.83 |
| meziantou | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| chartforgex | JIT | 2865 / 3496 | 626 | 6.39 / 154 | 57.9 |
| chartforgex | Native AOT | 9122 / 12332 | 78.1 | 3.31 / 57.8 | 30.8 |
| chartforgex | browser-wasm, interpreted | 4245 / 5120 | 170 | 67.6 / 648 | 8.94 |
| chartforgex | NetWasm 0.18.1 | 4322 / 6410 | 431 | 11.5 / 106 | 3.92 |
| chartforgex | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| canvasnet | JIT | 5382 / 7984 | 535 | 43.5 / E | 49.5 |
| canvasnet | Native AOT | 6962 / 10318 | 41.5 | 12.4 / E | 20.5 |
| canvasnet | browser-wasm, interpreted | 6398 / 9174 | 203 | 181 / E | 7.72 |
| canvasnet | NetWasm 0.18.1 | 5273 / 8115 | 249 | 18.9 / E | 51.5 |
| canvasnet | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| Mermaid 13.0.0 | mermaid.min.js in Chrome | 724 / 921 | 89.0 | 0.37 / 1.79 |  |
| merman 0.14.0 | WASI module (Node host; no browser build) | 6162 / 8940 |  | see the JS table (merman-wasi) |  |

Browser-build renders per input (warm ms per render, inside the page):

| Build | bench-flow-10 | bench-flow-50 | bench-flow-200 | bench-sequence-20 | bench-class-20 | bench-pie-10 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13 (mermaid.min.js) | 0.37 | 0.64 | 1.79 | 0.37 | 0.33 | 0.12 |
| NetWasm 0.18.1 canvasnet | 18.9 | 69.3 | E | 35.2 | 50.2 | 28.6 |
| NetWasm 0.18.1 chartforgex | 11.5 | 31.8 | 106 | 9.20 | 11.9 | 7.80 |
| NetWasm 0.18.1 diagramma | 0.40 | 1.40 | 2.90 | 0.50 | 0.60 | 0.20 |
| NetWasm 0.18.1 mermaider | 4.50 | 12.0 | 40.9 | 3.90 | 4.10 | 1.30 |
| NetWasm 0.18.1 meziantou | 1.00 | 2.40 | 6.40 | 0.50 | 0.60 | 0.20 |
| wasm-interp-canvasnet | 181 | 699 | E | 367 | 555 | 320 |
| wasm-interp-chartforgex | 67.6 | 173 | 648 | 59.0 | 59.5 | 59.0 |
| wasm-interp-diagramma | 5.55 | 9.84 | 12.8 | 3.59 | 3.12 | 1.56 |
| wasm-interp-mermaider | 17.9 | 32.6 | 119 | 12.1 | 9.76 | 4.90 |
| wasm-interp-meziantou | 8.56 | 15.1 | 38.2 | 4.12 | 4.05 | 2.03 |

### In the browser, as the text changes

Median ms per call in one page, the engines taking turns (lowest in brackets). Same: the text of the call before. Typing: one label or name changed per call. New: every label or name changed. Mermaid 13 keeps the analysis of a text it has drawn, so only the last two say what a new text costs. The editor's row includes its JSON (parts and diagnostics) and the parsing of it.

| Input | Engine | Same | Typing | New |
|---|---|---|---|---|
| bench-flow-10 | mermaid13 | 0.23 (0.15) | 0.38 (0.24) | 0.37 (0.25) |
| bench-flow-10 | diagramma | 0.35 (0.23) | 0.35 (0.21) | 0.33 (0.22) |
| bench-flow-10 | editor | 0.43 (0.26) | 0.42 (0.26) | 0.40 (0.27) |
| bench-flow-50 | mermaid13 | 0.49 (0.35) | 0.81 (0.54) | 0.91 (0.62) |
| bench-flow-50 | diagramma | 0.66 (0.55) | 0.70 (0.58) | 0.64 (0.58) |
| bench-flow-50 | editor | 0.77 (0.69) | 0.75 (0.70) | 0.76 (0.70) |
| bench-flow-200 | mermaid13 | 1.25 (1.16) | 1.83 (1.76) | 2.18 (2.06) |
| bench-flow-200 | diagramma | 2.09 (2.01) | 2.12 (2.03) | 2.12 (2.03) |
| bench-flow-200 | editor | 2.53 (2.42) | 2.52 (2.43) | 2.55 (2.46) |
| bench-sequence-20 | mermaid13 | 0.34 (0.25) | 0.57 (0.43) | 0.61 (0.45) |
| bench-sequence-20 | diagramma | 0.40 (0.31) | 0.39 (0.32) | 0.36 (0.30) |
| bench-sequence-20 | editor | 0.48 (0.38) | 0.49 (0.38) | 0.47 (0.38) |
| bench-class-20 | mermaid13 | 0.29 (0.27) | 0.43 (0.39) | 0.50 (0.45) |
| bench-class-20 | diagramma | 0.38 (0.33) | 0.40 (0.33) | 0.37 (0.33) |
| bench-class-20 | editor | 0.45 (0.40) | 0.46 (0.40) | 0.44 (0.39) |
| bench-pie-10 | mermaid13 | 0.14 (0.08) | 0.17 (0.13) | 0.19 (0.14) |
| bench-pie-10 | diagramma | 0.22 (0.15) | 0.23 (0.16) | 0.21 (0.16) |
| bench-pie-10 | editor | 0.38 (0.28) | 0.38 (0.29) | 0.39 (0.28) |
| flowchart-large | mermaid13 | 32 (29) | 41 (39) | 73 (61) |
| flowchart-large | diagramma | 46 (44) | 46 (44) | 47 (45) |
| flowchart-large | editor | E: no drawing |  |  |
| class-large | mermaid13 | 33 (31) | 39 (37) | 56 (49) |
| class-large | diagramma | 34 (33) | 33 (33) | 34 (33) |
| class-large | editor | E: no drawing |  |  |
| sequence-large | mermaid13 | 20 (18) | 31 (28) | 47 (39) |
| sequence-large | diagramma | 24 (23) | 24 (23) | 24 (23) |
| sequence-large | editor | E: no drawing |  |  |

| Engine | Ready, ms from navigation | First drawing, ms |
|---|---|---|
| mermaid13 | 129 | 30 (bench-flow-10) |
| diagramma | 157 | 24 (bench-flow-10) |
| editor | 155 | 24 (bench-flow-10) |

### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)

Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.

| Input | Engine | Mean | Allocated | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | canvasnet | 38.70 ms | 10.36 MiB | 101×2780 | 36.0 KiB | 53.9% |
| bench-class-20 | chartforgex | 14.62 ms | 16.69 MiB | 167×1693 | 29.0 KiB | 31.6% |
| bench-class-20 | diagramma | 4.27 ms | 234.7 KiB | 93×2615 | 38.9 KiB | 57.8% |
| bench-flow-10 | canvasnet | 12.87 ms | 5.05 MiB | 137×1110 | 15.2 KiB | 46.9% |
| bench-flow-10 | chartforgex | 10.44 ms | 10.71 MiB | 197×1253 | 17.0 KiB | 41.5% |
| bench-flow-10 | diagramma | 1.68 ms | 73.0 KiB | 168×958 | 14.9 KiB | 51.0% |
| bench-flow-200 | canvasnet |  |  |  |  |  |
| bench-flow-200 | chartforgex | 200 ms | 200.28 MiB | 197×22533 | 343.7 KiB | 42.3% |
| bench-flow-200 | diagramma | 32.39 ms | 1.71 MiB | 168×18077 | 312.9 KiB | 49.6% |
| bench-flow-50 | canvasnet | 52.85 ms | 19.36 MiB | 137×5270 | 75.2 KiB | 48.4% |
| bench-flow-50 | chartforgex | 53.81 ms | 49.75 MiB | 197×5733 | 84.1 KiB | 42.1% |
| bench-flow-50 | diagramma | 8.15 ms | 437.2 KiB | 168×4562 | 74.9 KiB | 49.8% |
| bench-pie-10 | canvasnet | 23.14 ms | 5.91 MiB | 564×450 | 55.1 KiB | 46.5% |
| bench-pie-10 | chartforgex | 28.16 ms | 14.50 MiB | 820×460 | 36.4 KiB | 21.4% |
| bench-pie-10 | diagramma | 3.74 ms | 194.2 KiB | 564×450 | 45.6 KiB | 46.1% |
| bench-sequence-20 | canvasnet | 29.53 ms | 18.13 MiB | 450×1931 | 62.4 KiB | 9.3% |
| bench-sequence-20 | chartforgex | 80.91 ms | 88.97 MiB | 960×3204 | 97.9 KiB | 3.5% |
| bench-sequence-20 | diagramma | 7.00 ms | 397.9 KiB | 450×1904 | 75.9 KiB | 10.3% |

### Diagramma PNG cost split

Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.

| Input | Arrange | Rasterize | Scene to PNG | Encode (difference) | Encode share of source to PNG | Allocated arrange / scene to PNG | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 76.3 µs | 1.93 ms | 4.30 ms | 2.37 ms | 54% | 70.3 KiB / 164.4 KiB | 93×2615 | 38.9 KiB |
| bench-flow-10 | 30.7 µs | 842.4 µs | 1.43 ms | 592.2 µs | 40% | 29.4 KiB / 43.6 KiB | 168×958 | 14.9 KiB |
| bench-flow-200 | 601.9 µs | 14.73 ms | 28.81 ms | 14.08 ms | 48% | 411.8 KiB / 1.31 MiB | 168×18077 | 312.9 KiB |
| bench-flow-50 | 139.5 µs | 3.98 ms | 6.68 ms | 2.70 ms | 40% | 107.9 KiB / 329.3 KiB | 168×4562 | 74.9 KiB |
| bench-pie-10 | 15.2 µs | 2.08 ms | 4.55 ms | 2.47 ms | 54% | 23.1 KiB / 171.1 KiB | 564×450 | 45.6 KiB |
| bench-sequence-20 | 56.8 µs | 3.01 ms | 8.08 ms | 5.07 ms | 62% | 67.6 KiB / 330.3 KiB | 450×1904 | 75.9 KiB |

### PNG cold start (.NET probes, fresh process per run)

| Engine | Mode | Input | Process to first PNG ms | First PNG ms | Warm PNG ms | Allocated per PNG | Peak working set cold / warm | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | jit | bench-flow-10 | 331.2 | 256.5 | 5.38 | 73.0 KiB | 37.31 MiB / 38.77 MiB | 168×958 | 14.9 KiB |
| diagramma | jit | bench-flow-50 | 356.5 | 259.2 | 19.69 | 437.2 KiB | 40.94 MiB / 51.02 MiB | 168×4562 | 74.9 KiB |
| diagramma | jit | bench-flow-200 | 436.3 | 335.6 | 47.24 | 1.71 MiB | 53.35 MiB / 89.07 MiB | 168×18077 | 312.9 KiB |
| diagramma | jit | bench-sequence-20 | 298.4 | 194.4 | 19.93 | 397.9 KiB | 39.76 MiB / 54.59 MiB | 450×1904 | 75.9 KiB |
| diagramma | jit | bench-class-20 | 357.7 | 255.4 | 11.88 | 234.7 KiB | 38.18 MiB / 46.26 MiB | 93×2615 | 38.9 KiB |
| diagramma | jit | bench-pie-10 | 336.3 | 170.1 | 10.73 | 194.2 KiB | 36.96 MiB / 41.24 MiB | 564×450 | 45.6 KiB |
| chartforgex | jit | bench-flow-10 | 656.9 | 667.0 | 33.04 | 10.81 MiB | 64.27 MiB / 82.81 MiB | 197×1253 | 17.0 KiB |
| chartforgex | jit | bench-flow-50 | 754.5 | 645.5 | 102.38 | 50.22 MiB | 92.95 MiB / 170.89 MiB | 197×5733 | 84.1 KiB |
| chartforgex | jit | bench-flow-200 | 1123.9 | 1132.6 | 250.47 | 200.93 MiB | 203.33 MiB / 446.66 MiB | 197×22533 | 343.7 KiB |
| chartforgex | jit | bench-sequence-20 | 674.9 | 642.0 | 168.12 | 89.12 MiB | 132.99 MiB / 329.99 MiB | 960×3204 | 97.9 KiB |
| chartforgex | jit | bench-class-20 | 813.6 | 732.4 | 70.05 | 16.89 MiB | 64.89 MiB / 84.06 MiB | 167×1693 | 29.0 KiB |
| chartforgex | jit | bench-pie-10 | 727.5 | 574.6 | 72.04 | 14.53 MiB | 64.96 MiB / 89.79 MiB | 820×460 | 36.4 KiB |
| canvasnet | jit | bench-flow-10 | 564.0 | 451.8 | 55.66 | 5.14 MiB | 51.00 MiB / 66.50 MiB | 137×1110 | 15.2 KiB |
| canvasnet | jit | bench-flow-50 | 809.1 | 698.0 | 98.88 | 19.64 MiB | 62.91 MiB / 118.19 MiB | 137×5270 | 75.2 KiB |
| canvasnet | jit | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | jit | bench-sequence-20 | 498.7 | 405.4 | 74.19 | 18.28 MiB | 58.52 MiB / 82.08 MiB | 450×1931 | 62.4 KiB |
| canvasnet | jit | bench-class-20 | 765.1 | 666.6 | 61.22 | 10.54 MiB | 58.13 MiB / 69.95 MiB | 101×2780 | 36.0 KiB |
| canvasnet | jit | bench-pie-10 | 487.6 | 391.3 | 54.48 | 6.02 MiB | 48.57 MiB / 60.55 MiB | 564×450 | 55.1 KiB |
| diagramma | aot | bench-flow-10 | 26.9 | 3.1 | 1.99 | 73.0 KiB | 13.17 MiB / 14.62 MiB | 168×958 | 14.9 KiB |
| diagramma | aot | bench-flow-50 | 35.0 | 11.1 | 9.37 | 437.2 KiB | 16.20 MiB / 23.76 MiB | 168×4562 | 74.9 KiB |
| diagramma | aot | bench-flow-200 | 67.8 | 41.4 | 37.89 | 1.71 MiB | 26.55 MiB / 55.26 MiB | 168×18077 | 312.9 KiB |
| diagramma | aot | bench-sequence-20 | 44.0 | 15.7 | 13.30 | 397.9 KiB | 16.05 MiB / 22.88 MiB | 450×1904 | 75.9 KiB |
| diagramma | aot | bench-class-20 | 32.1 | 7.5 | 4.96 | 258.1 KiB | 13.75 MiB / 18.83 MiB | 93×2615 | 38.9 KiB |
| diagramma | aot | bench-pie-10 | 29.6 | 5.5 | 4.61 | 194.2 KiB | 13.33 MiB / 17.16 MiB | 564×450 | 45.6 KiB |
| chartforgex | aot | bench-flow-10 | 90.9 | 63.4 | 11.55 | 11.32 MiB | 37.29 MiB / 54.93 MiB | 197×1253 | 17.0 KiB |
| chartforgex | aot | bench-flow-50 | 134.1 | 101.2 | 56.10 | 52.27 MiB | 65.90 MiB / 124.11 MiB | 197×5733 | 84.1 KiB |
| chartforgex | aot | bench-flow-200 | 343.2 | 274.7 | 227.53 | 209.56 MiB | 151.86 MiB / 405.32 MiB | 197×22533 | 343.7 KiB |
| chartforgex | aot | bench-sequence-20 | 167.9 | 132.6 | 83.48 | 90.55 MiB | 100.20 MiB / 242.46 MiB | 960×3204 | 97.9 KiB |
| chartforgex | aot | bench-class-20 | 96.5 | 63.6 | 18.60 | 17.66 MiB | 38.52 MiB / 54.97 MiB | 167×1693 | 29.0 KiB |
| chartforgex | aot | bench-pie-10 | 99.3 | 92.4 | 25.75 | 14.95 MiB | 38.51 MiB / 61.88 MiB | 820×460 | 36.4 KiB |
| canvasnet | aot | bench-flow-10 | 43.9 | 18.1 | 14.91 | 5.08 MiB | 21.56 MiB / 31.03 MiB | 137×1110 | 15.2 KiB |
| canvasnet | aot | bench-flow-50 | 97.8 | 72.0 | 63.13 | 19.59 MiB | 32.88 MiB / 64.07 MiB | 137×5270 | 75.2 KiB |
| canvasnet | aot | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | aot | bench-sequence-20 | 62.6 | 37.4 | 35.52 | 18.24 MiB | 30.81 MiB / 47.16 MiB | 450×1931 | 62.4 KiB |
| canvasnet | aot | bench-class-20 | 79.1 | 53.3 | 46.71 | 10.51 MiB | 28.39 MiB / 36.08 MiB | 101×2780 | 36.0 KiB |
| canvasnet | aot | bench-pie-10 | 57.4 | 41.4 | 29.32 | 5.96 MiB | 21.43 MiB / 29.36 MiB | 564×450 | 55.1 KiB |

### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)

Memory is the resident size of the browser and its child processes after the renders, not a peak.

| Engine | Input | First PNG ms | Warm PNG ms | Browser memory | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-10 | 85 | 58.3 | 290.60 MiB | 168×956 | 11.0 KiB | 50.5% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-50 | 77 | 67.5 | 346.96 MiB | 168×4556 | 53.4 KiB | 49.2% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-200 | 148 | 148.7 | 507.66 MiB | 168×18056 | 217.2 KiB | 48.9% |
| mermaid13-chrome 13.0.0, element screenshot | bench-sequence-20 | 81 | 66.7 | 507.96 MiB | 450×1895 | 47.2 KiB | 10.0% |
| mermaid13-chrome 13.0.0, element screenshot | bench-class-20 | 67 | 66.0 | 561.36 MiB | 93×2612 | 24.2 KiB | 57.4% |
| mermaid13-chrome 13.0.0, element screenshot | bench-pie-10 | 58 | 61.6 | 559.73 MiB | 564×450 | 42.4 KiB | 46.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-10 | 1271 | 655.7 | 179.54 MiB | 168×911 | 14.8 KiB | 14.8% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-50 | 963 | 959.6 | 180.82 MiB | 168×4311 | 73.8 KiB | 14.9% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-200 | 1894 | 1732.1 | 182.58 MiB | 168×17061 | 304.8 KiB | 15.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-sequence-20 | 376 | 386.6 | 185.36 MiB | 450×1977 | 91.6 KiB | 10.7% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-class-20 | 785 | 794.5 | 184.14 MiB | 94×2517 | 29.9 KiB | 53.3% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-pie-10 | 439 | 423.4 | 187.07 MiB | 562×450 | 49.2 KiB | 45.6% |

### PNG from native CLIs (one process per PNG)

| Engine | Input | Process ms | Peak working set | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| mmdr 0.3.1 | bench-flow-10 | 176.6 | 10.79 MiB | 145×1035 | 15.9 KiB | 47.9% |
| mmdr 0.3.1 | bench-flow-50 | 243.5 | 15.52 MiB | 147×4653 | 75.3 KiB | 51.0% |
| mmdr 0.3.1 | bench-flow-200 | 469.0 | 31.92 MiB | 156×15678 | 300.5 KiB | 50.5% |
| mmdr 0.3.1 | bench-sequence-20 | 119.5 | 15.71 MiB | 450×2013 | 63.6 KiB | 9.4% |
| mmdr 0.3.1 | bench-class-20 | 88.5 | 11.60 MiB | 109×3132 | 36.4 KiB | 52.6% |
| mmdr 0.3.1 | bench-pie-10 | 87.7 | 9.25 MiB | 442×360 | 30.2 KiB | 49.8% |
| merman 0.14.0 | bench-flow-10 | 50.0 | 19.10 MiB | 196×1031 | 14.8 KiB | 50.6% |
| merman 0.14.0 | bench-flow-50 | 101.8 | 21.24 MiB | 165×4096 | 63.9 KiB | 49.5% |
| merman 0.14.0 | bench-flow-200 | 188.4 | 21.96 MiB | 42×4096 | 48.8 KiB | 54.4% |
| merman 0.14.0 | bench-sequence-20 | 115.1 | 21.77 MiB | 450×2011 | 63.1 KiB | 9.0% |
| merman 0.14.0 | bench-class-20 | 105.5 | 20.91 MiB | 96×2627 | 43.8 KiB | 52.8% |
| merman 0.14.0 | bench-pie-10 | 61.4 | 17.00 MiB | 562×450 | 39.9 KiB | 46.7% |
| go-mermaid 0.4.3 | bench-flow-10 | 24.0 | 13.54 MiB | 124×994 | 13.8 KiB | 35.8% |
| go-mermaid 0.4.3 | bench-flow-50 | 48.3 | 20.77 MiB | 124×4674 | 70.4 KiB | 37.6% |
| go-mermaid 0.4.3 | bench-flow-200 | 124.6 | 44.38 MiB | 132×18474 | 302.2 KiB | 37.1% |
| go-mermaid 0.4.3 | bench-sequence-20 | 42.3 | 21.16 MiB | 336×1924 | 79.3 KiB | 10.0% |
| go-mermaid 0.4.3 | bench-class-20 | 28.5 | 16.03 MiB | 108×2345 | 33.6 KiB | 35.1% |
| go-mermaid 0.4.3 | bench-pie-10 | 27.2 | 13.19 MiB | 492×303 | 32.1 KiB | 35.5% |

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
