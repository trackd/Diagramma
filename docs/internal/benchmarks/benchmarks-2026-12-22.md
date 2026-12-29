# Benchmarks, 2026-12-22: Diagramma against Mermaid 13 and other renderers

The tool is in `tools/benchmarks` (recipe: `tools/benchmarks/README.md`). Raw results stay in
`tools/benchmarks/.cache/results` and are not committed. This page holds the summary tables that `report.mjs` wrote.

## Which code was timed

- **Diagramma rows** (`diagramma`): `130fddc5` on `lane/hot-paths-7` (hot-paths-3 to 7 on feat `47f6abc2`), timed
  2026-12-23 05:54–06:07 in the same harness, with the other worktrees paused (load 9–13%). The competitors ran in the
  same two runs; their means stay as first published here (the new runs match them within the error, for example
  Mermaider `state-large` 5.55 ±0.27 ms, 1,082 KiB). Earlier Diagramma rows were from `192af70f` (hot-paths-3).
- **`diagramma-before`**: commit `6e364195` (tooling on `926a1e9a`, which merges feat `c821b378`), before hot-paths-3.
  This was timed in the main sequence with every competitor, 2026-12-22 22:44–23:52.
- **Competitor rows**: the same main sequence. Their code does not change with the Diagramma merge.

## Environment

| | |
| --- | --- |
| CPU | AMD Ryzen 7 3700X, 8 cores / 16 threads |
| RAM | 32 GB |
| OS | Windows 11 Pro 10.0.26300 |
| .NET | SDK 10.0.405, Release builds, `InvariantGlobalization` |
| Node | v26.13.0 |
| Browser | Chrome headless shell 158.0.8127.88 (Puppeteer 25.19.0) |
| Power | the default plan; nothing pinned to cores |

**Machine load.** The owner paused the other lanes for the run. Total CPU was sampled at stage boundaries:

| Time | Stage | CPU % |
| --- | --- | ---: |
| 22:44 | start | 20 |
| 22:51 | BenchmarkDotNet done | 15 |
| 22:55 | per-type BDN done | 14 |
| 23:36 | JS, native and probe runs done | 5 |
| 23:52 | browser and wasm done | 3 |
| 23:58 | Diagramma re-time start | 42 |
| 00:03 | Diagramma BDN done | 3 |
| 00:10 | re-time end | 18 |

These are single samples. The 42 % reading came right after the Diagramma rebuild, and the BenchmarkDotNet stage after it
sampled 3 %.

## Versions

| Engine | Version | Kind | Licence |
| --- | --- | --- | --- |
| Diagramma | `192af70f` (and `6e364195` as "before") | .NET, native | project |
| Mermaid | 13.0.0 (npm), in Node (`mermaid13-node`) and in headless Chrome (`mermaid13-chrome`) | reference | MIT |
| @mermaid-js/mermaid-cli | 12.2.0, which bundles **Mermaid 12.4.1** | wrapper (Puppeteer) | MIT |
| Mermaider | 0.20.2 (NuGet) | .NET | MIT |
| ChartForgeX.Mermaid | 5.5.0 (NuGet) | .NET | MIT |
| Meziantou.Framework.Mermaid | 1.0.18 (NuGet) | .NET | MIT |
| DemaConsulting.CanvasNet.Mermaid | 0.3.0 (NuGet), raster only | .NET | MIT |
| merman | 0.13.1, CLI and the WASI ABI 1 module | Rust | MIT/Apache-2.0 |
| mmdr (mermaid-rs-renderer) | 0.3.1 | Rust | not checked |
| go-mermaid | 0.3.0 | Go | not checked |
| pele | 1.13.0 (npm) | JS | MIT |
| beautiful-mermaid | 1.1.3 (npm) | JS | MIT |
| BenchmarkDotNet | 0.15.8 | harness | MIT |
| NetWasm SDK | 0.17.1 (local feed) | wasm toolchain | licence file in the package |

**Excluded.** Naiad 2.4.1 is left out because its build requires a SponsorCheck licence, sponsor or exemption
declaration (SC021). The owner asked for it to be left out.

## Method

- **Corpus** (`corpus.mjs`) has 236 support sources: 152 comparison fixtures from `tests/Diagramma.Tests`, 36 feature
  probes (31 valid and 5 invalid), and 48 independent examples from the Mermaider README (0.20.2) and ChartForgeX's
  `docs/mermaid.md` (v5.5.0). The 92 perf inputs are the six classic bench inputs (`bench-*`), plus per type the
  shortest fixture (`-small`), the median fixture (`-medium`) and a `tools/profiling` generator source (`-large`).
- **Support.** An engine renders a source when it returns, without error, an SVG that parses as XML with an `<svg>`
  root (CanvasNet: a non-empty raster), within 30 s for .NET or 60 s for JS and native. "Unsupported" means the engine
  says so itself. "Wrong type" can only be detected for engines that report the diagram type they drew (ChartForgeX,
  Meziantou, CanvasNet). **Fidelity is not judged**: a box with the right XML root counts as rendered.
- **.NET warm throughput.** BenchmarkDotNet, JIT, MemoryDiagnoser.
  - The six `bench-*` inputs ran for all five engines with at most 20 iterations.
  - The per-type inputs ran for the three fastest engines with 7 iterations, 2 warm-up iterations and 1 launch, so
    those confidence intervals are wider.
  - Error bars are BenchmarkDotNet's 99.9 % confidence-interval half-widths.
- **.NET cold start.** Each run starts a fresh probe process: 7 runs, after 1 discarded launch. The figure is the time
  from process creation to the first SVG, with the median and a 95 % t-interval. Warm time is the median of 20 renders
  in the same process. Peak working set comes from `GetProcessMemoryInfo` on the exited process.
- **JavaScript.** `performance.now()` inside the runtime; in Chrome the loop runs inside the page. n is adaptive (3–30,
  about 2 s per batch), and the figure is the median of 5 batch means with a 95 % CI. Allocation comes from V8 heap
  sampling at a 4 KiB interval. Each engine runs in its own Node process, so an out-of-memory crash stays contained.
- **Native CLIs** are timed per process, from creation to exit, over 7 runs, so process start-up is included.
  go-mermaid's marginal cost comes from 10 inputs in one process. mmdr's self-timed figure is its own `--timing` total.
  merman's batch marginal was dropped: it came out larger than one process per render, so it does not measure what
  its name says.
- **Browser builds** are served locally with `no-store`, using a fresh browser context for each start-up run (5 runs).
  - Payload counts only the files the page actually fetched, compressed with brotli q11 and gzip -9; `.pdb`, `.xml`
    and precompressed copies are left out.
  - Start-up is the time from navigation until the page reports ready.
  - Render is the in-page median.

## Results in short

- **Support.** Diagramma renders exactly what Mermaid 13 renders on this corpus: 229 of 236, rejecting all 5 invalid
  probes. Two independent ChartForgeX examples (`chartforgex-doc-06`, `-doc-08`) fail in all three, because they use
  syntax that Mermaid 13 rejects. Among the others:
  - merman covers the most types (202/236). It falls behind on the `json` and `yaml` fixtures and hits a resource cap on
    large inputs.
  - Among the .NET libraries, ChartForgeX renders 167, Meziantou 155, Mermaider 138 and CanvasNet 82 (CanvasNet is
    raster only).
  - mermaid-cli 12.2.0 renders 175, because it ships Mermaid 12.4.1.
- **Warm .NET speed.** At `192af70f`, Diagramma is the fastest .NET renderer on 11 of the 19 inputs and ties on 2
  (`er-medium`, `xychart-medium`):
  - It is 3–7× faster than Mermaider and 2–3× faster than Meziantou on flowchart, class and large inputs.
  - Meziantou is faster on `bench-pie-10`, `pie-medium`, `sequence-medium`, `gantt-medium` and `mindmap-medium`.
  - Mermaider is about 10× faster on `state-large` (5.7 ms against 54 ms). Fidelity is not judged.
  - ChartForgeX and CanvasNet are 1–2 orders of magnitude slower.
- **hot-paths-3 to 7.** At `130fddc5` Diagramma is the fastest .NET renderer on 14 of the 19 inputs, judged against
  the competitors' means from the same runs; Meziantou is faster on `bench-pie-10`, `pie-medium`, `sequence-medium` and
  `er-medium` (within the error there), and Mermaider on `state-large` (5.55 against 19.8 ms, down from 54 ms,
  about 3.6×). Against `192af70f`: `bench-flow-200` 0.93 → 0.85 ms, `class-large` 24.7 → 16.2 ms, `flowchart-large`
  30.4 → 22.8 ms, `sequence-large` 9.43 → 7.49 ms. Allocation fell with hot-paths-4 to 6 (`state-large` 75,603 →
  24,056 KiB, `class-large` 34,986 → 18,434 KiB); hot-paths-7 keeps LINQ out of layout and drawing, so each render
  allocates the same however warm the JIT is. Output is byte-identical except where hot-paths-4 wrote the drop shadow
  as Mermaid 13's filter.
- **hot-paths-3.** It made Diagramma 1.05–2.4× faster in BenchmarkDotNet (mostly 1.4–2×): for example `bench-flow-200`
  went from 1.80 to 0.93 ms and `state-large` from 125 to 54 ms. Managed allocation is unchanged.
- **hot-paths-4.** `state-large` after the drop-shadow filter (SVG output changes as Mermaid 13's), the arc cache
  and pooled SVG chunks, BenchmarkDotNet in process (15 iterations, 3 warm-ups), lane base `ca153935` and head
  interleaved twice, load 17–44%: Diagramma 54.8–69.9 → 32.3–33.0 ms, 73.84 → 48.65 MB; Mermaider 6.0–6.7 ms,
  1.06 MB. The gap is about 5×, down from 10×. The SVG is 2.81 MB instead of 7.95 MB.
- **state-model.** Lane `state-model` (on main `ed0f2d6d`), BenchmarkDotNet in process (7 iterations, 2 warm-ups),
  Diagramma and Mermaider in the same run, load 23–31%, 10.4 GB free. Inputs: `state-small` and `state-large` as above,
  `state-medium` (a 22-line editor workflow with a composite, a choice and a note), `state-chain-200` (200 labelled
  transitions) and the `tools/profiling` caps (`gen/state/tall`, `edges`, `deep`, `random`). Output is byte-identical
  (350 SVG, PNG and cell hashes). The lane sizes the state lists and the scene's command, point, label and part
  buffers from the counts, keeps a node's and a box's rarely set members in a side object, ranks a level from a
  rented index and one flat adjacency array, reserves the layout's edges, answers `HasConfiguration` without a scan,
  and grows the SVG chunks geometrically. Allocation per render, before → after (KiB), and time after against
  Mermaider:

  | Input | Diagramma before | after | Mermaider | Diagramma ms | Mermaider ms |
  | --- | ---: | ---: | ---: | ---: | ---: |
  | state-small | 23.8 | 22.3 | 166 | 0.027–0.030 | 0.37–0.40 |
  | state-medium | 185 | 140 | 1,619 | 0.29–0.34 | 9.3–12.9 |
  | state-chain-200 | 1,821 | 1,412 | 7,126 | 2.5–2.6 | 15.7–17.0 |
  | state-gen-deep | 433 | 340 | 6,951 | 0.46–0.61 | 10.9–12.5 |
  | state-gen-tall (1,000) | 4,450 | 3,490 | 25,306 | 4.9–6.0 | 171–192 |
  | state-gen-edges (2,000 / 5,000) | 13,278 | 10,090 | E | 33–36 | E |
  | state-gen-random (10,000 / 5,000) | 40,008 | 30,624 | E | 184–205 | E |
  | state-large (8,515 states) | 19,132 | 16,325 | 1,082 | 19.4–23.0 | 6.9–7.9 |

  Diagramma is now faster and allocates less than Mermaider on every state input but `state-large`, and Mermaider
  fails the edge caps. `state-large` (8,515 states, no transitions) is not like for like: Mermaider's SVG for it is
  2,035 characters, with none of the states drawn, while Diagramma's is 2.8 M characters (5.6 MB as a .NET string,
  more than Mermaider's whole render). Before this lane it was 24.2 ms and 19.1 MB. What remains there is the
  output string, the scene's 34,060 commands (2.4 MB; their layout is shared with the arc lane), the parse
  (about 4 ms for 8,515 lines) and the per-state node, box, text and part objects.
- **state-model-2.** Lane `state-model-2` (main `13505856` merged), same harness and inputs. Before: main `31181811`,
  load 48–53%, 10.0–10.5 GB free. After: lane head, load 18% rising to 100% by the end (another lane's build),
  8.6 GB free, so the late times read high; Mermaider ran in the same process. Output is byte-identical (SVG, PNG and
  cells, 608 sources, both themes). `PixelCommand` is 44 bytes instead of 72, `GraphLayout.Edge` 112 instead of 144
  (rare members in a side object), edge clipping reads a rounded box's outline into a stack buffer, and the
  orthogonal router's `TrackScratch.Lay` takes its bounds once and scans clashes eight at a time. Allocation per
  render (KiB) and time:

  | Input | KiB before | after | Mermaider | ms before | after | Mermaider |
  | --- | ---: | ---: | ---: | ---: | ---: | ---: |
  | state-small | 22.3 | 20.5 | 166 | 0.033 | 0.027 | 0.22 |
  | state-medium | 96.5 | 90.7 | 957 | 0.20 | 0.17 | 1.75 |
  | state-features | 108.7 | 100.5 | 797 | 0.16 | 0.20 | 1.31 |
  | state-chain-200 | 1,416 | 1,296 | 7,142 | 2.3 | 2.8 | 17.1 |
  | state-gen-deep | 340 | 323 | 6,976 | 0.49 | 0.62 | 7.5 |
  | state-gen-tall (1,000) | 3,491 | 2,998 | 25,305 | 5.9 | 6.2 | 119 |
  | state-gen-edges (2,000 / 5,000) | 10,095 | 8,988 | E | 39 | 39 | E |
  | state-gen-random (10,000 / 5,000) | 30,629 | 27,252 | E | 250 | 123 | E |
  | state-large (8,515 states) | 16,331 | 15,466 | 1,082 | 22.1 | 22.2 | 8.6 |

  Allocation is lower on every input. The small inputs' times are within the run's noise (an earlier run at load
  38–53% had `state-chain-200` at 2.1 ms and `state-gen-tall` at 4.8 ms); `state-gen-random` halves, as the router's
  track assignment was half of it. Other types, main `13505856` against the lane, interleaved twice (KiB; ms of the
  quieter round): `architecture-large` 16,995 → 13,410 (14.6 → 10.4), `class-large` 15,590 → 14,193 (19.1 → 17.0),
  `flowchart-large` 32,091 → 28,503 (27.8 → 23.2), `er-large` 9,708 → 9,056 (10.0 → 10.1), `swimlane-large`
  4,735 → 4,239 (6.4 → 6.1), `bench-flow-200` 1,018 → 906 (1.08 → 0.84).
- **Against Mermaid 13.**
  - Warm, Diagramma (.NET JIT) beats Mermaid 13 in Chrome on every bench input (`bench-flow-200`: 0.93 ms against
    1.95 ms) and on `flowchart-large`, `class-large` and `sequence-large`.
  - It is slower on `state-large`: 54 ms against 34.5 ms.
  - The two figures come from different harnesses (BenchmarkDotNet against an in-page loop), so read them as ratios,
    not as exact numbers.
- **Cold start and memory.**
  - Native AOT Diagramma reaches its first SVG in about 41 ms with a 13 MiB peak working set.
  - JIT takes about 350 ms and 41 MiB.
  - On Native AOT, Diagramma has the lowest time to first SVG and working set on almost every input. On JIT, Meziantou
    reaches the first SVG 50–80 ms sooner on most inputs, and Mermaider does on pie, gantt, mindmap, ER and sequence.
  - The jit-first-svg lane (2026-12-23, its own table below) takes 35–115 ms off the JIT first SVG, which closes most
    of that gap to Meziantou.
- **Browser builds.**
  - NetWasm 0.17.1 Diagramma: 2303 KiB brotli, 205 ms cold start, and 0.50 / 4.10 ms per render (Flow10 / Flow200).
  - The interpreted `browser-wasm` build is 2728 KiB, 236 ms, and 5.47 / 17.8 ms.
  - Mermaid 13 (`mermaid.min.js`) is 724 KiB, 100 ms, and 0.40 / 1.91 ms.
  - merman's WASI module is 6110 KiB.
  - `browser-wasm` AOT was **skipped**, because it needs the wasm-tools workload, which is a machine-wide install
    behind elevation.

## Caveats

- Fidelity is not judged. A faster engine that draws less (fewer labels, no routing, no text measurement) looks better
  than it is. Compare with the per-type support table and the `tools/mermaid-comparison` fidelity work.
- The JS-side and native support rows come from a run before the Diagramma merges. The corpus was regenerated before
  the timed run and still has 236 sources. The .NET support rows were rerun at `192af70f`, with the same Diagramma
  count (229).
- The per-type BenchmarkDotNet rows use 7 iterations; their 99.9 % intervals are wide on sub-0.1 ms inputs.
- mermaid-cli is timed end to end per call, because it opens a page for each render. It hung in Chrome on
  `flowchart-large`; that process was stopped after the 120 s timeout had passed, so its large inputs show as errors.
- merman (WASI and CLI) stops at its `native_font_measurements` cap (16,384) on the large flowchart, class, state and
  sequence inputs. Meziantou rejects graphs over 2,000 nodes. CanvasNet refuses rasters over 8,192 px a side, as on
  `bench-flow-200`.
- Browser memory is the JS heap only; WebAssembly linear memory is not in it. JIT payload is framework-dependent, so
  the shared runtime is not counted.
- The JIT payload, the cold-start numbers and the browser numbers include each engine's own dependencies (for example,
  SkiaSharp for CanvasNet).
- Only CanvasNet produced trim and AOT warnings (IL2104 and IL3053). All five .NET engines published as Native AOT and
  built for interpreted `browser-wasm` and NetWasm.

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
| merman | 124/152 | 31/31 | 5/5 | 47/48 | 18 | 0 | 11 |
| merman-wasi | 122/152 | 29/31 | 5/5 | 47/48 | 21 | 0 | 12 |
| mmdr | 95/152 | 31/31 | 1/5 | 47/48 | 58 | 0 | 0 |
| go-mermaid | 54/152 | 30/31 | 3/5 | 36/48 | 10 | 0 | 101 |
| pele | 98/152 | 31/31 | 5/5 | 46/48 | 2 | 0 | 54 |
| beautiful-mermaid | 15/152 | 22/31 | 2/5 | 13/48 | 181 | 0 | 0 |

### Support per diagram type (valid sources that render / valid sources of that type)

| Type | n | M13 Node | M13 Chrome | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet | merman | merman WASI | mmdr | go-mermaid | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| agentflow | 21 | **21** | **21** | **21** | 20 | – | 11 | – | – | 20 | 19 | 19 | – | **21** | – |
| architecture | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | **3** | **3** | **3** | – | **3** | – |
| block | 4 | **4** | **4** | **4** | **4** | **4** | **4** | **4** | – | **4** | **4** | **4** | **4** | **4** | – |
| c4 | 5 | **5** | **5** | **5** | 4 | 4 | **5** | **5** | – | 4 | 4 | **5** | **5** | 4 | – |
| class | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | 6 | **7** | 6 |
| cynefin | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | **1** | **1** | **1** | – | **1** | – |
| er | 5 | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** |
| eventmodeling | 4 | **4** | **4** | **4** | **4** | – | 3 | **4** | – | **4** | **4** | – | – | **4** | – |
| flowchart | 28 | **28** | **28** | **28** | **28** | 24 | **28** | **28** | **28** | **28** | 26 | **28** | 26 | **28** | 23 |
| gantt | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | 3 | **6** | – |
| git | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – |
| info | 1 | **1** | **1** | **1** | **1** | – | – | – | – | **1** | **1** | – | – | **1** | – |
| ishikawa | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | **1** | **1** | **1** | – | **1** | – |
| journey | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | **3** | **3** | **3** | **3** | **3** | – |
| json | 25 | **25** | **25** | **25** | – | – | – | – | – | 10 | 10 | 1 | – | – | – |
| kanban | 5 | 4 | 4 | 4 | 4 | 4 | 4 | **5** | – | **5** | **5** | **5** | **5** | 4 | – |
| mindmap | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | **6** | – |
| packet | 5 | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | **5** | 2 | **5** | – |
| pie | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | **7** | – |
| quadrant | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | **3** | **3** | **3** | **3** | **3** | – |
| radar | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | **3** | **3** | **3** | **3** | **3** | – |
| railroad | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | **1** | **1** | **1** | – | **1** | – |
| requirement | 2 | **2** | **2** | **2** | **2** | **2** | **2** | **2** | – | **2** | **2** | **2** | **2** | **2** | – |
| sankey | 6 | 5 | 5 | 5 | 5 | **6** | **6** | **6** | – | 5 | 5 | **6** | **6** | **6** | – |
| sequence | 11 | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | **11** | 10 | **11** | 7 |
| state | 4 | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** | **4** |
| swimlane | 2 | **2** | **2** | **2** | **2** | – | **2** | **2** | – | **2** | **2** | **2** | – | **2** | – |
| timeline | 7 | **7** | **7** | **7** | **7** | **7** | **7** | **7** | – | **7** | **7** | **7** | **7** | **7** | – |
| treemap | 6 | **6** | **6** | **6** | **6** | **6** | **6** | **6** | – | **6** | **6** | **6** | – | **6** | – |
| treeview | 2 | **2** | **2** | **2** | **2** | **2** | **2** | **2** | – | **2** | **2** | **2** | – | **2** | – |
| usecase | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | **1** | **1** | **1** | – | **1** | – |
| venn | 3 | **3** | **3** | **3** | **3** | **3** | **3** | **3** | – | **3** | **3** | **3** | – | **3** | – |
| wardley | 1 | **1** | **1** | **1** | **1** | – | **1** | **1** | – | **1** | **1** | **1** | – | **1** | – |
| xychart | 10 | **10** | **10** | **10** | **10** | **10** | **10** | **10** | – | **10** | **10** | **10** | **10** | **10** | 5 |
| yaml | 27 | **27** | **27** | **27** | – | – | – | – | – | 16 | 15 | – | – | – | – |
| zenuml | 2 | **2** | **2** | **2** | **2** | – | **2** | – | – | **2** | **2** | **2** | – | – | – |

### Feature probes

R renders, E errors, W wrong type, U unsupported. For the invalid probes, R means the engine accepted invalid source.

| Probe | M13 Node | M13 Chrome | diagramma | mmdc (M12) | mermaider | chartforgex | meziantou | canvasnet | merman | merman WASI | mmdr | go-mermaid | pele | beautiful |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| flow-basic | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-subgraph | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-shapes-v11 | R | R | R | R | E | R | R | R | R | R | R | R | R | R |
| flow-markdown | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-classdef | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-style-linkstyle | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| flow-click | R | R | R | R | E | R | R | R | R | R | R | R | R | R |
| flow-edge-ids | R | R | R | R | E | R | R | R | R | R | R | E | R | R |
| flow-elk | R | R | R | R | R | R | R | R | R | U | R | R | R | E |
| sequence-loop | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| sequence-activation-notes | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| sequence-autonumber-box | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| class-members | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| class-generics-annotations | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| state-composite | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| state-fork-choice | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| er | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| pie | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| gantt | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| mindmap | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| timeline | R | R | R | R | R | R | R | U | R | R | R | R | R | E |
| xychart | R | R | R | R | R | R | R | U | R | R | R | R | R | R |
| block | R | R | R | R | R | R | R | U | R | R | R | R | R | E |
| packet | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| accessibility | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| frontmatter-title | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| frontmatter-theme | R | R | R | R | R | R | R | R | R | R | R | R | R | E |
| init-directive | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| comments | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| unicode-labels | R | R | R | R | R | R | R | R | R | E | R | R | R | R |
| entity-codes | R | R | R | R | R | R | R | R | R | R | R | R | R | R |
| invalid-unclosed (invalid) | E | E | E | E | E | U | E | E | E | E | R | E | E | R |
| invalid-header (invalid) | U | U | E | U | U | U | U | U | E | E | E | U | U | E |
| invalid-sequence (invalid) | E | E | E | E | E | R | E | E | E | E | R | R | E | R |
| invalid-pie (invalid) | E | E | E | E | E | E | E | E | E | E | R | E | E | E |
| invalid-class (invalid) | E | E | E | E | E | E | E | E | E | E | R | R | E | R |

### .NET warm throughput (BenchmarkDotNet, JIT, MemoryDiagnoser)

Mean ms per render ± the 99.9% confidence-interval half-width. – means the engine rejects or cannot render that input, or it was not run (the per-type set ran only for the three fastest engines).

| Input | diagramma | diagramma-before | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 0.09 ±0.00 | 0.19 ±0.01 | 0.63 ±0.18 | 0.24 ±0.00 | 61.3 ±7.19 | 27.8 ±0.98 |
| bench-flow-10 | 0.04 ±0.01 | 0.07 ±0.00 | 0.28 ±0.01 | 0.13 ±0.01 | 3.16 ±0.55 | 8.67 ±0.07 |
| bench-flow-200 | 0.85 ±0.01 | 1.80 ±0.20 | 6.33 ±0.24 | 2.98 ±0.07 | 193 ±25.9 | – |
| bench-flow-50 | 0.21 ±0.02 | 0.35 ±0.01 | 1.17 ±0.02 | 0.57 ±0.01 | 17.2 ±1.55 | 49.3 ±4.29 |
| bench-pie-10 | 0.04 ±0.00 | 0.09 ±0.00 | 0.23 ±0.00 | 0.03 ±0.00 | 2.43 ±0.42 | 17.8 ±0.70 |
| bench-sequence-20 | 0.08 ±0.01 | 0.14 ±0.01 | 0.45 ±0.01 | 0.13 ±0.01 | 2.38 ±0.20 | 16.8 ±0.86 |
| class-large | 16.2 ±2.33 | 35.0 ±0.54 | 300 ±18.9 | – | – | – |
| class-medium | 0.07 ±0.06 | 0.18 ±0.09 | 0.80 ±0.42 | 0.09 ±0.05 | – | – |
| er-medium | 0.08 ±0.08 | 0.09 ±0.03 | 0.56 ±0.36 | 0.07 ±0.04 | – | – |
| flowchart-large | 22.8 ±1.40 | 47.4 ±7.37 | – | – | – | – |
| flowchart-medium | 0.03 ±0.02 | 0.09 ±0.06 | 0.43 ±0.21 | 0.05 ±0.00 | – | – |
| gantt-medium | 0.03 ±0.01 | 0.10 ±0.05 | 0.16 ±0.09 | 0.07 ±0.05 | – | – |
| mindmap-medium | 0.02 ±0.00 | 0.08 ±0.05 | 0.22 ±0.07 | 0.03 ±0.00 | – | – |
| pie-medium | 0.05 ±0.00 | 0.22 ±0.01 | 0.10 ±0.06 | 0.02 ±0.00 | – | – |
| sequence-large | 7.49 ±0.52 | 14.9 ±1.46 | 54.0 ±18.0 | – | – | – |
| sequence-medium | 0.07 ±0.03 | 0.21 ±0.09 | 0.26 ±0.10 | 0.04 ±0.00 | – | – |
| state-large | 19.8 ±1.39 | 125 ±23.9 | 5.67 ±0.63 | – | – | – |
| state-small | 0.03 ±0.01 | 0.09 ±0.09 | 0.37 ±0.21 | 0.05 ±0.00 | – | – |
| xychart-medium | 0.03 ±0.02 | 0.09 ±0.07 | 0.11 ±0.08 | 0.05 ±0.00 | – | – |

Managed allocation, KiB per render:

| Input | diagramma | diagramma-before | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 145 | 236 | 594 | 650 | 40824 | 9124 |
| bench-flow-10 | 56.6 | 83.0 | 332 | 353 | 3320 | 4428 |
| bench-flow-200 | 1110 | 1525 | 5501 | 6428 | 260400 | – |
| bench-flow-50 | 282 | 387 | 1282 | 1637 | 25468 | 16199 |
| bench-pie-10 | 68.8 | 108 | 231 | 65.5 | 3029 | 4602 |
| bench-sequence-20 | 131 | 180 | 420 | 226 | 3454 | 14680 |
| class-large | 18434 | 34984 | 83026 | – | – | – |
| class-medium | 51.8 | 73.1 | 258 | 148 | – | – |
| er-medium | 40.3 | 65.3 | 465 | 113 | – | – |
| flowchart-large | 35458 | 48620 | – | – | – | – |
| flowchart-medium | 32.9 | 56.3 | 182 | 109 | – | – |
| gantt-medium | 38.9 | 72.2 | 121 | 66.1 | – | – |
| mindmap-medium | 34.0 | 51.2 | 133 | 53.6 | – | – |
| pie-medium | 64.5 | 121 | 86.2 | 35.0 | – | – |
| sequence-large | 9414 | 14492 | 40540 | – | – | – |
| sequence-medium | 39.0 | 105 | 151 | 71.1 | – | – |
| state-large | 24056 | 75601 | 1082 | – | – | – |
| state-small | 25.9 | 51.0 | 167 | 134 | – | – |
| xychart-medium | 37.4 | 57.0 | 105 | 73.7 | – | – |

#### perf-small: Linux re-measure of the small inputs (2026-12-23)

Not the run above: a re-measure on another machine, for the inputs where Meziantou won or tied, before and after the
lane `perf-small` commits (`9df6a575` → `c3da8d60`). Machine: a 4-vCPU Intel Xeon cloud VM (Ubuntu 24.04, kernel 6.18,
.NET 10.0.116, x64 RyuJIT, warm JIT), load average 1.0–1.5 from other work. BenchmarkDotNet 0.15.8 with MemoryDiagnoser,
`--iterationCount 10 --warmupCount 3 --launchCount 1`, from a scratch project that links `dotnet/Engines.cs` with the
Diagramma and Meziantou engines only; inputs as `corpus.mjs` builds them. Mean µs per render (StdDev under 2 µs except
where given) and managed KiB per render. Absolute times are not comparable with the Windows table above; the ratios are.

| Input | Diagramma before | Diagramma after | Meziantou 1.0.18 | KiB before | KiB after | Meziantou KiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| pie-medium | 73.6 | 38.6 | 18.3 | 121 | 72.5 | 35.0 |
| bench-pie-10 | 48.0 | 36.2 | 32.0 | 108 | 76.3 | 65.5 |
| sequence-medium | 96.3 ±13.5 (77.9 best of 40) | 27.4 | 38.9 | 105 | 43.6 | 71.1 |
| mindmap-medium | 34.8 | 23.8 | 25.6 | 51.4 | 36.8 | 53.5 |
| gantt-medium | 44.0 | 24.9 | 35.4 | 72.6 | 42.7 | 66.1 |
| er-medium | 36.2 | 30.6 | 53.2 | 65.3 | 51.1 | 113 |
| xychart-medium | 41.3 | 26.0 | 42.6 | 57.2 | 40.7 | 73.7 |

What the time went to (perf with the JIT's perf map; EventPipe's sampler on Linux skews towards allocation sites):
reading the configuration again for every setting group (sequence's settings alone call `ThemeReader.Read` from nine places per
render), deriving the theme from authored `themeVariables` on every render (a third of a small render), the pie's ring
outlines (two `sincos` per angle, and the hit area computed again after the fill), writing SVG numbers, and a new SVG
buffer per render. Each is fixed in its own commit, with SVG, PNG, cells and diagnostics byte-identical over the 12,768
conformance, docs and fixture sources. Still behind: `pie-medium`, whose donut Diagramma draws as polygon rings (12.6 KB
of SVG against Meziantou's 1.3 KB, which does not draw the hole), and `bench-pie-10` by about 4 µs. Left: the pie's hit
areas (one `sincos` per outline point, needed for the scene's part bounds), `PixelSceneBuilder` list growth (about a
third of the allocation on pie), and `ThemeReader.Yaml` with its `CanonicalKey` switch on the first read.

### JavaScript per-render time and heap

Median of 5 batch means in ms (± 95% CI over batches), measured inside the runtime (inside the page for Chrome). mermaid-cli is timed end to end per call (it opens a page per render). E: error or timeout.

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 0.57 ±0.32 | 0.38 ±0.27 | 723 ±19.5 | 0.39 ±0.26 | 5.63 ±2.70 | 5.76 ±1.08 |
| bench-flow-50 | 0.75 ±0.18 | 0.63 ±0.10 | 898 ±23.7 | 1.31 ±0.19 | 22.0 ±3.45 | 15.7 ±1.92 |
| bench-flow-200 | 2.41 ±0.49 | 1.95 ±0.89 | 1537 ±15.0 | 2.70 ±0.79 | 72.8 ±12.5 | 55.6 ±2.11 |
| bench-sequence-20 | 0.88 ±0.43 | 0.38 ±0.26 | 405 ±14.5 | 0.24 ±0.11 | 0.19 ±0.05 | 40.1 ±1.25 |
| bench-class-20 | 1.04 ±0.36 | 0.35 ±0.26 | 826 ±23.0 | 0.27 ±0.21 | 6.36 ±1.65 | 15.7 ±1.34 |
| bench-pie-10 | 0.30 ±0.09 | 0.15 ±0.06 | 424 ±9.95 | 0.10 ±0.04 | E | 2.81 ±0.27 |
| class-medium | 0.52 ±0.17 | 0.39 ±0.19 | 712 ±16.3 | 0.29 ±0.06 | 3.11 ±0.63 | 5.92 ±0.30 |
| er-medium | 0.51 ±0.17 | 0.25 ±0.08 | 673 ±13.2 | 0.16 ±0.08 | 3.18 ±0.32 | 3.46 ±0.16 |
| flowchart-medium | 0.30 ±0.10 | 0.23 ±0.09 | 665 ±13.1 | 0.22 ±0.10 | 4.53 ±1.03 | 2.08 ±0.09 |
| gantt-medium | 0.45 ±0.24 | 0.26 ±0.08 | 311 ±1.62 | 0.17 ±0.07 | E | 1.72 ±0.13 |
| mindmap-medium | 0.29 ±0.12 | 0.18 ±0.06 | 472 ±25.3 | 0.08 ±0.03 | E | 2.83 ±0.04 |
| pie-medium | 0.11 ±0.01 | 0.06 ±0.03 | 427 ±11.2 | 0.06 ±0.00 | E | 0.92 ±0.03 |
| sequence-medium | 0.31 ±0.06 | 0.19 ±0.12 | 345 ±14.0 | 0.16 ±0.02 | E | 6.28 ±0.54 |
| state-small | 0.36 ±0.15 | 0.18 ±0.06 | 675 ±13.8 | 0.20 ±0.04 | 3.36 ±0.38 | 1.69 ±0.14 |
| flowchart-large | 54.3 ±6.06 | 36.4 ±2.82 | E | 33.2 ±4.39 | E | E |
| class-large | 55.4 ±2.17 | 34.3 ±5.02 | E | 19.2 ±2.27 | E | E |
| state-large | 52.0 ±7.59 | 34.5 ±3.68 | E | 34.7 ±6.37 | E | E |
| sequence-large | 23.7 ±8.69 | 20.9 ±1.78 | E | 10.0 ±1.71 | E | E |
| pie-large | 0.34 ±0.11 | 0.28 ±0.07 | E | 0.21 ±0.05 | E | 5.78 ±0.46 |

V8 sampled allocation, KiB per render (4 KiB sampling interval, collected objects included, DOM and native memory excluded; not comparable with .NET managed allocation):

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 315 | 143 | 92558 | 241 | 2358 | 52.0 |
| bench-flow-50 | 934 | 532 | 92556 | 907 | 10009 | 97.0 |
| bench-flow-200 | 3025 | 1647 | 93482 | 3062 | 38015 | 300 |
| bench-sequence-20 | 643 | 317 | 44406 | 161 | 209 | 39.7 |
| bench-class-20 | 648 | 335 | 91967 | 364 | 3466 | 85.5 |
| bench-pie-10 | 137 | 79.6 | 55388 | 56.8 | E | 11.4 |
| class-medium | 237 | 137 | 91676 | 155 | 1093 | 36.7 |
| er-medium | 200 | 90.2 | 91320 | 108 | 1125 | 20.9 |
| flowchart-medium | 179 | 75.4 | 92342 | 135 | 1348 | 35.5 |
| gantt-medium | 170 | 78.4 | 39545 | 62.1 | E | 14.7 |
| mindmap-medium | 141 | 85.6 | 54728 | 59.8 | E | 37.3 |
| pie-medium | 58.6 | 23.0 | 55451 | 28.5 | E | 3.95 |
| sequence-medium | 166 | 93.5 | 41412 | 56.9 | E | 28.5 |
| state-small | 160 | 75.4 | 91671 | 122 | 1188 | 26.1 |
| flowchart-large | 60514 | 28529 | E | 40624 | E | E |
| class-large | 54129 | 30979 | E | 20564 | E | E |
| state-large | 66203 | 33539 | E | 45385 | E | E |
| sequence-large | 33412 | 19704 | E | 12640 | E | E |
| pie-large | 358 | 201 | E | 170 | E | 17.2 |

Errors and timeouts:

- mermaid-cli flowchart-large: timeout after 120 s
- mermaid-cli class-large: exit 4294967295: 
- mermaid-cli state-large: exit 4294967295: 
- mermaid-cli sequence-large: exit 4294967295: 
- mermaid-cli pie-large: exit 4294967295: 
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
| bench-flow-10 | 24.8 ±0.23 | 86.8 ±7.06 | 62.6 | 20.0 ±1.68 | 0.74 | 14.8 | 8.64 | 9.17 |
| bench-flow-50 | 26.8 ±0.58 | 171 ±18.8 | 145 | 21.7 ±1.02 | 5.98 | 14.8 | 8.83 | 9.50 |
| bench-flow-200 | 27.9 ±0.52 | 283 ±15.1 | 284 | 21.1 ±0.31 | 7.42 | 15.0 | 9.00 | 10.6 |
| bench-sequence-20 | 24.1 ±1.91 | 24.5 ±2.16 | 9.21 | 18.8 ±0.60 | 5.86 | 13.3 | 6.94 | 8.89 |
| bench-class-20 | 25.3 ±0.43 | 22.1 ±0.90 | 7.39 | 18.9 ±0.77 | 0.93 | 15.1 | 7.65 | 9.13 |
| bench-pie-10 | 27.0 ±0.68 | 15.5 ±0.29 | 0.90 | 20.8 ±2.22 | 0.59 | 12.7 | 6.86 | 8.92 |
| class-medium | 25.6 ±0.68 | 17.5 ±0.32 | 2.89 | E |  | 15.5 | 7.66 |  |
| er-medium | 25.1 ±1.53 | 20.1 ±1.36 | 5.13 | 18.6 ±0.29 | 0.88 | 15.0 | 7.57 | 9.01 |
| flowchart-medium | 26.0 ±0.71 | 38.9 ±0.71 | 24.5 | 18.8 ±0.43 | 0.84 | 15.7 | 8.80 | 9.12 |
| gantt-medium | 24.7 ±0.81 | 15.4 ±0.27 | 0.89 | E |  | 13.8 | 6.88 |  |
| mindmap-medium | 25.8 ±0.47 | 17.9 ±0.50 | 0.90 | 21.2 ±1.52 | 0.59 | 13.9 | 6.94 | 8.80 |
| pie-medium | 24.3 ±0.70 | 19.8 ±1.93 | 0.94 | 18.5 ±1.11 | 0.81 | 13.3 | 6.82 | 8.93 |
| sequence-medium | 28.8 ±1.07 | 18.5 ±0.87 | 1.71 | 19.6 ±1.49 | 0.70 | 14.4 | 6.95 | 8.83 |
| state-small | 26.0 ±0.59 | 17.1 ±0.71 | 1.24 | 21.1 ±3.12 | 0.62 | 14.9 | 7.50 | 8.97 |
| flowchart-large | 128 ±10.8 | 313 ±7.44 | 309 | 56.8 ±3.31 | 31.8 | 41.0 | 24.9 | 23.2 |
| class-large | 144 ±5.87 | 2000 ±73.2 | 2022 | 89.6 ±1.68 | 67.3 | 44.7 | 15.7 | 20.0 |
| state-large | 266 ±25.7 | 24.1 ±1.18 | 9.18 | 283 ±7.94 | 265 | 58.6 | 6.81 | 24.8 |
| sequence-large | 63.1 ±1.05 | 50822 ±880 | 52742 | 31.9 ±1.89 | 8.74 | 22.5 | 14.0 | 15.9 |
| pie-large | 24.1 ±1.10 | 18.8 ±0.49 | 1.69 | 18.8 ±0.39 | 1.15 | 12.7 | 6.83 | 9.00 |

### .NET cold start, JIT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | diagramma-before | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 354 ±10.2 / 0.34 / 40.6 | 351 ±9.26 / 0.33 / 40.6 | 389 ±18.7 / 1.09 / 41.5 | 301 ±13.8 / 0.65 / 41.7 | 684 ±40.2 / 10.7 / 59.3 | 539 ±20.2 / 34.7 / 49.8 |
| bench-flow-50 | 351 ±5.57 / 1.21 / 40.9 | 356 ±19.4 / 1.43 / 41.0 | 432 ±37.6 / 5.54 / 42.5 | 321 ±16.4 / 2.89 / 43.2 | 801 ±34.0 / 86.7 / 74.7 | 782 ±33.7 / 75.0 / 59.7 |
| bench-flow-200 | 361 ±11.6 / 4.03 / 42.2 | 354 ±16.9 / 5.55 / 42.2 | 405 ±12.6 / 32.0 / 46.3 | 319 ±16.5 / 10.7 / 49.5 | 1515 ±55.0 / 246 / 104 | E |
| bench-sequence-20 | 277 ±7.90 / 0.51 / 37.6 | 278 ±16.1 / 0.72 / 37.4 | 271 ±18.4 / 1.70 / 37.7 | 242 ±8.00 / 0.69 / 40.3 | 466 ±19.1 / 8.77 / 55.9 | 490 ±18.1 / 56.1 / 54.1 |
| bench-class-20 | 346 ±24.0 / 0.56 / 39.2 | 338 ±12.7 / 0.70 / 39.3 | 397 ±29.2 / 1.70 / 41.4 | 297 ±15.3 / 1.16 / 41.9 | 887 ±33.5 / 82.8 / 67.2 | 731 ±8.71 / 121 / 56.5 |
| bench-pie-10 | 269 ±11.8 / 0.21 / 37.7 | 270 ±9.93 / 0.37 / 37.4 | 199 ±21.2 / 0.82 / 35.5 | 261 ±11.8 / 0.20 / 40.7 | 478 ±12.9 / 10.2 / 55.9 | 483 ±20.2 / 42.2 / 46.3 |
| class-medium | 385 ±10.2 / 0.34 / 40.6 | 378 ±15.8 / 0.40 / 40.5 | 412 ±17.8 / 0.87 / 41.6 | 299 ±12.3 / 0.53 / 41.6 | 737 ±30.1 / 55.1 / 60.3 | 573 ±26.6 / 41.5 / 51.2 |
| er-medium | 381 ±21.5 / 0.24 / 39.9 | 354 ±8.01 / 0.30 / 39.9 | 284 ±19.1 / 1.36 / 37.8 | 309 ±18.7 / 0.28 / 41.2 | 643 ±18.8 / 34.0 / 58.8 | 516 ±17.9 / 31.1 / 48.7 |
| flowchart-medium | 363 ±13.4 / 0.18 / 40.7 | 358 ±2.59 / 0.23 / 40.7 | 400 ±18.9 / 0.64 / 41.6 | 305 ±7.18 / 0.31 / 41.6 | 656 ±43.5 / 5.83 / 57.5 | 526 ±14.5 / 25.0 / 48.0 |
| gantt-medium | 332 ±0.85 / 0.31 / 43.6 | 346 ±14.0 / 0.28 / 43.4 | 205 ±11.4 / 0.40 / 35.6 | 279 ±18.8 / 0.22 / 42.0 | 510 ±23.8 / 2.14 / 54.6 | 437 ±22.8 / 56.6 / 48.8 |
| mindmap-medium | 344 ±17.3 / 0.20 / 41.2 | 338 ±12.6 / 0.22 / 41.0 | 217 ±10.4 / 0.50 / 35.9 | 293 ±21.4 / 0.16 / 41.1 | 597 ±17.0 / 20.2 / 60.5 | 442 ±15.4 / 22.9 / 47.7 |
| pie-medium | 315 ±33.8 / 0.33 / 40.9 | 309 ±11.6 / 0.77 / 40.7 | 193 ±3.19 / 0.26 / 35.3 | 280 ±3.18 / 0.13 / 41.9 | 472 ±25.8 / 3.60 / 54.3 | 453 ±18.7 / 25.4 / 45.0 |
| sequence-medium | 325 ±8.94 / 0.47 / 41.0 | 352 ±24.5 / 0.49 / 40.5 | 229 ±2.55 / 0.53 / 37.6 | 273 ±21.8 / 0.30 / 41.8 | 494 ±31.0 / 2.76 / 54.8 | 445 ±21.2 / 31.6 / 47.4 |
| state-small | 352 ±19.9 / 0.17 / 39.4 | 344 ±18.1 / 0.23 / 39.7 | 356 ±18.2 / 0.66 / 41.1 | 303 ±10.4 / 0.37 / 41.5 | 626 ±18.5 / 5.81 / 58.3 | 518 ±21.9 / 12.6 / 48.1 |
| flowchart-large | 587 ±25.1 / 61.8 / 87.9 | 590 ±19.1 / 87.2 / 87.9 | E | E | E | E |
| class-large | 520 ±48.5 / 62.3 / 66.4 | 491 ±19.3 / 73.9 / 66.2 | 872 ±23.0 / 345 / 84.0 | E | 3214 ±165 / 836 / 256 | E |
| state-large | 607 ±12.0 / 62.2 / 108 | 720 ±19.4 / 115 / 109 | 289 ±14.2 / 16.1 / 39.9 | E | E | E |
| sequence-large | 341 ±22.9 / 33.0 / 59.1 | 343 ±10.5 / 37.8 / 58.8 | 362 ±2.67 / 94.6 / 65.1 | E | 1676 ±44.7 / 321 / 130 | E |
| pie-large | 271 ±13.4 / 0.49 / 37.7 | 271 ±13.3 / 0.64 / 37.5 | 201 ±11.3 / 1.97 / 36.0 | 264 ±2.78 / 0.49 / 40.7 | 468 ±16.6 / 16.1 / 55.7 | 515 ±20.9 / 55.1 / 49.3 |

### .NET cold start, JIT: the jit-first-svg lane

Re-timed on 2026-12-23 with the same probe (`dotnet/Probe`, JIT, framework-dependent): main `9e6a0342` against
`lane/jit-first-svg` at `83938bbb`, which merges it. Each figure is the median of 11 fresh processes per build, interleaved
main/lane, after one discarded launch per build and input. Other worktrees were busy (load 9–29%), so read the
difference rather than the level; the 2026-12-22 table above was quieter. Allocation per warm render is the same on
every input, and the SVG bytes of all 490 perf, support and fixture sources are identical.

| Input | main start→first SVG (ms) | lane (ms) | Δ (ms) | main first render (ms) | lane (ms) | peak MiB main / lane |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 427 | 330 | -97 | 325 | 228 | 41.7 / 36.5 |
| bench-flow-200 | 390 | 303 | -87 | 294 | 202 | 52.1 / 53.8 |
| bench-sequence-20 | 288 | 242 | -45 | 194 | 145 | 48.2 / 46.6 |
| bench-class-20 | 372 | 308 | -64 | 273 | 216 | 44.3 / 40.7 |
| bench-pie-10 | 479 | 364 | -115 | 310 | 229 | 38.1 / 34.7 |
| class-medium | 695 | 649 | -46 | 525 | 456 | 41.1 / 36.9 |
| er-medium | 455 | 385 | -70 | 362 | 274 | 39.9 / 35.8 |
| flowchart-medium | 420 | 334 | -86 | 315 | 230 | 40.7 / 35.6 |
| gantt-medium | 373 | 317 | -56 | 276 | 226 | 43.9 / 41.0 |
| mindmap-medium | 401 | 332 | -70 | 303 | 239 | 41.4 / 40.6 |
| pie-medium | 345 | 298 | -47 | 255 | 206 | 41.7 / 41.2 |
| sequence-medium | 351 | 316 | -35 | 261 | 229 | 41.2 / 40.7 |
| state-small | 368 | 307 | -61 | 273 | 208 | 39.2 / 35.2 |

What cost the first call:

- **Methods compiled fully optimised.** A method with a loop and a `stackalloc` cannot be quick-jitted with on-stack
  replacement, so the runtime compiles it fully optimised on its first call, at about three times the Tier-0 cost
  per IL byte. `PixelScene.Draw`, `ThemeReader.ReadSource`, `PixelShapes.Outline`/`Draw` and the flowchart drawing were
  about 70 ms of a flowchart's first render. Fixed scratch is now an `InlineArray` local (`PointBuffer`,
  `Buffer16/32/128/256`); scratch taken on a rare path, or sized by the input, moved to a small helper.
- **Eager statics.** `DiagramTheme`'s type initialiser derived all seven named themes; only `Default` and
  `Mermaid13` are built with it now, the rest on first use. Three frozen lookup tables (flowchart `@{ shape }`
  names, HTML-only tags, named character references) were built with their owning types and JIT a good part of
  `System.Collections.Frozen`; they now build on first lookup. `MermaidPipeline.Default` no longer goes through the
  34 `Use` methods of the builder.
- **Left as is.** Deriving the default theme (about 25 ms of JIT for `ThemeVariables` and the ~230 trivial
  `DiagramTheme` accessors that Tier-0 does not inline), the parsers' own type initialisers, and BCL generic
  instantiations (`SearchValues`, `ArrayPool<T>` over the library's structs). Regex is already source-generated.
  ReadyToRun would remove most of what remains, but it is the host's publish setting, not the library's. The
  jit-first-svg-2 lane below takes the default theme and the parsers' initialisers.

Against Meziantou, in an earlier interleaved run of the same day (9 processes each, with the lane's first two commits):
start to first SVG on `bench-flow-10` 265 ms against 271, `bench-pie-10` 345 against 382, `class-medium` 349 against 321,
`gantt-medium` 300 against 275. Steady state, BenchmarkDotNet (10–20 iterations, main and lane alternated twice): the
same bytes allocated on all ten inputs timed; the means moved both ways within the run-to-run spread under that load
(for example `bench-class-20` 127 / 116 µs on main, 123 / 111 µs on the lane).

### .NET cold start, JIT: the jit-first-svg-2 lane

`lane/jit-first-svg-2` follows the jit-first-svg lane above. It has four changes:

- **The two starting themes are precomputed.** `DiagramTheme.Default` and `Mermaid13` are now literal tables
  (`ThemeTable`), so a render no longer runs `ThemeVariables`. `ThemeTableTests` derives both themes and compares them
  member by member, so the tables and the derivation cannot drift apart.
- **Parsers are created on first use.** The default pipeline fills a parser's slot only when `Find` first reaches it.
  A flowchart now touches 1 parser instead of 34. Before, all 34 parsers ran their type initialisers.
- **No first call is fully optimised.** On the 92 perf inputs, no Diagramma method is now switched to full
  optimisation on its first call. The remaining methods that looped over a `stackalloc` were the tail types, the C4
  router, `LineHops.Find` and `SvgWriter.WriteScope`. Fixed scratch is now an inline buffer; scratch sized by the input
  is taken by a wrapper without loops.
- **Phase timings.** A one-process phase split of `bench-flow-10` (6 processes each) shows the effect step by step:
  - reading `DiagramTheme.Mermaid13`: 30–37 ms on the base, 9–12 ms on the lane;
  - building the pipeline: 6–10 ms, down to 0.3 ms.

Start to first SVG, in ms: the median of fresh processes, after one discarded launch per build and input. Main
`13505856` and the lane at `907de957` were alternated, with Meziantou 1.0.18 and Mermaider 0.20.2 interleaved in the
same rounds (9 rounds). Each cell: start→first SVG / first render / peak MiB.

Load during the run was 10–100% (median 39%), with 7.0–10.0 GB free. Other worktrees were building. Read the
difference between the columns, not the level. Allocation per warm render is the same on main and the lane for every
input. The SVG, PNG and text output of all 490 perf, support and fixture sources hash the same as on main.

| Input | main | lane | Δ ms | meziantou | mermaider |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 330 / 228 / 34.9 | 301 / 205 / 34.2 | -29 | 335 / 249 / 46.9 | 421 / 338 / 46.6 |
| bench-flow-200 | 416 / 286 / 53.4 | 347 / 252 / 52.4 | -68 | 393 / 297 / 79.2 | 536 / 457 / 57.3 |
| bench-sequence-20 | 246 / 154 / 43.0 | 224 / 141 / 42.3 | -22 | 231 / 155 / 43.4 | 235 / 151 / 44.2 |
| bench-class-20 | 387 / 269 / 35.8 | 347 / 236 / 35.3 | -40 | 345 / 264 / 47.0 | 450 / 355 / 47.4 |
| bench-pie-10 | 251 / 148 / 33.6 | 227 / 131 / 32.8 | -24 | 282 / 199 / 40.6 | 199 / 119 / 38.3 |
| class-medium | 398 / 288 / 35.6 | 439 / 304 / 35.0 | 41 | 566 / 368 / 43.1 | 925 / 669 / 45.4 |
| er-medium | 366 / 258 / 34.7 | 332 / 237 / 34.2 | -34 | 332 / 245 / 42.1 | 302 / 215 / 46.7 |
| flowchart-medium | 334 / 239 / 34.7 | 302 / 218 / 34.0 | -32 | 324 / 244 / 42.2 | 438 / 364 / 43.8 |
| gantt-medium | 320 / 231 / 39.9 | 319 / 239 / 39.7 | 0 | 284 / 207 / 41.6 | 199 / 123 / 36.1 |
| mindmap-medium | 327 / 237 / 39.6 | 332 / 243 / 39.5 | 5 | 261 / 177 / 40.7 | 211 / 133 / 36.6 |
| pie-medium | 313 / 219 / 39.1 | 283 / 197 / 38.5 | -30 | 294 / 223 / 41.3 | 201 / 117 / 35.3 |
| sequence-medium | 358 / 267 / 39.7 | 362 / 268 / 39.4 | 5 | 308 / 221 / 41.7 | 246 / 162 / 39.1 |
| state-small | 335 / 249 / 34.5 | 308 / 217 / 34.0 | -27 | 339 / 256 / 42.9 | 406 / 331 / 43.1 |

In this run the lane is 22–68 ms sooner on 9 of the 13 inputs. `gantt-medium`, `mindmap-medium` and
`sequence-medium` are even (0 to +5 ms), and `class-medium` is +41 ms.

An earlier run, against main `31181811` (11 rounds, main and lane only), had quieter stretches. In that run the lane
was sooner on 23 of 24 inputs:

- the 13 above, and `json-medium`, `journey-small`, `architecture-small`, `block-small`, `c4-medium`,
  `sankey-small`, `wardley-small`, `eventmodeling-medium`, `treemap-small`, `packet-small` and `quadrant-small`;
- most by 15–52 ms, for example `bench-sequence-20` 238 → 201 ms, `c4-medium` 369 → 324 ms, `packet-small`
  239 → 199 ms, and `class-medium` 346 → 323 ms;
- `json-medium`, `wardley-small` and `eventmodeling-medium` by 1–10 ms;
- `sequence-medium` was the exception, +53 ms during a burst of load that also hit `mindmap-medium` (−240 ms).

Taken together, the lane's first SVG typically comes 20–40 ms sooner. The `class-medium` and `sequence-medium`
results disagree between runs, so read them as noise. On JIT, Meziantou's first SVG still comes sooner than the lane's
on `gantt-medium`, `mindmap-medium` and `sequence-medium`. Mermaider's comes sooner on those three and on
`bench-pie-10`, `er-medium` and `pie-medium`.

**Does each competitor draw the diagram?** A short or empty SVG is not a win. Method:

- Render each input with each engine.
- Take the source's tokens (letters, digits and `_`) that Diagramma's SVG writes as text.
- Count how many of those tokens each competitor's SVG writes in its text content.

Each cell: SVG characters / label tokens drawn. E: the engine rejects the input. This covers the inputs of the
warm-throughput table above.

| Input | diagramma | mermaider | meziantou | chartforgex |
| --- | ---: | ---: | ---: | ---: |
| bench-flow-10 | 5,434 / 2 of 2 | 9,446 / 2 of 2 | 6,188 / 2 of 2 | 44,400 / 2 of 2 |
| bench-flow-50 | 25,300 / 42 of 42 | 36,214 / 42 of 42 | 29,083 / 42 of 42 | 206,939 / 42 of 42 |
| bench-flow-200 | 101,394 / 192 of 192 | 139,583 / 192 of 192 | 116,412 / 192 of 192 | 820,661 / 192 of 192 |
| bench-sequence-20 | 16,281 / 14 of 14 | 27,067 / 14 of 14 | 14,177 / 14 of 14 | 40,754 / 14 of 14 |
| bench-class-20 | 15,056 / 21 of 21 | 14,733 / 21 of 21 | 14,100 / 21 of 21 | 75,649 / 21 of 21 |
| bench-pie-10 | 8,718 / 2 of 2 | 14,534 / 2 of 2 | 4,047 / 2 of 2 | 22,264 / 2 of 2 |
| class-medium | 6,393 / 9 of 9 | 7,893 / 9 of 9 | 4,401 / 9 of 9 | 22,428 / 9 of 9 |
| er-medium | 5,984 / 3 of 3 | 6,784 / 3 of 3 | 3,892 / 3 of 3 | 18,948 / 3 of 3 |
| flowchart-medium | 3,799 / 5 of 5 | 5,727 / 5 of 5 | 2,425 / 5 of 5 | 16,888 / 5 of 5 |
| gantt-medium | 4,751 / 12 of 12 | 6,443 / 5 of 12 | 3,762 / 12 of 12 | 17,794 / 12 of 12 |
| mindmap-medium | 2,814 / 8 of 8 | 7,287 / 8 of 8 | 2,964 / 8 of 8 | 32,028 / 8 of 8 |
| pie-medium | 2,389 / 3 of 3 | 4,710 / 3 of 3 | 1,311 / 3 of 3 | 9,038 / 3 of 3 |
| sequence-medium | 5,710 / 6 of 6 | 8,315 / 6 of 6 | 4,172 / 6 of 6 | 11,927 / 6 of 6 |
| state-small | 2,669 / 3 of 3 | 4,888 / 3 of 3 | 2,569 / 3 of 3 | 14,839 / 3 of 3 |
| xychart-medium | 4,077 / 7 of 7 | 5,371 / 7 of 7 | 3,692 / 7 of 7 | 16,040 / 5 of 7 |
| class-large | 2,273,778 / 4258 of 4258 | 1,539,006 / 4258 of 4258 | E | 7,025,236 / 4258 of 4258 |
| sequence-large | 1,325,311 / 3930 of 3930 | 2,169,149 / 3930 of 3930 | E | 3,486,299 / 3930 of 3930 |
| state-large | 2,805,668 / 8515 of 8515 | 2,035 / 0 of 8515 | E | E |
| flowchart-large | 2,754,295 / 8516 of 8516 | E | E | E |
| pie-large | 24,161 / 32 of 32 | 35,025 / 32 of 32 | 10,591 / 32 of 32 | 19,943 / 5 of 32 |

`state-large` is not a like-for-like loss. Mermaider's SVG for it is 2,035 characters and draws none of the 8,515
states (0 of 8,515 labels). Its warm time there (about 6–8 ms) is the time to write an empty drawing, against
Diagramma's 2.8 M characters.

The other partial cells are smaller gaps:

- Mermaider's `gantt-medium` draws 5 of 12 labels.
- ChartForgeX's `xychart-medium` draws 5 of 7, and its `pie-large` 5 of 32.

Everywhere else, every engine that accepts an input writes all of its labels.

Steady state, BenchmarkDotNet (7 iterations, 2 warm-ups, 1 launch). The lane (with Mermaider and Meziantou) and main
were alternated twice. Load during the run was 19–100% (median 67%), with 6.7–10.5 GB free. Mean µs per render, as
lane pass 1 / pass 2 against main
pass 1 / pass 2, and bytes per render:

| Input | lane µs | main µs | bytes, lane = main | mermaider µs | meziantou µs |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 65.5 / 64.6 | 63.5 / 71.9 | 54,376 | 789 / 730 | 225 / 206 |
| bench-flow-200 | 1,268 / 1,259 | 1,267 / 1,286 | 1,041,625 | 9,095 / 9,134 | 6,829 / 6,202 |
| bench-sequence-20 | 94.4 / 99.1 | 97.6 / 97.7 | 124,792 | 853 / 853 | 191 / 173 |
| bench-class-20 | 128.8 / 105.3 | 124.3 / 132.3 | 102,296 | 1,318 / 1,315 | 416 / 369 |
| bench-pie-10 | 37.2 / 34.2 | 34.7 / 34.9 | 41,408 | 411 / 390 | 50.7 / 44.7 |
| class-medium | 85.4 / 68.7 | 84.1 / 65.8 | 44,904 | 843 / 843 | 108 / 111 |
| er-medium | 77.3 / 72.5 | 81.5 / 47.0 | 37,776 | 579 / 599 | 86.6 / 71.3 |
| flowchart-medium | 76.7 / 31.5 | 80.1 / 68.3 | 32,168 | 717 / 734 | 69.9 / 68.1 |
| pie-medium | 20.0 / 20.6 | 21.5 / 20.2 | 17,056 | 119 / 102 | 31.3 / 28.9 |
| state-small | 31.1 / 33.1 | 69.1 / 30.6 | 22,864 | 360 / 342 | 84.3 / 77.4 |

The two builds allocate the same on every input, and their means overlap within the run-to-run spread under this
load.

**"Can't we do compiler aggressive inline?"** No: it does not help the first SVG, and these measurements agree.

- **Tier 0 does not inline.** The first call of a method is compiled at Tier 0, which never inlines, with or without
  `[MethodImpl(AggressiveInlining)]`. The trace shows it: each of the ~230 trivial `DiagramTheme` accessors was its
  own Tier-0 compile on the first SVG, about 0.03 ms each. The cure was to stop calling them, by precomputing the
  themes.
- **Inlining a `stackalloc` helper brings the problem back.** If a helper that takes a `stackalloc` is inlined into
  a method with a loop, that method gets a loop and a `stackalloc` again. It cannot use on-stack replacement, so its
  first call is fully optimised. That is the case this lane and the one before it removed. Every fix here moved the
  `stackalloc` out of the looping method, never into it.
- **`AggressiveOptimization` is the opposite of what we want.** It skips tiering, so the method is compiled fully
  optimised on its first call. That is the expensive path the "switched to FullOpts" methods were on, and the
  measured cost of the first render came down by taking methods off it.
- **ReadyToRun or Native AOT is the host's lever.** Both compile ahead of time, so the first SVG needs no JIT. Native
  AOT's first SVG is about 41 ms (table below). Both are the application's publish settings, not something the
  library can set.

### .NET cold start, Native AOT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | diagramma-before | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 41.1 ±1.16 / 0.11 / 13.3 | 42.2 ±0.83 / 0.14 / 13.3 | 46.2 ±2.05 / 0.59 / 16.2 | 49.1 ±2.74 / 0.29 / 16.9 | 101 ±2.22 / 3.85 / 32.3 | 58.4 ±0.93 / 12.4 / 21.3 |
| bench-flow-50 | 44.6 ±1.58 / 0.35 / 13.7 | 42.7 ±1.81 / 0.73 / 13.7 | 48.5 ±1.25 / 1.86 / 17.3 | 49.0 ±0.82 / 1.32 / 18.4 | 121 ±1.70 / 29.4 / 42.5 | 105 ±0.34 / 58.5 / 30.2 |
| bench-flow-200 | 49.2 ±2.62 / 1.15 / 15.0 | 47.0 ±1.93 / 2.10 / 15.0 | 57.5 ±1.71 / 10.1 / 21.2 | 65.1 ±3.72 / 4.88 / 25.3 | 353 ±13.0 / 296 / 73.2 | E |
| bench-sequence-20 | 44.1 ±1.71 / 0.15 / 13.1 | 41.8 ±0.53 / 0.24 / 13.0 | 49.6 ±2.47 / 0.81 / 15.0 | 59.9 ±2.70 / 0.39 / 16.5 | 94.3 ±4.64 / 3.87 / 30.4 | 70.6 ±0.87 / 25.0 / 27.6 |
| bench-class-20 | 42.4 ±1.59 / 0.19 / 13.4 | 42.0 ±0.34 / 0.33 / 13.4 | 46.7 ±1.32 / 0.90 / 16.5 | 53.2 ±3.92 / 0.55 / 17.2 | 196 ±2.43 / 103 / 36.4 | 92.0 ±0.64 / 48.4 / 27.8 |
| bench-pie-10 | 44.4 ±1.76 / 0.14 / 13.0 | 41.5 ±0.72 / 0.14 / 13.0 | 45.3 ±2.66 / 0.55 / 14.6 | 50.3 ±2.50 / 0.08 / 16.3 | 95.7 ±3.60 / 3.03 / 30.5 | 70.9 ±5.11 / 26.1 / 20.4 |
| class-medium | 41.5 ±0.51 / 0.10 / 13.5 | 45.4 ±2.75 / 0.20 / 13.5 | 46.8 ±0.88 / 0.47 / 16.3 | 51.3 ±1.85 / 0.20 / 16.7 | 119 ±2.26 / 28.9 / 32.7 | 65.9 ±3.32 / 13.6 / 22.6 |
| er-medium | 42.9 ±1.24 / 0.08 / 13.4 | 42.3 ±1.62 / 0.14 / 13.5 | 44.9 ±1.86 / 0.57 / 15.5 | 47.6 ±0.60 / 0.12 / 16.6 | 105 ±1.66 / 15.4 / 32.2 | 52.6 ±1.56 / 7.70 / 20.2 |
| flowchart-medium | 42.0 ±0.70 / 0.07 / 13.4 | 42.5 ±2.70 / 0.11 / 13.4 | 49.1 ±3.27 / 0.32 / 16.1 | 47.6 ±1.71 / 0.15 / 16.7 | 91.7 ±2.14 / 2.40 / 30.6 | 49.4 ±0.85 / 5.09 / 19.3 |
| gantt-medium | 41.8 ±0.51 / 0.13 / 13.7 | 47.7 ±1.63 / 0.12 / 13.5 | 43.8 ±1.61 / 0.19 / 14.6 | 52.6 ±2.49 / 0.10 / 16.6 | 98.2 ±4.73 / 0.90 / 28.5 | 57.8 ±1.81 / 12.1 / 21.9 |
| mindmap-medium | 44.7 ±2.76 / 0.12 / 13.6 | 47.1 ±1.45 / 0.09 / 13.4 | 44.1 ±1.14 / 0.22 / 14.5 | 52.9 ±3.96 / 0.07 / 16.4 | 103 ±3.58 / 7.36 / 34.0 | 51.6 ±1.00 / 7.88 / 20.7 |
| pie-medium | 42.2 ±0.97 / 0.13 / 13.6 | 44.9 ±2.51 / 0.36 / 13.4 | 48.7 ±0.93 / 0.13 / 14.4 | 48.1 ±1.56 / 0.05 / 16.4 | 90.3 ±3.17 / 1.06 / 28.5 | 63.4 ±0.86 / 20.2 / 18.9 |
| sequence-medium | 41.7 ±0.52 / 0.16 / 13.6 | 42.2 ±1.89 / 0.18 / 13.5 | 49.1 ±3.47 / 0.26 / 14.9 | 47.7 ±1.80 / 0.09 / 16.5 | 91.3 ±1.83 / 1.40 / 28.6 | 57.5 ±2.48 / 7.74 / 20.7 |
| state-small | 44.7 ±2.35 / 0.06 / 13.4 | 41.4 ±1.36 / 0.11 / 13.3 | 46.8 ±1.41 / 0.27 / 16.0 | 48.9 ±2.13 / 0.13 / 16.7 | 94.0 ±0.95 / 3.57 / 32.0 | 48.3 ±0.80 / 3.61 / 19.6 |
| flowchart-large | 87.0 ±1.61 / 34.7 / 61.5 | 109 ±7.03 / 56.5 / 61.5 | E | E | E | E |
| class-large | 75.7 ±4.52 / 29.9 / 39.9 | 90.0 ±1.17 / 46.6 / 39.8 | 625 ±21.4 / 573 / 61.0 | E | 1170 ±51.7 / 1076 / 216 | E |
| state-large | 113 ±3.27 / 67.6 / 73.6 | 222 ±18.1 / 165 / 73.7 | 52.5 ±0.61 / 8.00 / 16.3 | E | E | E |
| sequence-large | 54.1 ±1.39 / 12.5 / 27.8 | 61.2 ±1.10 / 19.0 / 27.6 | 114 ±2.20 / 64.0 / 41.3 | E | 483 ±15.7 / 384 / 95.6 | E |
| pie-large | 51.4 ±3.22 / 0.18 / 13.1 | 46.1 ±3.10 / 0.39 / 13.2 | 44.1 ±0.18 / 1.24 / 14.9 | 46.7 ±1.92 / 0.17 / 16.5 | 103 ±6.11 / 5.60 / 30.2 | 80.5 ±3.55 / 33.9 / 22.9 |

### Build modes: payload, start-up, render time, memory

Payload: brotli (q11) / gzip (-9) KiB of what ships: the published directory for JIT (framework-dependent, so the shared runtime is not counted) and Native AOT; the files the page fetched for the browser builds. Start-up: JIT/AOT, ms from process creation to the first SVG of Flow10; browser, ms from navigation to ready with a cold cache (median of 5). Render: warm ms per render, Flow10 / Flow200. Memory: JIT/AOT, peak working set MiB of the Flow10 cold process; browser, JS heap MiB after the renders (WebAssembly linear memory is not in it).

| Engine | Mode | Payload KiB br / gz | Start-up ms | Render ms Flow10 / Flow200 | Memory MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| diagramma | JIT | 1267 / 1585 | 354 | 0.34 / 4.03 | 40.6 |
| diagramma | Native AOT | 4124 / 5453 | 41.1 | 0.11 / 1.15 | 13.3 |
| diagramma | browser-wasm, interpreted | 2728 / 3339 | 236 | 5.47 / 17.8 | 9.43 |
| diagramma | NetWasm 0.17.1 | 2303 / 3285 | 205 | 0.50 / 4.10 | 9.99 |
| diagramma | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| mermaider | JIT | 526 / 665 | 389 | 1.09 / 32.0 | 41.5 |
| mermaider | Native AOT | 4177 / 5585 | 46.2 | 0.59 / 10.1 | 16.2 |
| mermaider | browser-wasm, interpreted | 2369 / 2895 | 154 | 19.1 / 154 | 9.63 |
| mermaider | NetWasm 0.17.1 | 1467 / 2157 | 265 | 8.00 / 82.0 | 17.0 |
| mermaider | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| meziantou | JIT | 3076 / 3554 | 301 | 0.65 / 10.7 | 41.7 |
| meziantou | Native AOT | 2547 / 3328 | 49.1 | 0.29 / 4.88 | 16.9 |
| meziantou | browser-wasm, interpreted | 3015 / 3478 | 148 | 9.76 / 50.2 | 9.21 |
| meziantou | NetWasm 0.17.1 | 1155 / 1626 | 202 | 1.30 / 12.2 | 7.83 |
| meziantou | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| chartforgex | JIT | 2805 / 3416 | 684 | 10.7 / 246 | 59.3 |
| chartforgex | Native AOT | 8913 / 11996 | 101 | 3.85 / 296 | 32.3 |
| chartforgex | browser-wasm, interpreted | 4190 / 5054 | 184 | 79.2 / 2586 | 7.26 |
| chartforgex | NetWasm 0.17.1 | 4604 / 6888 | 545 | 14.8 / 527 | 10.9 |
| chartforgex | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| canvasnet | JIT | 3711 / 5251 | 539 | 34.7 / E | 49.8 |
| canvasnet | Native AOT | 5362 / 7556 | 58.4 | 12.4 / E | 21.3 |
| canvasnet | browser-wasm, interpreted | 4764 / 6495 | 183 | 193 / E | 8.36 |
| canvasnet | NetWasm 0.17.1 | 3819 / 5599 | 332 | 21.7 / E | 9.27 |
| canvasnet | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| Mermaid 13.0.0 | mermaid.min.js in Chrome | 724 / 921 | 100 | 0.40 / 1.91 |  |
| merman 0.13.1 | WASI module (Node host; no browser build) | 6110 / 8851 |  | see the JS table (merman-wasi) |  |

Diagramma before the 5964be41 merge (hot-paths-3), same harness:

| Build | Payload KiB br / gz | Start-up ms | Render ms Flow10 / Flow200 |
| --- | ---: | ---: | ---: |
| NetWasm 0.17.1 diagramma | 2270 / 3230 | 199 | 0.90 / 7.90 |
| wasm-interp-diagramma | 2720 / 3329 | 216 | 6.48 / 36.9 |

Browser-build renders per input (warm ms per render, inside the page):

| Build | bench-flow-10 | bench-flow-200 | bench-sequence-20 | bench-class-20 | bench-pie-10 |
| --- | ---: | ---: | ---: | ---: | ---: |
| mermaid13 (mermaid.min.js) | 0.40 | 1.91 | 0.36 | 0.36 | 0.17 |
| NetWasm 0.17.1 canvasnet | 21.7 | E | 39.8 | 55.3 | 31.0 |
| NetWasm 0.17.1 chartforgex | 14.8 | 527 | 12.0 | 230 | 10.3 |
| NetWasm 0.17.1 mermaider | 8.00 | 82.0 | 9.30 | 6.80 | 2.90 |
| NetWasm 0.17.1 meziantou | 1.30 | 12.2 | 0.70 | 1.00 | 0.20 |
| wasm-interp-canvasnet | 193 | E | 387 | 596 | 335 |
| wasm-interp-chartforgex | 79.2 | 2586 | 59.5 | 1204 | 62.0 |
| wasm-interp-mermaider | 19.1 | 154 | 13.4 | 10.1 | 6.24 |
| wasm-interp-meziantou | 9.76 | 50.2 | 4.46 | 5.26 | 1.72 |
| NetWasm 0.17.1 diagramma | 0.50 | 4.10 | 0.50 | 1.10 | 0.40 |
| wasm-interp-diagramma | 5.47 | 17.8 | 2.90 | 3.42 | 1.86 |

## PNG: Windows machine (2026-12-23)

The dated PNG run, from `tools/benchmarks/README.md` ("PNG") on the Windows machine of the SVG tables (AMD Ryzen 7
3700X, 8 cores / 16 threads, 32 GiB, Windows 11 Pro 26300, .NET 10.0.405, Node 26.13.0), Diagramma at `1ffc33f8`.
BenchmarkDotNet ran with `--maxIterationCount 20`; the probes take the median of 7 fresh processes after one
discarded, then 20 warm PNGs in one process; the browser rows 5 batches; the native CLIs 7 processes after one
discarded. Everything ran: the JIT and Native AOT probes of the three .NET engines with a PNG path, Mermaid 13.0.0 in
headless Chrome, mermaid-cli 12.2.0, and the native CLIs mmdr 0.3.1, merman 0.13.1 and go-mermaid 0.3.0 (the release
binaries already on the machine; nothing was downloaded).

**The machine was not quiet.** Three other lanes were building and testing at the same time. Sampled every 10 s:
during BenchmarkDotNet, CPU load 66% on average (peaks at 100%) with 7.4 GiB free on average (5.2 GiB at the least);
during the probes, browsers and CLIs, 64% (peaks at 100%) with 7.4 GiB free (5.3 GiB at the least). Times are
therefore upper bounds, and noisier than the SVG tables; ratios between rows taken minutes apart can move by tens of
percent. The allocation columns and the file and pixel sizes do not depend on the load.

Reading the rows: engines choose their own canvas, so read the pixel size beside each time. CanvasNet refuses
`bench-flow-200` (a side over 8192 pixels). merman draws `bench-flow-50` and `bench-flow-200` at most 4096 pixels
high, scaling the picture down: its `bench-flow-200` is 42×4096, a different picture, though it passes the guard.
ChartForgeX lays `bench-class-20` out sideways (3487×126). Every PNG row here draws the diagram (the guard table
at the end); Mermaider and Meziantou have no PNG output. Allocated per PNG for the Native AOT probes counts the
first PNG's one-time allocations into the 20-run average, so it is higher than the JIT column.

Where Diagramma stands: fastest .NET PNG on every row warm (BenchmarkDotNet 2.97–58.7 ms against CanvasNet
14.3–62.8 ms and ChartForgeX 34–819 ms) with 30–240× less allocation; Native AOT from process start to the first PNG
in 53–132 ms, against 76–123 ms for CanvasNet AOT, 153–1082 ms for ChartForgeX AOT, 37–162 ms per go-mermaid process,
78–257 ms per merman process, 188–703 ms per mmdr process, and 67–164 ms per PNG for Mermaid in a warm Chrome. It is
not the fastest process on every row: go-mermaid (37–49 ms) beats Diagramma's AOT first PNG (62–70 ms) on the
sequence, class and pie inputs, and Diagramma's PNG files are among the largest of the set (Chrome's encoder writes
0.55–0.76× our bytes for pictures of about the same size). The encoder leads are in `docs/internal/release-plan.md` (PNG speed,
parked).

#### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)

Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.

| Input | Engine | Mean | Allocated | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | canvasnet | 46.71 ms | 10.41 MiB | 101×2780 | 36.0 KiB | 53.9% |
| bench-class-20 | chartforgex | 170 ms | 74.83 MiB | 3487×126 | 14.9 KiB | 21.3% |
| bench-class-20 | diagramma | 7.73 ms | 240.0 KiB | 96×2615 | 44.3 KiB | 56.7% |
| bench-flow-10 | canvasnet | 14.29 ms | 5.01 MiB | 137×1110 | 15.2 KiB | 46.9% |
| bench-flow-10 | chartforgex | 33.99 ms | 12.60 MiB | 209×1266 | 20.0 KiB | 39.6% |
| bench-flow-10 | diagramma | 2.97 ms | 120.5 KiB | 168×958 | 17.3 KiB | 49.3% |
| bench-flow-200 | canvasnet |  |  |  |  |  |
| bench-flow-200 | chartforgex | 819 ms | 519.00 MiB | 209×22166 | 358.5 KiB | 41.1% |
| bench-flow-200 | diagramma | 58.71 ms | 2.16 MiB | 168×18077 | 368.9 KiB | 47.8% |
| bench-flow-50 | canvasnet | 62.81 ms | 19.36 MiB | 137×5270 | 75.2 KiB | 48.4% |
| bench-flow-50 | chartforgex | 160 ms | 72.18 MiB | 209×5666 | 89.3 KiB | 40.8% |
| bench-flow-50 | diagramma | 13.65 ms | 551.1 KiB | 168×4562 | 88.1 KiB | 48.1% |
| bench-pie-10 | canvasnet | 28.19 ms | 5.92 MiB | 564×450 | 55.1 KiB | 46.5% |
| bench-pie-10 | chartforgex | 60.29 ms | 15.24 MiB | 820×460 | 36.4 KiB | 21.4% |
| bench-pie-10 | diagramma | 7.30 ms | 204.4 KiB | 564×450 | 55.8 KiB | 46.1% |
| bench-sequence-20 | canvasnet | 34.58 ms | 18.13 MiB | 450×1931 | 62.4 KiB | 9.3% |
| bench-sequence-20 | chartforgex | 396 ms | 92.07 MiB | 960×3236 | 100.6 KiB | 3.2% |
| bench-sequence-20 | diagramma | 11.84 ms | 429.4 KiB | 450×1904 | 85.2 KiB | 10.7% |

#### Diagramma PNG cost split

Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.

| Input | Arrange | Rasterize | Scene to PNG | Encode (difference) | Encode share of source to PNG | Allocated arrange / scene to PNG | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 91.1 µs | 2.92 ms | 7.48 ms | 4.56 ms | 60% | 70.4 KiB / 169.6 KiB | 96×2615 | 44.3 KiB |
| bench-flow-10 | 43.2 µs | 883.1 µs | 2.87 ms | 1.99 ms | 68% | 42.3 KiB / 78.2 KiB | 168×958 | 17.3 KiB |
| bench-flow-200 | 832.6 µs | 20.42 ms | 59.92 ms | 39.50 ms | 65% | 818.5 KiB / 1.36 MiB | 168×18077 | 368.9 KiB |
| bench-flow-50 | 208.8 µs | 4.54 ms | 14.41 ms | 9.87 ms | 68% | 208.7 KiB / 342.5 KiB | 168×4562 | 88.1 KiB |
| bench-pie-10 | 17.3 µs | 3.05 ms | 7.73 ms | 4.68 ms | 60% | 23.3 KiB / 181.1 KiB | 564×450 | 55.8 KiB |
| bench-sequence-20 | 70.1 µs | 3.74 ms | 11.87 ms | 8.13 ms | 68% | 89.9 KiB / 339.5 KiB | 450×1904 | 85.2 KiB |

#### PNG cold start (.NET probes, fresh process per run)

| Engine | Mode | Input | Process to first PNG ms | First PNG ms | Warm PNG ms | Allocated per PNG | Peak working set cold / warm | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | jit | bench-flow-10 | 601.0 | 308.4 | 8.04 | 120.5 KiB | 36.98 MiB / 39.23 MiB | 168×958 | 17.3 KiB |
| diagramma | jit | bench-flow-50 | 580.4 | 375.5 | 32.70 | 551.1 KiB | 40.63 MiB / 58.04 MiB | 168×4562 | 88.1 KiB |
| diagramma | jit | bench-flow-200 | 602.2 | 420.7 | 66.07 | 2.16 MiB | 53.15 MiB / 93.79 MiB | 168×18077 | 368.9 KiB |
| diagramma | jit | bench-sequence-20 | 384.8 | 227.0 | 21.98 | 429.4 KiB | 39.64 MiB / 55.99 MiB | 450×1904 | 85.2 KiB |
| diagramma | jit | bench-class-20 | 444.0 | 478.9 | 25.25 | 240.0 KiB | 37.55 MiB / 46.04 MiB | 96×2615 | 44.3 KiB |
| diagramma | jit | bench-pie-10 | 608.1 | 305.1 | 27.10 | 204.4 KiB | 36.51 MiB / 42.18 MiB | 564×450 | 55.8 KiB |
| chartforgex | jit | bench-flow-10 | 1049.8 | 822.5 | 54.54 | 12.74 MiB | 65.80 MiB / 82.80 MiB | 209×1266 | 20.0 KiB |
| chartforgex | jit | bench-flow-50 | 1253.3 | 1110.3 | 245.40 | 72.95 MiB | 92.48 MiB / 190.57 MiB | 209×5666 | 89.3 KiB |
| chartforgex | jit | bench-flow-200 | 2992.5 | 2904.9 | 787.70 | 519.06 MiB | 196.16 MiB / 348.30 MiB | 209×22166 | 358.5 KiB |
| chartforgex | jit | bench-sequence-20 | 1806.9 | 1651.5 | 342.35 | 92.12 MiB | 132.48 MiB / 338.62 MiB | 960×3236 | 100.6 KiB |
| chartforgex | jit | bench-class-20 | 2208.0 | 1782.8 | 338.89 | 74.94 MiB | 79.19 MiB / 114.24 MiB | 3487×126 | 14.9 KiB |
| chartforgex | jit | bench-pie-10 | 1030.0 | 697.6 | 77.80 | 15.27 MiB | 65.27 MiB / 89.29 MiB | 820×460 | 36.4 KiB |
| canvasnet | jit | bench-flow-10 | 806.5 | 1114.5 | 101.52 | 5.14 MiB | 51.26 MiB / 65.08 MiB | 137×1110 | 15.2 KiB |
| canvasnet | jit | bench-flow-50 | 1393.8 | 918.3 | 142.77 | 19.66 MiB | 63.64 MiB / 119.20 MiB | 137×5270 | 75.2 KiB |
| canvasnet | jit | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | jit | bench-sequence-20 | 1174.9 | 660.4 | 79.69 | 18.27 MiB | 59.28 MiB / 80.06 MiB | 450×1931 | 62.4 KiB |
| canvasnet | jit | bench-class-20 | 998.8 | 949.0 | 86.90 | 10.52 MiB | 58.77 MiB / 70.49 MiB | 101×2780 | 36.0 KiB |
| canvasnet | jit | bench-pie-10 | 657.7 | 706.5 | 48.46 | 6.02 MiB | 49.41 MiB / 61.07 MiB | 564×450 | 55.1 KiB |
| diagramma | aot | bench-flow-10 | 53.2 | 4.3 | 3.65 | 325.9 KiB | 14.36 MiB / 20.75 MiB | 168×958 | 17.3 KiB |
| diagramma | aot | bench-flow-50 | 68.5 | 14.0 | 16.42 | 1.48 MiB | 18.49 MiB / 28.92 MiB | 168×4562 | 88.1 KiB |
| diagramma | aot | bench-flow-200 | 131.5 | 68.0 | 68.49 | 5.90 MiB | 31.64 MiB / 61.82 MiB | 168×18077 | 368.9 KiB |
| diagramma | aot | bench-sequence-20 | 70.4 | 16.6 | 13.08 | 601.3 KiB | 17.31 MiB / 28.29 MiB | 450×1904 | 85.2 KiB |
| diagramma | aot | bench-class-20 | 61.6 | 9.5 | 7.93 | 894.0 KiB | 15.32 MiB / 22.93 MiB | 96×2615 | 44.3 KiB |
| diagramma | aot | bench-pie-10 | 65.7 | 8.9 | 8.36 | 616.0 KiB | 14.75 MiB / 22.33 MiB | 564×450 | 55.8 KiB |
| chartforgex | aot | bench-flow-10 | 153.1 | 95.1 | 36.60 | 13.16 MiB | 39.17 MiB / 54.68 MiB | 209×1266 | 20.0 KiB |
| chartforgex | aot | bench-flow-50 | 286.8 | 219.0 | 159.18 | 75.13 MiB | 69.68 MiB / 128.62 MiB | 209×5666 | 89.3 KiB |
| chartforgex | aot | bench-flow-200 | 1081.8 | 1129.8 | 1040.50 | 541.41 MiB | 158.75 MiB / 302.79 MiB | 209×22166 | 358.5 KiB |
| chartforgex | aot | bench-sequence-20 | 819.9 | 634.6 | 432.88 | 93.64 MiB | 102.19 MiB / 245.77 MiB | 960×3236 | 100.6 KiB |
| chartforgex | aot | bench-class-20 | 340.0 | 263.3 | 245.04 | 85.22 MiB | 46.76 MiB / 72.80 MiB | 3487×126 | 14.9 KiB |
| chartforgex | aot | bench-pie-10 | 168.5 | 115.3 | 67.74 | 15.69 MiB | 40.02 MiB / 62.16 MiB | 820×460 | 36.4 KiB |
| canvasnet | aot | bench-flow-10 | 75.7 | 21.9 | 16.84 | 5.08 MiB | 22.54 MiB / 31.72 MiB | 137×1110 | 15.2 KiB |
| canvasnet | aot | bench-flow-50 | 123.1 | 75.7 | 75.50 | 19.59 MiB | 33.94 MiB / 69.54 MiB | 137×5270 | 75.2 KiB |
| canvasnet | aot | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | aot | bench-sequence-20 | 87.3 | 40.6 | 34.66 | 18.23 MiB | 31.60 MiB / 47.63 MiB | 450×1931 | 62.4 KiB |
| canvasnet | aot | bench-class-20 | 106.4 | 57.2 | 62.87 | 10.50 MiB | 29.46 MiB / 36.64 MiB | 101×2780 | 36.0 KiB |
| canvasnet | aot | bench-pie-10 | 89.5 | 35.6 | 39.83 | 5.96 MiB | 22.30 MiB / 29.74 MiB | 564×450 | 55.1 KiB |

#### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)

Memory is the resident size of the browser and its child processes after the renders, not a peak.

| Engine | Input | First PNG ms | Warm PNG ms | Browser memory | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-10 | 117 | 88.8 | 305.29 MiB | 168×956 | 11.0 KiB | 50.5% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-50 | 84 | 77.8 | 361.92 MiB | 168×4556 | 53.4 KiB | 49.2% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-200 | 190 | 163.9 | 547.14 MiB | 168×18056 | 217.2 KiB | 48.9% |
| mermaid13-chrome 13.0.0, element screenshot | bench-sequence-20 | 86 | 67.3 | 540.26 MiB | 450×1895 | 47.2 KiB | 10.0% |
| mermaid13-chrome 13.0.0, element screenshot | bench-class-20 | 141 | 88.2 | 535.39 MiB | 93×2612 | 24.2 KiB | 57.4% |
| mermaid13-chrome 13.0.0, element screenshot | bench-pie-10 | 75 | 70.9 | 539.03 MiB | 564×450 | 42.4 KiB | 46.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-10 | 834 | 849.7 | 196.39 MiB | 168×911 | 14.8 KiB | 14.8% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-50 | 1201 | 1066.7 | 198.84 MiB | 168×4311 | 73.8 KiB | 14.9% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-200 | 2057 | 2708.8 | 198.36 MiB | 168×17061 | 304.8 KiB | 15.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-sequence-20 | 509 | 529.0 | 201.54 MiB | 450×1977 | 91.6 KiB | 10.7% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-class-20 | 1340 | 1110.7 | 200.89 MiB | 94×2517 | 29.9 KiB | 53.3% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-pie-10 | 511 | 516.8 | 203.12 MiB | 562×450 | 49.2 KiB | 45.6% |

#### PNG from native CLIs (one process per PNG)

| Engine | Input | Process ms | Peak working set | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| mmdr 0.3.1 | bench-flow-10 | 188.4 | 11.41 MiB | 145×1035 | 15.9 KiB | 47.9% |
| mmdr 0.3.1 | bench-flow-50 | 369.1 | 16.25 MiB | 147×4653 | 75.3 KiB | 51.0% |
| mmdr 0.3.1 | bench-flow-200 | 703.2 | 32.44 MiB | 156×15678 | 300.5 KiB | 50.5% |
| mmdr 0.3.1 | bench-sequence-20 | 262.4 | 16.47 MiB | 450×2013 | 63.6 KiB | 9.4% |
| mmdr 0.3.1 | bench-class-20 | 199.6 | 12.22 MiB | 109×3132 | 36.4 KiB | 52.6% |
| mmdr 0.3.1 | bench-pie-10 | 214.1 | 9.84 MiB | 442×360 | 30.2 KiB | 49.8% |
| merman 0.13.1 | bench-flow-10 | 126.8 | 21.48 MiB | 196×1031 | 14.8 KiB | 50.6% |
| merman 0.13.1 | bench-flow-50 | 208.7 | 23.55 MiB | 165×4096 | 63.9 KiB | 49.5% |
| merman 0.13.1 | bench-flow-200 | 256.5 | 24.34 MiB | 42×4096 | 48.8 KiB | 54.4% |
| merman 0.13.1 | bench-sequence-20 | 135.8 | 23.91 MiB | 450×2011 | 63.1 KiB | 9.0% |
| merman 0.13.1 | bench-class-20 | 104.3 | 23.35 MiB | 96×2627 | 43.8 KiB | 52.8% |
| merman 0.13.1 | bench-pie-10 | 78.0 | 18.99 MiB | 562×450 | 39.9 KiB | 46.7% |
| go-mermaid 0.3.0 | bench-flow-10 | 111.9 | 13.71 MiB | 124×994 | 13.8 KiB | 35.8% |
| go-mermaid 0.3.0 | bench-flow-50 | 135.9 | 20.85 MiB | 124×4674 | 70.4 KiB | 37.6% |
| go-mermaid 0.3.0 | bench-flow-200 | 162.2 | 44.51 MiB | 132×18474 | 302.2 KiB | 37.1% |
| go-mermaid 0.3.0 | bench-sequence-20 | 49.4 | 16.79 MiB | 194×1534 | 65.2 KiB | 10.3% |
| go-mermaid 0.3.0 | bench-class-20 | 41.0 | 15.77 MiB | 112×2336 | 32.7 KiB | 18.9% |
| go-mermaid 0.3.0 | bench-pie-10 | 36.7 | 13.24 MiB | 492×303 | 32.1 KiB | 35.5% |

#### Draws the diagram

A PNG counts when at least 0.2% of its pixels are drawn (neither transparent nor the most common colour); an SVG when it contains at least 50% of the input's label words. A row that fails is not a render, however fast.

| Engine | PNG outputs that draw | SVG outputs with the labels | Failing |
| --- | ---: | ---: | ---: |
| canvasnet | 24/24 | – |  |
| chartforgex | 59/59 | 61/67 | architecture-small.svg (38% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), pie-large.svg (16% of labels), treemap-large.svg (1% of labels) |
| diagramma | 70/70 | 85/90 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), info-small.svg (0% of labels), treemap-large.svg (1% of labels) |
| go-mermaid | 6/6 | – |  |
| mermaid-cli | 6/6 | – |  |
| mermaid13-chrome | 6/6 | – |  |
| mermaider | – | 59/64 | architecture-small.svg (25% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), state-large.svg (0% of labels), treemap-large.svg (1% of labels) |
| merman | 6/6 | – |  |
| meziantou | – | 59/62 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels) |
| mmdr | 6/6 | – |  |

## PNG: indicative, shared Linux container (2026-12-23)

**Not the dated numbers.** The owner asked for PNG beside SVG: speed, memory and correctness. This is the first
run of the new PNG axis (`tools/benchmarks/README.md`, "PNG"), taken in a shared Linux container with 4 shared
cores, pinned with `taskset -c 0-3 nice -n 10`, with other work on the machine, at `71b0567f`
(`lane/png-bench`). BenchmarkDotNet ran 5 iterations after 2 warm-ups in one launch. Use it for ratios and for
where the time goes; the tables to quote come from the quiet Windows machine.

What ran: the JIT probes and BenchmarkDotNet for the three .NET engines with a PNG path, Mermaid 13.0.0 in
headless Chromium (render, then a screenshot of the `<svg>`) and mermaid-cli 12.2.0 (which draws Mermaid 12.4.1).
What did not: the Native AOT probes (not published here), and mmdr, merman and go-mermaid, whose release
downloads the container's proxy refuses. Mermaider and Meziantou have no PNG output.

Reading the sizes: the engines choose their own canvas. Diagramma, Mermaid 13 and CanvasNet land within about
12% of each other in pixels on these inputs; ChartForgeX draws 50–65% more pixels on the flowcharts and lays
`bench-class-20` out sideways (3487×126), so its rows are a different picture. CanvasNet refuses `bench-flow-200`
(a side over 8192 pixels). Every PNG here passed the "draws the diagram" guard.

Correctness of Diagramma's PNG is a separate check, `tools/mermaid-comparison/png-check.mjs`: the PNG against its
own SVG as Chromium draws it, 5566 cases, 5518 the same and 48 known (dashed-outline phase, and characters the
embedded font lacks).

#### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)

Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.

| Input | Engine | Mean | Allocated | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | canvasnet | 27.94 ms | 10.36 MiB | 101×2780 | 34.4 KiB | 53.9% |
| bench-class-20 | chartforgex | 176 ms | 74.84 MiB | 3487×126 | 13.8 KiB | 21.3% |
| bench-class-20 | diagramma | 6.97 ms | 241.0 KiB | 96×2615 | 45.5 KiB | 56.7% |
| bench-flow-10 | canvasnet | 9.54 ms | 5.01 MiB | 137×1110 | 14.1 KiB | 46.9% |
| bench-flow-10 | chartforgex | 25.72 ms | 12.61 MiB | 209×1266 | 19.5 KiB | 39.6% |
| bench-flow-10 | diagramma | 3.17 ms | 120.8 KiB | 168×958 | 17.7 KiB | 49.3% |
| bench-flow-200 | canvasnet |  |  |  |  |  |
| bench-flow-200 | chartforgex | 543 ms | 518.80 MiB | 209×22166 | 348.2 KiB | 41.1% |
| bench-flow-200 | diagramma | 60.15 ms | 2.17 MiB | 168×18077 | 375.5 KiB | 47.8% |
| bench-flow-50 | canvasnet | 44.98 ms | 19.33 MiB | 137×5270 | 70.4 KiB | 48.4% |
| bench-flow-50 | chartforgex | 109 ms | 71.97 MiB | 209×5666 | 86.4 KiB | 40.8% |
| bench-flow-50 | diagramma | 14.79 ms | 552.5 KiB | 168×4562 | 89.8 KiB | 48.1% |
| bench-pie-10 | canvasnet | 19.15 ms | 5.92 MiB | 564×450 | 56.0 KiB | 46.5% |
| bench-pie-10 | chartforgex | 36.24 ms | 15.24 MiB | 820×460 | 36.7 KiB | 21.4% |
| bench-pie-10 | diagramma | 7.44 ms | 205.5 KiB | 564×450 | 56.9 KiB | 46.1% |
| bench-sequence-20 | canvasnet | 45.37 ms | 18.40 MiB | 450×1931 | 66.0 KiB | 9.3% |
| bench-sequence-20 | chartforgex | 261 ms | 92.08 MiB | 960×3236 | 103.8 KiB | 3.2% |
| bench-sequence-20 | diagramma | 15.10 ms | 429.4 KiB | 450×1901 | 85.5 KiB | 10.8% |

#### Diagramma PNG cost split

Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.

| Input | Arrange | Rasterize | Scene to PNG | Encode (difference) | Encode share of source to PNG | Allocated arrange / scene to PNG | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 55.2 µs | 1.62 ms | 6.62 ms | 5.00 ms | 75% | 70.2 KiB / 170.8 KiB | 96×2615 | 45.5 KiB |
| bench-flow-10 | 28.8 µs | 489.1 µs | 3.19 ms | 2.70 ms | 84% | 42.2 KiB / 78.6 KiB | 168×958 | 17.7 KiB |
| bench-flow-200 | 547.4 µs | 9.75 ms | 59.78 ms | 50.03 ms | 83% | 816.9 KiB / 1.37 MiB | 168×18077 | 375.5 KiB |
| bench-flow-50 | 113.9 µs | 2.26 ms | 14.59 ms | 12.33 ms | 84% | 208.3 KiB / 344.2 KiB | 168×4562 | 89.8 KiB |
| bench-pie-10 | 10.0 µs | 1.75 ms | 7.11 ms | 5.36 ms | 75% | 23.2 KiB / 182.2 KiB | 564×450 | 56.9 KiB |
| bench-sequence-20 | 42.0 µs | 1.91 ms | 14.38 ms | 12.47 ms | 86% | 89.6 KiB / 339.8 KiB | 450×1901 | 85.5 KiB |

#### PNG cold start (.NET probes, fresh process per run)

| Engine | Mode | Input | Process to first PNG ms | First PNG ms | Warm PNG ms | Allocated per PNG | Peak working set cold / warm | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | jit | bench-flow-10 | 317.2 | 212.2 | 8.79 | 120.8 KiB | 45.14 MiB / 48.14 MiB | 168×958 | 17.7 KiB |
| diagramma | jit | bench-flow-50 | 340.0 | 254.1 | 29.06 | 552.4 KiB | 48.61 MiB / 63.25 MiB | 168×4562 | 89.8 KiB |
| diagramma | jit | bench-flow-200 | 484.2 | 379.9 | 72.90 | 2.17 MiB | 61.29 MiB / 107.28 MiB | 168×18077 | 375.5 KiB |
| diagramma | jit | bench-sequence-20 | 320.0 | 217.0 | 34.93 | 429.4 KiB | 47.52 MiB / 65.27 MiB | 450×1901 | 85.5 KiB |
| diagramma | jit | bench-class-20 | 348.1 | 261.0 | 20.65 | 241.0 KiB | 45.51 MiB / 52.90 MiB | 96×2615 | 45.5 KiB |
| diagramma | jit | bench-pie-10 | 268.2 | 182.8 | 19.24 | 205.5 KiB | 44.84 MiB / 50.61 MiB | 564×450 | 56.9 KiB |
| chartforgex | jit | bench-flow-10 | 672.0 | 593.2 | 49.01 | 12.72 MiB | 72.71 MiB / 102.09 MiB | 209×1266 | 19.5 KiB |
| chartforgex | jit | bench-flow-50 | 952.0 | 847.9 | 194.50 | 73.07 MiB | 134.82 MiB / 308.64 MiB | 209×5666 | 86.4 KiB |
| chartforgex | jit | bench-flow-200 | 2384.0 | 2294.1 | 498.31 | 518.91 MiB | 414.34 MiB / 662.09 MiB | 209×22166 | 348.2 KiB |
| chartforgex | jit | bench-sequence-20 | 758.2 | 675.9 | 246.93 | 92.14 MiB | 148.66 MiB / 394.98 MiB | 960×3236 | 103.8 KiB |
| chartforgex | jit | bench-class-20 | 1132.9 | 1046.7 | 204.37 | 75.08 MiB | 137.57 MiB / 307.36 MiB | 3487×126 | 13.8 KiB |
| chartforgex | jit | bench-pie-10 | 481.5 | 413.1 | 55.65 | 15.27 MiB | 70.98 MiB / 107.84 MiB | 820×460 | 36.7 KiB |
| canvasnet | jit | bench-flow-10 | 536.1 | 433.5 | 44.76 | 5.14 MiB | 58.97 MiB / 73.96 MiB | 137×1110 | 14.1 KiB |
| canvasnet | jit | bench-flow-50 | 714.9 | 588.4 | 224.13 | 19.48 MiB | 73.86 MiB / 151.45 MiB | 137×5270 | 70.4 KiB |
| canvasnet | jit | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | jit | bench-sequence-20 | 449.9 | 362.2 | 83.22 | 18.52 MiB | 69.41 MiB / 141.36 MiB | 450×1931 | 66.0 KiB |
| canvasnet | jit | bench-class-20 | 588.3 | 525.8 | 61.95 | 10.53 MiB | 66.81 MiB / 80.58 MiB | 101×2780 | 34.4 KiB |
| canvasnet | jit | bench-pie-10 | 387.5 | 318.3 | 41.06 | 6.02 MiB | 56.43 MiB / 68.95 MiB | 564×450 | 56.0 KiB |

#### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)

Memory is the resident size of the browser and its child processes after the renders, not a peak.

| Engine | Input | First PNG ms | Warm PNG ms | Browser memory | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-10 | 136 | 58.7 | 506.29 MiB | 168×956 | 15.1 KiB | 50.5% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-50 | 70 | 75.2 | 594.75 MiB | 168×4556 | 76.8 KiB | 49.2% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-200 | 187 | 170.1 | 744.61 MiB | 168×18056 | 319.5 KiB | 48.9% |
| mermaid13-chrome 13.0.0, element screenshot | bench-sequence-20 | 79 | 68.0 | 727.46 MiB | 450×1895 | 75.3 KiB | 10.0% |
| mermaid13-chrome 13.0.0, element screenshot | bench-class-20 | 74 | 62.3 | 778.76 MiB | 93×2612 | 36.5 KiB | 57.4% |
| mermaid13-chrome 13.0.0, element screenshot | bench-pie-10 | 62 | 59.4 | 805.30 MiB | 564×450 | 50.1 KiB | 46.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-10 | 990 | 922.1 | 537.72 MiB | 168×911 | 16.3 KiB | 14.5% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-50 | 1113 | 1275.0 | 562.63 MiB | 168×4311 | 81.1 KiB | 14.6% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-200 | 2058 | 2004.5 | 668.83 MiB | 168×17061 | 336.3 KiB | 14.7% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-sequence-20 | 478 | 512.8 | 385.33 MiB | 450×2057 | 96.4 KiB | 10.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-class-20 | 802 | 738.4 | 555.47 MiB | 94×2517 | 31.0 KiB | 53.3% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-pie-10 | 313 | 341.6 | 386.24 MiB | 564×450 | 53.4 KiB | 45.4% |

#### Draws the diagram

A PNG counts when at least 0.2% of its pixels are drawn (neither transparent nor the most common colour); an SVG when it contains at least 50% of the input's label words. A row that fails is not a render, however fast.

| Engine | PNG outputs that draw | SVG outputs with the labels | Failing |
| --- | ---: | ---: | ---: |
| canvasnet | 24/24 | – |  |
| chartforgex | 59/59 | 61/67 | architecture-small.svg (38% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), pie-large.svg (16% of labels), treemap-large.svg (1% of labels) |
| diagramma | 70/70 | 85/90 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels), info-small.svg (0% of labels), treemap-large.svg (1% of labels) |
| mermaid-cli | 6/6 | – |  |
| mermaid13-chrome | 6/6 | – |  |
| mermaider | – | 59/64 | architecture-small.svg (25% of labels), c4-large.svg (0% of labels), gantt-medium.svg (33% of labels), state-large.svg (0% of labels), treemap-large.svg (1% of labels) |
| meziantou | – | 59/62 | architecture-small.svg (25% of labels), gantt-medium.svg (33% of labels), gantt-small.svg (33% of labels) |

The label half of the guard is a floor with known blind spots: `architecture-small`, the gantt inputs,
`info-small` and `treemap-large` fail for every engine alike (port letters, dates and ids after a colon, a keyword,
a capped input), which is the heuristic's doing. A failure that only some engines have is the engine's:
Mermaider's `state-large` (none of the states' names in its SVG; Diagramma's has them), Mermaider's and
ChartForgeX's `c4-large`, ChartForgeX's `pie-large`.

### Leads for a PNG perf lane

From the split table (per input: time, allocation, PNG size):

1. **The encoder is 75–86% of source to PNG.** Scene to PNG minus rasterise: 2.7 ms for 168×958, 12.3 ms for
   168×4562, 50 ms for 168×18077 (3.0 megapixels, 375 KiB out). That is 15–17 ns per pixel on the flowcharts and
   the sequence, and 20–21 ns per pixel on `bench-class-20` and `bench-pie-10` (5.4 ms for 0.25 megapixels). The default is `PngCompression.Optimal` with the
   adaptive filter: measure `Fastest` and `Unfiltered` on these inputs, and the filter choice per row, first.
2. **Rasterising costs 17–175× the arrange.** 0.49 ms against 29 µs (`bench-flow-10`), 9.75 ms against 0.55 ms
   (`bench-flow-200`), 1.75 ms against 10 µs (`bench-pie-10`). These rasters are tall and narrow (168 wide, up to
   18077 high) and mostly background: 48% drawn on flowcharts, 11% on the sequence. Clearing and scanning rows
   nothing touches is the first thing to look for.
3. **Source to PNG is 110–740× the arrange it shares with SVG.** Source to PNG: 3.2 ms / 14.8 ms / 60 ms for Flow10/50/200, 15.1 ms
   for Sequence20, 7.0 ms for Class20, 7.4 ms for Pie10, where arrange is 10–547 µs.
4. **Allocation per PNG is 3–4.5× the file.** Scene to PNG allocates 78.6 KiB for a 17.7 KiB file, 344 KiB for
   89.8 KiB, 1.37 MiB for 375.5 KiB: the growing output buffer and the final copy (`RenderPng` returns a new
   array). `Render(scene, options, IBufferWriter<byte>)` into a pooled writer is the path to measure.
5. **Cold start.** Process to first PNG is 268–484 ms on JIT (the first PNG alone 183–380 ms), and the first 20
   PNGs in a process run 1.2–2.8× slower than the BenchmarkDotNet mean (8.8 ms against 3.2 ms on Flow10): the painter
   and the encoder are large methods that tier up late. Peak working set is 45–61 MiB cold and 107 MiB after 20
   PNGs of `bench-flow-200`. Native AOT is not measured here.
6. **Where Diagramma stands.** Against the other .NET PNG paths it is 2.6–25× faster and allocates 30–320× less
   (CanvasNet 9.5–45 ms and 5–19 MiB; ChartForgeX 26–543 ms and 13–519 MiB). Mermaid 13 through Chromium takes
   59–170 ms per PNG warm with a 0.5–0.8 GiB browser, mermaid-cli 0.3–2.0 s.
