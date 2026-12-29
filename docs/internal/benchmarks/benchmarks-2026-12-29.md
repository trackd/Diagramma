# Benchmarks, 2026-12-29: Diagramma against Mermaid 13 and other renderers

The tool is in `tools/benchmarks` (recipe: `tools/benchmarks/README.md`). Raw results stay in
`tools/benchmarks/.cache/results` and are not committed. This page holds the summary tables that `report.mjs` wrote.
The earlier page is `benchmarks-2026-12-22.md`; it also has the notes on the individual performance lanes.

## Which code was timed

- **Diagramma**: `aab1324aa` on main, SVG and PNG.
- **Every other engine**: the same versions as on 2026-12-22, built and timed again in this run, so they show how much
  the machine itself moved between the two runs.
- The corpus was rebuilt. All 236 support sources and 92 perf inputs are identical to those of 2026-12-22.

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

**Machine load.** One serial run, 00:45 to 02:15, with no build, test or other lane of this project running. Total CPU
was sampled every 15 s. The samples include the benchmark's own work, so they show the peaks, not a pure background:

| Stage | Time | CPU % average | CPU % highest |
| --- | --- | ---: | ---: |
| BenchmarkDotNet, SVG, `bench-*` | 00:45–00:52 | 27 | 98 |
| BenchmarkDotNet, SVG, per type | 00:52–00:57 | 34 | 99 |
| BenchmarkDotNet, PNG | 00:57–01:09 | 24 | 98 |
| JavaScript engines, first part | 01:09–01:22 | 37 | 58 |
| JavaScript engines, second part, native CLIs, .NET probes | 01:22–01:49 | 26 | 65 |
| Browser builds | 01:49–02:05 | 14 | 34 |
| PNG probes, browsers and CLIs | 02:06–02:15 | 27 | 42 |

The samples above 90 % are the first minute of each BenchmarkDotNet stage, when it builds its own runners. The machine
was not wholly idle: an Astro development server, the desktop app and its background processes stayed open, and a few
short read-only git commands ran during the .NET probes.

## Versions

| Engine | Version | Kind | Licence |
| --- | --- | --- | --- |
| Diagramma | `aab1324aa` | .NET, native | project |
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

- **PNG.** Source to PNG file bytes at scale 1. BenchmarkDotNet ran with at most 20 iterations. The probes take the
  median of 7 fresh processes after one discarded, then 20 warm PNGs in one process; the browser rows 5 batches; the
  native CLIs 7 processes after one discarded. Engines choose their own canvas, so each row gives its pixel size.

## Results in short

- **Support** is unchanged for every engine, cell by cell. Diagramma renders exactly what Mermaid 13 renders on this
  corpus: 229 of 236, rejecting all 5 invalid probes. The two sources that fail in both use syntax Mermaid 13 rejects.
- **Warm .NET speed (SVG).** Diagramma has the lowest mean on 15 of the 19 inputs (on `flowchart-large` it is the only
  engine that renders; `class-medium` and `bench-pie-10` are ties within the error).
  - Meziantou's mean is lower on `er-medium`, `flowchart-medium` and `sequence-medium`, within Diagramma's error there.
  - Mermaider is faster on `state-large` (6.02 against 21.7 ms), but its SVG for it has none of the state labels.
- **Against 2026-12-22, warm SVG.** Diagramma's earlier figures are those of `130fddc5`:

  | Input | ms before | ms now | KiB before | KiB now | Other engines' ms |
  | --- | ---: | ---: | ---: | ---: | --- |
  | pie-medium | 0.05 | 0.02 | 64.5 | 16.2 | −9 % to −1 % |
  | bench-pie-10 | 0.04 | 0.03 | 68.8 | 38.2 | −3 % to +18 % |
  | bench-class-20 | 0.09 | 0.09 | 145 | 99.7 | −7 % to +42 % |
  | bench-flow-50 | 0.21 | 0.23 | 282 | 255 | −6 % to +7 % |
  | bench-flow-200 | 0.85 | 1.00 | 1110 | 1008 | −25 % to +8 % |
  | bench-sequence-20 | 0.08 | 0.10 | 131 | 122 | −3 % to +15 % |
  | class-large | 16.2 | 16.3 | 18434 | 14772 | +10 % |
  | flowchart-large | 22.8 | 25.7 | 35458 | 30038 | – |
  | sequence-large | 7.49 | 9.21 ±1.96 | 9414 | 9149 | −6 % |
  | state-large | 19.8 | 21.7 | 24056 | 21275 | +6 % |

  - **Allocation is lower on all 19 inputs**, by 2 % to 75 %. It does not depend on the machine's load.
  - **Pie charts are faster.** `pie-medium` takes about a third of the time.
  - **Large flowcharts are somewhat slower**: `bench-flow-200` by about 18 %, where Mermaider and Meziantou moved by
    2 % and 8 % and ChartForgeX fell by 25 %. That is more than its error, so part of it is probably real. The cause was
    not looked for. The other rises are within the errors or the drift of the other engines.
- **Against Mermaid 13 in Chrome (SVG).** Warm, Diagramma (.NET JIT) is faster on all 18 inputs that both ran, now
  `state-large` too (21.7 against 36.6 ms; `bench-flow-200` 1.00 against 2.01 ms). The two figures come from different
  harnesses, so read them as ratios.
- **Cold start and memory (SVG).**
  - Native AOT reaches the first SVG in 25–31 ms on the small inputs with a peak working set of 11–13 MiB. It is the
    first .NET engine there on every input but `state-large`. On 2026-12-22 it was 41–51 ms, but every other engine's
    AOT start fell by a similar amount, so most of that is the machine.
  - The large inputs peak lower: `state-large` 73.6 → 46.4 MiB, `flowchart-large` 61.5 → 47.9 MiB.
  - JIT reaches the first SVG of `bench-flow-10` in 296 ms (354 before) with 34.6 MiB (40.6 before). Meziantou, and on
    the simpler types Mermaider, are still sooner on many inputs.
- **Size and browser builds.** Diagramma has grown with the features added since 2026-12-22 (brotli KiB): JIT 1267 →
  1694, Native AOT 4124 → 5038, NetWasm 2303 → 2996, interpreted `browser-wasm` 2728 → 3128.
  - NetWasm takes 0.60 / 4.80 ms for Flow10 / Flow200 (0.50 / 4.10 before). Mermaid 13 takes 0.42 / 1.96 ms, so in the
    browser Mermaid 13 is still faster and smaller (724 KiB).
  - The interpreted build takes 24.9 ms for Flow200 (17.8 before), while Mermaider's and Meziantou's moved by −5 % and
    +6 %, so that build did get slower.
- **PNG.** Diagramma is the fastest .NET engine on every input: 2.06–48.1 ms warm, against 12.2–51.3 ms for CanvasNet
  and 25.8–609 ms for ChartForgeX, with 30 to 320 times less allocation.
  - Native AOT goes from process start to the first PNG in 28–76 ms; CanvasNet 46–104 ms, ChartForgeX 108–924 ms,
    merman 47–175 ms, mmdr 90–513 ms. go-mermaid (24–145 ms) is a few ms sooner on four of the six inputs; Diagramma
    is sooner on `bench-flow-50` and `bench-flow-200`.
  - Mermaid 13 in a warm Chrome takes 58–159 ms per PNG.
  - Diagramma's files are still among the largest: Chrome's are 0.54–0.76 times the size for about the same picture.
  - The earlier PNG run (2026-12-23, `1ffc33f8`) was made on a machine at about 65 % load. Diagramma's means are 18–33 %
    lower now, but ChartForgeX's are 21–28 % lower too, so this is not evidence of a faster PNG path. Allocation per PNG
    is about the same under JIT.

## Caveats

- Fidelity is not judged. A faster engine that draws less looks better than it is. Compare with the per-type support
  table and the `tools/mermaid-comparison` work. "Draws the diagram" at the end is only a floor.
- The per-type BenchmarkDotNet rows use 7 iterations. Their 99.9 % intervals are wide on inputs below 0.1 ms, in places
  as wide as the figure itself, so small differences there mean nothing.
- A figure from this page and one from the 2026-12-22 page come from different nights. Use the other engines' rows as
  the measure of drift.
- mermaid-cli hung on `flowchart-large`, as last time. Its own process was ended after 7 minutes without output, so all
  of its large inputs show as errors; those after `flowchart-large` failed because of that stop.
- merman stops at its `native_font_measurements` cap (16,384) on four large inputs in its WASI build. Mermaider and
  Meziantou reject some large inputs by their own limits. CanvasNet refuses rasters over 8,192 px a side, as on
  `bench-flow-200`.
- merman's PNGs of `bench-flow-50` and `bench-flow-200` are at most 4,096 px high: scaled-down pictures, not like for
  like.
- Browser memory is the JS heap only; WebAssembly linear memory is not in it. JIT payload is framework-dependent, so
  the shared runtime is not counted.
- Cold-start and browser numbers include each engine's own dependencies (for example, SkiaSharp for CanvasNet).
- `browser-wasm` AOT was skipped: it needs the wasm-tools workload, a machine-wide install behind elevation.
- In "Draws the diagram", Diagramma's five failing SVG rows are the same as before. The check counts label words, and
  the other engines fail most of the same inputs.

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

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 0.09 ±0.01 | 0.58 ±0.15 | 0.25 ±0.00 | 64.9 ±8.36 | 39.4 ±3.97 |
| bench-flow-10 | 0.04 ±0.00 | 0.28 ±0.01 | 0.13 ±0.00 | 3.06 ±0.64 | 8.44 ±0.16 |
| bench-flow-200 | 1.00 ±0.02 | 6.48 ±0.31 | 3.22 ±0.32 | 144 ±13.5 | – |
| bench-flow-50 | 0.23 ±0.00 | 1.17 ±0.03 | 0.61 ±0.04 | 16.1 ±0.31 | 50.2 ±5.96 |
| bench-pie-10 | 0.03 ±0.00 | 0.27 ±0.02 | 0.03 ±0.00 | 2.73 ±0.50 | 18.0 ±0.69 |
| bench-sequence-20 | 0.10 ±0.00 | 0.52 ±0.04 | 0.13 ±0.01 | 2.69 ±0.47 | 16.6 ±0.64 |
| class-large | 16.3 ±1.24 | 330 ±29.7 | – | – | – |
| class-medium | 0.10 ±0.10 | 0.89 ±0.49 | 0.10 ±0.03 | – | – |
| er-medium | 0.09 ±0.10 | 0.66 ±0.41 | 0.07 ±0.04 | – | – |
| flowchart-large | 25.7 ±2.71 | – | – | – | – |
| flowchart-medium | 0.09 ±0.09 | 0.66 ±0.35 | 0.07 ±0.04 | – | – |
| gantt-medium | 0.04 ±0.01 | 0.16 ±0.08 | 0.06 ±0.06 | – | – |
| mindmap-medium | 0.03 ±0.00 | 0.23 ±0.06 | 0.03 ±0.01 | – | – |
| pie-medium | 0.02 ±0.00 | 0.09 ±0.07 | 0.02 ±0.00 | – | – |
| sequence-large | 9.21 ±1.96 | 50.8 ±15.8 | – | – | – |
| sequence-medium | 0.09 ±0.07 | 0.26 ±0.09 | 0.04 ±0.00 | – | – |
| state-large | 21.7 ±0.94 | 6.02 ±0.06 | – | – | – |
| state-small | 0.03 ±0.03 | 0.42 ±0.31 | 0.06 ±0.03 | – | – |
| xychart-medium | 0.04 ±0.02 | 0.11 ±0.10 | 0.05 ±0.00 | – | – |

Managed allocation, KiB per render:

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 99.7 | 594 | 650 | 40824 | 9187 |
| bench-flow-10 | 55.4 | 332 | 353 | 3320 | 4428 |
| bench-flow-200 | 1008 | 5500 | 6428 | 260435 | – |
| bench-flow-50 | 255 | 1282 | 1637 | 25492 | 16199 |
| bench-pie-10 | 38.2 | 231 | 65.5 | 3029 | 4602 |
| bench-sequence-20 | 122 | 420 | 226 | 3454 | 14680 |
| class-large | 14772 | 83026 | – | – | – |
| class-medium | 40.3 | 258 | 148 | – | – |
| er-medium | 36.6 | 465 | 113 | – | – |
| flowchart-large | 30038 | – | – | – | – |
| flowchart-medium | 29.0 | 183 | 109 | – | – |
| gantt-medium | 34.9 | 121 | 66.1 | – | – |
| mindmap-medium | 32.7 | 133 | 53.6 | – | – |
| pie-medium | 16.2 | 86.2 | 35.0 | – | – |
| sequence-large | 9149 | 40540 | – | – | – |
| sequence-medium | 34.6 | 151 | 71.1 | – | – |
| state-large | 21275 | 1082 | – | – | – |
| state-small | 21.1 | 167 | 134 | – | – |
| xychart-medium | 32.6 | 105 | 73.7 | – | – |

### JavaScript per-render time and heap

Median of 5 batch means in ms (± 95% CI over batches), measured inside the runtime (inside the page for Chrome). mermaid-cli is timed end to end per call (it opens a page per render). E: error or timeout.

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 0.62 ±0.32 | 0.42 ±0.31 | 731 ±42.1 | 0.51 ±0.39 | 10.3 ±3.63 | 8.11 ±0.24 |
| bench-flow-50 | 0.99 ±0.20 | 0.73 ±0.12 | 1078 ±112 | 1.82 ±0.41 | 25.9 ±5.56 | 18.8 ±1.61 |
| bench-flow-200 | 2.44 ±0.51 | 2.01 ±0.48 | 1655 ±73.2 | 3.31 ±1.15 | 78.4 ±15.6 | 65.5 ±3.69 |
| bench-sequence-20 | 0.48 ±0.21 | 0.43 ±0.25 | 461 ±33.5 | 0.24 ±0.14 | 0.26 ±0.06 | 44.7 ±2.70 |
| bench-class-20 | 0.45 ±0.40 | 0.41 ±0.27 | 977 ±43.1 | 0.53 ±0.27 | 7.97 ±2.60 | 19.0 ±0.85 |
| bench-pie-10 | 0.17 ±0.09 | 0.15 ±0.07 | 515 ±33.6 | 0.08 ±0.05 | E | 2.84 ±0.22 |
| class-medium | 0.44 ±0.18 | 0.41 ±0.18 | 834 ±73.4 | 0.30 ±0.11 | 3.88 ±0.61 | 6.63 ±0.26 |
| er-medium | 0.25 ±0.08 | 0.26 ±0.08 | 794 ±90.7 | 0.27 ±0.11 | 3.93 ±0.31 | 3.95 ±0.48 |
| flowchart-medium | 0.32 ±0.09 | 0.23 ±0.09 | 789 ±51.4 | 0.31 ±0.10 | 5.47 ±0.79 | 2.70 ±0.31 |
| gantt-medium | 0.31 ±0.06 | 0.28 ±0.08 | 362 ±37.9 | 0.16 ±0.09 | E | 1.96 ±0.12 |
| mindmap-medium | 0.22 ±0.08 | 0.20 ±0.06 | 483 ±26.3 | 0.11 ±0.04 | E | 3.84 ±0.46 |
| pie-medium | 0.12 ±0.02 | 0.07 ±0.03 | 447 ±56.4 | 0.06 ±0.00 | E | 1.05 ±0.13 |
| sequence-medium | 0.33 ±0.06 | 0.22 ±0.12 | 422 ±42.0 | 0.18 ±0.03 | E | 6.60 ±0.15 |
| state-small | 0.28 ±0.10 | 0.20 ±0.07 | 739 ±41.5 | 0.25 ±0.05 | 4.66 ±0.61 | 1.78 ±0.12 |
| flowchart-large | 68.7 ±11.3 | 37.6 ±3.32 | E | 44.9 ±7.39 | E | E |
| class-large | 58.2 ±4.96 | 41.3 ±2.59 | E | 20.2 ±2.10 | E | E |
| state-large | 60.5 ±8.80 | 36.6 ±6.06 | E | 38.4 ±7.02 | E | E |
| sequence-large | 26.9 ±5.94 | 27.4 ±2.16 | E | 12.7 ±1.63 | E | E |
| pie-large | 0.37 ±0.07 | 0.34 ±0.10 | E | 0.24 ±0.15 | E | 7.15 ±0.64 |

V8 sampled allocation, KiB per render (4 KiB sampling interval, collected objects included, DOM and native memory excluded; not comparable with .NET managed allocation):

| Input | mermaid13-node | mermaid13-chrome | mermaid-cli | pele | beautiful-mermaid | merman-wasi |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 273 | 157 | 92578 | 227 | 2347 | 57.4 |
| bench-flow-50 | 1019 | 544 | 92503 | 974 | 9917 | 98.6 |
| bench-flow-200 | 3050 | 1703 | 93137 | 3058 | 38226 | 304 |
| bench-sequence-20 | 568 | 330 | 44364 | 157 | 217 | 42.1 |
| bench-class-20 | 602 | 329 | 92111 | 346 | 3573 | 78.3 |
| bench-pie-10 | 151 | 73.2 | 55482 | 65.6 | E | 9.65 |
| class-medium | 252 | 130 | 92340 | 175 | 1194 | 31.9 |
| er-medium | 176 | 111 | 91458 | 94.1 | 1129 | 21.2 |
| flowchart-medium | 171 | 82.2 | 92511 | 124 | 1315 | 37.1 |
| gantt-medium | 153 | 90.6 | 39772 | 62.1 | E | 11.1 |
| mindmap-medium | 144 | 67.0 | 54881 | 46.2 | E | 38.1 |
| pie-medium | 55.2 | 23.7 | 55381 | 27.7 | E | 11.7 |
| sequence-medium | 147 | 78.2 | 41185 | 61.6 | E | 30.9 |
| state-small | 142 | 62.5 | 91693 | 120 | 1139 | 26.9 |
| flowchart-large | 60177 | 28569 | E | 39997 | E | E |
| class-large | 54387 | 31154 | E | 20305 | E | E |
| state-large | 67739 | 33141 | E | 44803 | E | E |
| sequence-large | 32856 | 19537 | E | 12478 | E | E |
| pie-large | 335 | 200 | E | 164 | E | 17.2 |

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
| bench-flow-10 | 23.0 ±0.84 | 90.1 ±4.01 | 85.4 | 15.9 ±0.79 | 1.20 | 13.8 | 8.02 | 8.49 |
| bench-flow-50 | 25.6 ±2.53 | 198 ±12.6 | 183 | 17.6 ±1.01 | 8.48 | 13.9 | 8.18 | 8.79 |
| bench-flow-200 | 25.6 ±1.16 | 337 ±8.64 | 313 | 20.5 ±0.78 | 11.4 | 14.0 | 8.45 | 9.94 |
| bench-sequence-20 | 23.4 ±1.02 | 20.9 ±1.03 | 13.6 | 16.4 ±1.19 | 7.14 | 12.3 | 6.25 | 8.39 |
| bench-class-20 | 21.3 ±0.97 | 19.9 ±0.58 | 9.38 | 18.1 ±0.61 | 1.15 | 14.2 | 6.89 | 8.46 |
| bench-pie-10 | 19.4 ±0.81 | 12.1 ±0.93 | 1.01 | 17.4 ±0.88 | 0.92 | 11.9 | 6.18 | 8.31 |
| class-medium | 19.9 ±0.56 | 15.0 ±1.74 | 2.70 | E |  | 14.6 | 6.93 |  |
| er-medium | 19.7 ±0.73 | 17.4 ±1.59 | 6.90 | 17.9 ±0.95 | 1.32 | 14.0 | 6.86 | 8.36 |
| flowchart-medium | 19.9 ±0.37 | 41.1 ±3.14 | 34.6 | 18.3 ±0.85 | 1.39 | 14.8 | 8.19 | 8.45 |
| gantt-medium | 20.8 ±1.65 | 13.9 ±0.66 | 1.28 | E |  | 12.9 | 6.16 |  |
| mindmap-medium | 23.7 ±1.95 | 12.9 ±1.33 | 1.31 | 16.3 ±1.14 | 1.19 | 13.1 | 6.27 | 8.29 |
| pie-medium | 23.5 ±0.64 | 12.8 ±0.29 | 1.20 | 14.4 ±0.78 | 1.05 | 12.4 | 6.13 | 8.27 |
| sequence-medium | 23.6 ±1.77 | 13.0 ±1.00 | 1.69 | 15.2 ±0.65 | 1.01 | 13.5 | 6.28 | 8.33 |
| state-small | 23.1 ±1.62 | 13.1 ±0.86 | 1.59 | 14.3 ±0.51 | 1.11 | 13.9 | 6.82 | 8.30 |
| flowchart-large | 143 ±9.14 | 386 ±27.6 | 373 | 56.9 ±3.46 | 34.7 | 40.2 | 24.5 | 24.1 |
| class-large | 182 ±13.0 | 2451 ±92.2 | 2726 | 95.8 ±4.03 | 81.1 | 43.6 | 15.7 | 19.6 |
| state-large | 293 ±13.9 | 25.0 ±0.61 | 11.3 | 316 ±21.3 | 264 | 57.6 | 6.13 | 24.4 |
| sequence-large | 72.6 ±2.36 | 57097 ±1281 | 53219 | 24.2 ±1.01 | 9.64 | 22.0 | 13.2 | 15.0 |
| pie-large | 23.3 ±1.69 | 12.6 ±0.73 | 1.36 | 13.9 ±0.42 | 0.96 | 11.8 | 6.13 | 8.34 |

### .NET cold start, JIT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 296 ±17.1 / 0.30 / 34.6 | 471 ±18.7 / 1.46 / 40.1 | 292 ±14.8 / 0.69 / 40.7 | 739 ±47.2 / 10.2 / 57.6 | 587 ±34.4 / 43.3 / 48.4 |
| bench-flow-50 | 308 ±16.0 / 1.28 / 34.9 | 445 ±76.0 / 5.41 / 41.1 | 315 ±8.63 / 3.08 / 42.0 | 763 ±32.0 / 88.5 / 73.0 | 843 ±30.2 / 83.2 / 58.1 |
| bench-flow-200 | 332 ±30.5 / 4.64 / 35.9 | 497 ±38.3 / 39.2 / 45.0 | 327 ±7.60 / 12.4 / 48.4 | 1469 ±21.0 / 243 / 100.0 | E |
| bench-sequence-20 | 241 ±10.9 / 0.60 / 32.9 | 281 ±8.77 / 2.05 / 36.5 | 246 ±7.22 / 0.72 / 39.1 | 465 ±16.7 / 8.76 / 54.0 | 517 ±9.24 / 68.0 / 52.7 |
| bench-class-20 | 322 ±14.0 / 0.57 / 35.2 | 384 ±25.4 / 1.73 / 40.0 | 317 ±7.67 / 1.05 / 40.8 | 870 ±21.6 / 80.5 / 66.6 | 764 ±28.3 / 60.2 / 55.3 |
| bench-pie-10 | 246 ±24.1 / 0.18 / 32.9 | 189 ±2.94 / 0.86 / 34.5 | 274 ±21.7 / 0.20 / 39.6 | 496 ±33.1 / 10.8 / 54.2 | 482 ±14.7 / 41.6 / 45.0 |
| class-medium | 337 ±12.3 / 0.44 / 35.7 | 387 ±6.44 / 0.89 / 40.3 | 315 ±14.5 / 0.38 / 40.6 | 790 ±65.1 / 61.3 / 58.7 | 611 ±13.7 / 42.3 / 49.8 |
| er-medium | 384 ±6.37 / 0.24 / 35.4 | 285 ±8.05 / 1.36 / 36.8 | 280 ±10.5 / 0.28 / 40.1 | 710 ±47.8 / 34.5 / 57.1 | 557 ±19.6 / 31.2 / 47.2 |
| flowchart-medium | 300 ±6.02 / 0.20 / 34.6 | 396 ±32.8 / 0.63 / 40.3 | 295 ±8.05 / 0.27 / 40.4 | 760 ±37.7 / 6.07 / 55.9 | 588 ±38.8 / 22.4 / 46.6 |
| gantt-medium | 321 ±9.64 / 0.20 / 40.4 | 193 ±19.0 / 0.59 / 34.6 | 264 ±10.1 / 0.23 / 40.6 | 580 ±32.1 / 3.41 / 52.8 | 473 ±12.2 / 39.7 / 47.6 |
| mindmap-medium | 343 ±10.5 / 0.19 / 40.2 | 215 ±7.58 / 0.43 / 34.7 | 244 ±10.8 / 0.17 / 39.9 | 785 ±24.7 / 27.7 / 58.9 | 467 ±20.5 / 26.0 / 46.5 |
| pie-medium | 281 ±19.8 / 0.11 / 39.1 | 210 ±15.4 / 0.29 / 34.3 | 272 ±13.9 / 0.13 / 40.8 | 468 ±43.8 / 3.56 / 52.5 | 455 ±11.5 / 30.7 / 43.8 |
| sequence-medium | 357 ±9.59 / 0.35 / 40.0 | 273 ±14.2 / 0.58 / 36.2 | 257 ±3.30 / 0.24 / 40.5 | 536 ±58.6 / 2.79 / 53.1 | 425 ±9.87 / 31.1 / 46.1 |
| state-small | 365 ±20.6 / 0.17 / 35.4 | 398 ±24.5 / 0.71 / 39.8 | 289 ±9.60 / 0.30 / 40.3 | 597 ±14.5 / 6.08 / 56.6 | 489 ±12.1 / 14.9 / 46.8 |
| flowchart-large | 610 ±48.2 / 65.4 / 77.3 | E | E | E | E |
| class-large | 474 ±14.8 / 52.4 / 65.0 | 989 ±60.3 / 373 / 82.8 | E | 3328 ±75.7 / 1072 / 254 | E |
| state-large | 718 ±68.1 / 75.3 / 77.3 | 277 ±23.3 / 18.5 / 38.6 | E | E | E |
| sequence-large | 358 ±35.0 / 38.5 / 54.5 | 422 ±32.4 / 82.4 / 63.9 | E | 1719 ±61.8 / 329 / 128 | E |
| pie-large | 223 ±8.49 / 0.48 / 32.9 | 210 ±19.4 / 2.28 / 34.8 | 262 ±4.54 / 0.41 / 39.8 | 457 ±12.0 / 15.7 / 53.9 | 519 ±22.0 / 50.0 / 47.7 |

### .NET cold start, Native AOT

Each cell: ms from process creation to the first SVG (runtime start-up and the first render; median ± 95% CI over 7 fresh processes) / warm ms per render (median of 20 in one process) / peak working set MiB of the cold process. E: the engine rejects the input.

| Input | diagramma | mermaider | meziantou | chartforgex | canvasnet |
| --- | ---: | ---: | ---: | ---: | ---: |
| bench-flow-10 | 25.2 ±0.77 / 0.09 / 11.8 | 33.4 ±1.14 / 0.70 / 15.0 | 31.9 ±1.23 / 0.30 / 15.6 | 83.0 ±2.13 / 4.33 / 30.7 | 41.6 ±1.86 / 12.9 / 20.1 |
| bench-flow-50 | 29.4 ±1.15 / 0.35 / 12.1 | 35.5 ±1.57 / 2.10 / 16.0 | 32.5 ±1.54 / 1.31 / 17.1 | 116 ±5.91 / 31.4 / 41.0 | 89.7 ±2.01 / 70.2 / 29.1 |
| bench-flow-200 | 27.2 ±0.65 / 1.33 / 13.1 | 45.1 ±2.07 / 11.0 / 19.9 | 40.0 ±0.72 / 4.44 / 23.9 | 368 ±42.3 / 277 / 73.1 | E |
| bench-sequence-20 | 25.3 ±1.11 / 0.24 / 11.5 | 32.9 ±1.33 / 0.99 / 13.7 | 31.5 ±1.32 / 0.37 / 15.2 | 90.2 ±13.3 / 4.11 / 28.7 | 63.9 ±2.52 / 30.1 / 26.5 |
| bench-class-20 | 27.4 ±0.41 / 0.23 / 11.9 | 31.2 ±1.46 / 0.97 / 15.2 | 31.8 ±1.12 / 0.40 / 15.9 | 192 ±5.90 / 133 / 34.8 | 95.2 ±4.12 / 53.6 / 26.8 |
| bench-pie-10 | 29.6 ±1.31 / 0.08 / 11.5 | 32.4 ±1.26 / 0.59 / 13.4 | 34.5 ±3.11 / 0.07 / 15.1 | 90.1 ±3.78 / 4.44 / 28.8 | 65.8 ±2.49 / 31.3 / 19.1 |
| class-medium | 29.4 ±1.46 / 0.09 / 12.0 | 33.5 ±1.18 / 0.62 / 15.0 | 30.7 ±1.21 / 0.19 / 15.4 | 108 ±4.48 / 27.8 / 31.1 | 53.6 ±2.62 / 17.7 / 21.4 |
| er-medium | 31.0 ±1.38 / 0.10 / 12.1 | 32.4 ±1.41 / 0.67 / 14.3 | 33.7 ±1.37 / 0.13 / 15.3 | 87.6 ±2.97 / 15.7 / 30.5 | 44.7 ±0.68 / 10.5 / 18.9 |
| flowchart-medium | 27.7 ±1.29 / 0.09 / 11.8 | 34.3 ±1.26 / 0.35 / 14.8 | 30.8 ±1.73 / 0.17 / 15.4 | 81.3 ±7.12 / 2.00 / 29.0 | 38.6 ±2.23 / 7.22 / 18.3 |
| gantt-medium | 29.9 ±2.56 / 0.07 / 12.4 | 35.4 ±1.67 / 0.29 / 13.3 | 30.9 ±0.64 / 0.09 / 15.3 | 71.4 ±2.25 / 0.78 / 26.8 | 49.7 ±1.53 / 13.1 / 20.6 |
| mindmap-medium | 28.1 ±1.15 / 0.05 / 12.6 | 34.3 ±1.51 / 0.24 / 13.2 | 30.7 ±1.26 / 0.06 / 15.1 | 82.1 ±3.09 / 7.60 / 32.4 | 41.7 ±0.87 / 6.45 / 19.3 |
| pie-medium | 28.7 ±0.73 / 0.04 / 11.9 | 33.1 ±1.69 / 0.13 / 13.1 | 30.8 ±0.40 / 0.05 / 15.2 | 71.3 ±1.60 / 1.13 / 26.8 | 47.1 ±1.78 / 19.3 / 17.8 |
| sequence-medium | 27.5 ±1.39 / 0.08 / 12.5 | 35.3 ±2.25 / 0.27 / 13.5 | 35.7 ±2.20 / 0.10 / 15.3 | 71.4 ±1.88 / 1.23 / 26.9 | 38.0 ±2.59 / 7.62 / 19.4 |
| state-small | 29.3 ±0.97 / 0.05 / 12.0 | 32.6 ±0.73 / 0.30 / 14.7 | 35.6 ±0.79 / 0.19 / 15.4 | 78.1 ±3.39 / 2.57 / 30.4 | 32.5 ±0.77 / 4.48 / 18.3 |
| flowchart-large | 72.5 ±3.22 / 34.1 / 47.9 | E | E | E | E |
| class-large | 60.4 ±2.17 / 23.1 / 35.8 | 658 ±17.7 / 574 / 59.9 | E | 1176 ±24.5 / 1163 / 214 | E |
| state-large | 75.9 ±3.08 / 35.8 / 46.4 | 36.2 ±1.13 / 7.99 / 15.0 | E | E | E |
| sequence-large | 42.8 ±2.32 / 12.4 / 23.7 | 99.8 ±3.29 / 64.6 / 40.2 | E | 494 ±20.7 / 388 / 94.1 | E |
| pie-large | 28.1 ±1.02 / 0.13 / 11.4 | 28.6 ±1.44 / 1.03 / 13.7 | 37.2 ±0.93 / 0.16 / 15.3 | 77.6 ±4.65 / 5.69 / 28.5 | 72.5 ±7.39 / 35.1 / 21.8 |

### Build modes: payload, start-up, render time, memory

Payload: brotli (q11) / gzip (-9) KiB of what ships: the published directory for JIT (framework-dependent, so the shared runtime is not counted) and Native AOT; the files the page fetched for the browser builds. Start-up: JIT/AOT, ms from process creation to the first SVG of Flow10; browser, ms from navigation to ready with a cold cache (median of 5). Render: warm ms per render, Flow10 / Flow200. Memory: JIT/AOT, peak working set MiB of the Flow10 cold process; browser, JS heap MiB after the renders (WebAssembly linear memory is not in it).

| Engine | Mode | Payload KiB br / gz | Start-up ms | Render ms Flow10 / Flow200 | Memory MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| diagramma | JIT | 1694 / 2112 | 296 | 0.30 / 4.64 | 34.6 |
| diagramma | Native AOT | 5038 / 6658 | 25.2 | 0.09 / 1.33 | 11.8 |
| diagramma | browser-wasm, interpreted | 3128 / 3826 | 192 | 5.29 / 24.9 | 11.4 |
| diagramma | NetWasm 0.17.1 | 2996 / 4244 | 220 | 0.60 / 4.80 | 10.3 |
| diagramma | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| mermaider | JIT | 528 / 667 | 471 | 1.46 / 39.2 | 40.1 |
| mermaider | Native AOT | 4177 / 5587 | 33.4 | 0.70 / 11.0 | 15.0 |
| mermaider | browser-wasm, interpreted | 2369 / 2895 | 158 | 20.9 / 146 | 7.39 |
| mermaider | NetWasm 0.17.1 | 1467 / 2157 | 257 | 7.90 / 94.7 | 17.9 |
| mermaider | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| meziantou | JIT | 3077 / 3556 | 292 | 0.69 / 12.4 | 40.7 |
| meziantou | Native AOT | 2547 / 3331 | 31.9 | 0.30 / 4.44 | 15.6 |
| meziantou | browser-wasm, interpreted | 3015 / 3478 | 156 | 9.94 / 53.4 | 9.17 |
| meziantou | NetWasm 0.17.1 | 1155 / 1626 | 195 | 1.20 / 11.8 | 7.84 |
| meziantou | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| chartforgex | JIT | 2806 / 3418 | 739 | 10.2 / 243 | 57.6 |
| chartforgex | Native AOT | 8934 / 12023 | 83.0 | 4.33 / 277 | 30.7 |
| chartforgex | browser-wasm, interpreted | 4190 / 5054 | 193 | 129 / 2845 | 7.92 |
| chartforgex | NetWasm 0.17.1 | 4604 / 6888 | 569 | 15.9 / 542 | 10.2 |
| chartforgex | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| canvasnet | JIT | 3713 / 5253 | 587 | 43.3 / E | 48.4 |
| canvasnet | Native AOT | 5403 / 7613 | 41.6 | 12.9 / E | 20.1 |
| canvasnet | browser-wasm, interpreted | 4764 / 6495 | 179 | 199 / E | 8.40 |
| canvasnet | NetWasm 0.17.1 | 3819 / 5599 | 337 | 21.2 / E | 9.27 |
| canvasnet | browser-wasm, AOT |  | skipped: wasm-tools workload not installed (needs elevation) |  |  |
| Mermaid 13.0.0 | mermaid.min.js in Chrome | 724 / 921 | 107 | 0.42 / 1.96 |  |
| merman 0.13.1 | WASI module (Node host; no browser build) | 6110 / 8851 |  | see the JS table (merman-wasi) |  |

Browser-build renders per input (warm ms per render, inside the page):

| Build | bench-flow-10 | bench-flow-200 | bench-sequence-20 | bench-class-20 | bench-pie-10 |
| --- | ---: | ---: | ---: | ---: | ---: |
| mermaid13 (mermaid.min.js) | 0.42 | 1.96 | 0.36 | 0.37 | 0.14 |
| NetWasm 0.17.1 canvasnet | 21.2 | E | 39.1 | 55.8 | 31.2 |
| NetWasm 0.17.1 chartforgex | 15.9 | 542 | 12.8 | 235 | 10.1 |
| NetWasm 0.17.1 diagramma | 0.60 | 4.80 | 0.80 | 0.90 | 0.30 |
| NetWasm 0.17.1 mermaider | 7.90 | 94.7 | 9.00 | 6.60 | 3.00 |
| NetWasm 0.17.1 meziantou | 1.20 | 11.8 | 0.70 | 1.00 | 0.20 |
| wasm-interp-canvasnet | 199 | E | 377 | 574 | 328 |
| wasm-interp-chartforgex | 129 | 2845 | 63.5 | 1228 | 71.2 |
| wasm-interp-diagramma | 5.29 | 24.9 | 3.89 | 3.90 | 1.51 |
| wasm-interp-mermaider | 20.9 | 146 | 10.9 | 10.8 | 5.07 |
| wasm-interp-meziantou | 9.94 | 53.4 | 4.24 | 5.67 | 1.98 |

### PNG warm throughput (.NET, BenchmarkDotNet, source to PNG bytes)

Mean per PNG and managed bytes allocated per PNG; then the image each engine made of it. Engines pick their own canvas, so read the pixel size with the time.

| Input | Engine | Mean | Allocated | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | canvasnet | 44.06 ms | 10.42 MiB | 101×2780 | 36.0 KiB | 53.9% |
| bench-class-20 | chartforgex | 135 ms | 74.85 MiB | 3487×126 | 14.9 KiB | 21.3% |
| bench-class-20 | diagramma | 5.18 ms | 238.2 KiB | 93×2615 | 42.4 KiB | 57.8% |
| bench-flow-10 | canvasnet | 12.22 ms | 5.01 MiB | 137×1110 | 15.2 KiB | 46.9% |
| bench-flow-10 | chartforgex | 25.84 ms | 12.59 MiB | 209×1266 | 20.0 KiB | 39.6% |
| bench-flow-10 | diagramma | 2.06 ms | 122.9 KiB | 168×958 | 17.3 KiB | 51.0% |
| bench-flow-200 | canvasnet |  |  |  |  |  |
| bench-flow-200 | chartforgex | 609 ms | 519.59 MiB | 209×22166 | 358.5 KiB | 41.1% |
| bench-flow-200 | diagramma | 48.12 ms | 2.16 MiB | 168×18077 | 368.1 KiB | 49.6% |
| bench-flow-50 | canvasnet | 51.32 ms | 19.36 MiB | 137×5270 | 75.2 KiB | 48.4% |
| bench-flow-50 | chartforgex | 124 ms | 72.03 MiB | 209×5666 | 89.3 KiB | 40.8% |
| bench-flow-50 | diagramma | 10.24 ms | 548.5 KiB | 168×4562 | 87.8 KiB | 49.8% |
| bench-pie-10 | canvasnet | 21.18 ms | 5.91 MiB | 564×450 | 55.1 KiB | 46.5% |
| bench-pie-10 | chartforgex | 43.35 ms | 15.24 MiB | 820×460 | 36.4 KiB | 21.4% |
| bench-pie-10 | diagramma | 5.03 ms | 202.2 KiB | 564×450 | 55.8 KiB | 46.1% |
| bench-sequence-20 | canvasnet | 24.65 ms | 18.13 MiB | 450×1931 | 62.4 KiB | 9.3% |
| bench-sequence-20 | chartforgex | 288 ms | 92.07 MiB | 960×3236 | 100.6 KiB | 3.2% |
| bench-sequence-20 | diagramma | 8.93 ms | 423.9 KiB | 450×1904 | 87.4 KiB | 10.3% |

### Diagramma PNG cost split

Arrange is source to scene (shared with SVG). Rasterize is scene to RGBA pixels. Scene to PNG is rasterise plus encode, so the encoder is the difference.

| Input | Arrange | Rasterize | Scene to PNG | Encode (difference) | Encode share of source to PNG | Allocated arrange / scene to PNG | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bench-class-20 | 63.3 µs | 1.99 ms | 5.49 ms | 3.50 ms | 63% | 70.5 KiB / 167.7 KiB | 93×2615 | 42.4 KiB |
| bench-flow-10 | 41.6 µs | 612.1 µs | 2.09 ms | 1.48 ms | 69% | 44.8 KiB / 78.2 KiB | 168×958 | 17.3 KiB |
| bench-flow-200 | 862.1 µs | 13.51 ms | 43.99 ms | 30.48 ms | 68% | 811.2 KiB / 1.36 MiB | 168×18077 | 368.1 KiB |
| bench-flow-50 | 216.1 µs | 3.37 ms | 11.05 ms | 7.68 ms | 68% | 206.3 KiB / 342.2 KiB | 168×4562 | 87.8 KiB |
| bench-pie-10 | 14.3 µs | 1.77 ms | 5.47 ms | 3.70 ms | 67% | 21.1 KiB / 181.1 KiB | 564×450 | 55.8 KiB |
| bench-sequence-20 | 81.2 µs | 2.49 ms | 8.79 ms | 6.31 ms | 71% | 82.2 KiB / 341.7 KiB | 450×1904 | 87.4 KiB |

### PNG cold start (.NET probes, fresh process per run)

| Engine | Mode | Input | Process to first PNG ms | First PNG ms | Warm PNG ms | Allocated per PNG | Peak working set cold / warm | Pixels | PNG size |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| diagramma | jit | bench-flow-10 | 345.3 | 224.6 | 6.20 | 122.9 KiB | 36.93 MiB / 39.26 MiB | 168×958 | 17.3 KiB |
| diagramma | jit | bench-flow-50 | 365.5 | 254.2 | 23.42 | 548.5 KiB | 40.51 MiB / 54.35 MiB | 168×4562 | 87.8 KiB |
| diagramma | jit | bench-flow-200 | 496.8 | 380.3 | 78.45 | 2.16 MiB | 52.57 MiB / 94.44 MiB | 168×18077 | 368.1 KiB |
| diagramma | jit | bench-sequence-20 | 320.8 | 213.6 | 19.18 | 423.9 KiB | 39.51 MiB / 55.63 MiB | 450×1904 | 87.4 KiB |
| diagramma | jit | bench-class-20 | 364.5 | 247.3 | 13.75 | 238.2 KiB | 37.93 MiB / 45.10 MiB | 93×2615 | 42.4 KiB |
| diagramma | jit | bench-pie-10 | 309.9 | 197.3 | 13.74 | 202.3 KiB | 36.59 MiB / 42.01 MiB | 564×450 | 55.8 KiB |
| chartforgex | jit | bench-flow-10 | 706.8 | 576.3 | 52.75 | 12.74 MiB | 64.23 MiB / 81.38 MiB | 209×1266 | 20.0 KiB |
| chartforgex | jit | bench-flow-50 | 914.9 | 805.2 | 210.27 | 73.19 MiB | 90.72 MiB / 186.78 MiB | 209×5666 | 89.3 KiB |
| chartforgex | jit | bench-flow-200 | 2546.2 | 2316.5 | 721.17 | 519.09 MiB | 203.61 MiB / 347.84 MiB | 209×22166 | 358.5 KiB |
| chartforgex | jit | bench-sequence-20 | 937.2 | 824.8 | 333.77 | 92.13 MiB | 130.52 MiB / 337.01 MiB | 960×3236 | 100.6 KiB |
| chartforgex | jit | bench-class-20 | 1189.2 | 1125.1 | 195.58 | 75.14 MiB | 75.44 MiB / 108.64 MiB | 3487×126 | 14.9 KiB |
| chartforgex | jit | bench-pie-10 | 605.2 | 494.7 | 64.29 | 15.27 MiB | 63.68 MiB / 87.98 MiB | 820×460 | 36.4 KiB |
| canvasnet | jit | bench-flow-10 | 578.2 | 474.8 | 49.94 | 5.15 MiB | 49.95 MiB / 62.70 MiB | 137×1110 | 15.2 KiB |
| canvasnet | jit | bench-flow-50 | 834.4 | 752.5 | 83.63 | 19.66 MiB | 61.91 MiB / 116.45 MiB | 137×5270 | 75.2 KiB |
| canvasnet | jit | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | jit | bench-sequence-20 | 531.3 | 417.1 | 77.48 | 18.28 MiB | 57.43 MiB / 78.71 MiB | 450×1931 | 62.4 KiB |
| canvasnet | jit | bench-class-20 | 781.4 | 660.9 | 57.59 | 10.54 MiB | 56.25 MiB / 68.76 MiB | 101×2780 | 36.0 KiB |
| canvasnet | jit | bench-pie-10 | 499.8 | 382.5 | 58.58 | 6.01 MiB | 47.39 MiB / 59.38 MiB | 564×450 | 55.1 KiB |
| diagramma | aot | bench-flow-10 | 28.2 | 3.3 | 2.25 | 122.9 KiB | 13.25 MiB / 15.66 MiB | 168×958 | 17.3 KiB |
| diagramma | aot | bench-flow-50 | 38.5 | 17.9 | 11.05 | 548.4 KiB | 16.45 MiB / 26.34 MiB | 168×4562 | 87.8 KiB |
| diagramma | aot | bench-flow-200 | 76.0 | 48.1 | 45.71 | 2.16 MiB | 27.02 MiB / 58.37 MiB | 168×18077 | 368.1 KiB |
| diagramma | aot | bench-sequence-20 | 36.5 | 11.3 | 9.37 | 423.9 KiB | 16.13 MiB / 23.96 MiB | 450×1904 | 87.4 KiB |
| diagramma | aot | bench-class-20 | 32.7 | 6.8 | 5.54 | 261.6 KiB | 13.90 MiB / 18.93 MiB | 93×2615 | 42.4 KiB |
| diagramma | aot | bench-pie-10 | 32.3 | 6.5 | 5.52 | 202.2 KiB | 13.30 MiB / 17.27 MiB | 564×450 | 55.8 KiB |
| chartforgex | aot | bench-flow-10 | 108.3 | 76.1 | 26.46 | 13.16 MiB | 37.54 MiB / 53.35 MiB | 209×1266 | 20.0 KiB |
| chartforgex | aot | bench-flow-50 | 216.6 | 182.1 | 145.32 | 75.15 MiB | 68.26 MiB / 127.07 MiB | 209×5666 | 89.3 KiB |
| chartforgex | aot | bench-flow-200 | 924.0 | 882.2 | 787.48 | 541.43 MiB | 157.23 MiB / 398.66 MiB | 209×22166 | 358.5 KiB |
| chartforgex | aot | bench-sequence-20 | 409.5 | 349.3 | 332.66 | 93.64 MiB | 100.82 MiB / 244.27 MiB | 960×3236 | 100.6 KiB |
| chartforgex | aot | bench-class-20 | 284.7 | 248.1 | 204.94 | 85.22 MiB | 45.14 MiB / 71.53 MiB | 3487×126 | 14.9 KiB |
| chartforgex | aot | bench-pie-10 | 125.2 | 96.2 | 68.37 | 15.69 MiB | 38.48 MiB / 60.80 MiB | 820×460 | 36.4 KiB |
| canvasnet | aot | bench-flow-10 | 45.6 | 18.9 | 16.63 | 5.08 MiB | 21.22 MiB / 30.82 MiB | 137×1110 | 15.2 KiB |
| canvasnet | aot | bench-flow-50 | 103.2 | 86.0 | 65.78 | 19.59 MiB | 32.63 MiB / 81.30 MiB | 137×5270 | 75.2 KiB |
| canvasnet | aot | bench-flow-200 | E: EngineException: ArgumentOutOfRangeException: The scale give |  |  |  |  |  |  |
| canvasnet | aot | bench-sequence-20 | 104.0 | 52.9 | 34.49 | 18.23 MiB | 30.49 MiB / 46.73 MiB | 450×1931 | 62.4 KiB |
| canvasnet | aot | bench-class-20 | 80.7 | 60.7 | 50.54 | 10.50 MiB | 28.11 MiB / 35.76 MiB | 101×2780 | 36.0 KiB |
| canvasnet | aot | bench-pie-10 | 59.7 | 32.4 | 32.02 | 5.96 MiB | 21.13 MiB / 28.84 MiB | 564×450 | 55.1 KiB |

### PNG through a browser (time per PNG in Node, DevTools round trip and screenshot included)

Memory is the resident size of the browser and its child processes after the renders, not a peak.

| Engine | Input | First PNG ms | Warm PNG ms | Browser memory | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-10 | 96 | 58.6 | 300.23 MiB | 168×956 | 11.0 KiB | 50.5% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-50 | 75 | 67.9 | 370.07 MiB | 168×4556 | 53.4 KiB | 49.2% |
| mermaid13-chrome 13.0.0, element screenshot | bench-flow-200 | 180 | 158.8 | 535.28 MiB | 168×18056 | 217.2 KiB | 48.9% |
| mermaid13-chrome 13.0.0, element screenshot | bench-sequence-20 | 90 | 67.8 | 567.21 MiB | 450×1895 | 47.2 KiB | 10.0% |
| mermaid13-chrome 13.0.0, element screenshot | bench-class-20 | 86 | 66.6 | 578.69 MiB | 93×2612 | 24.2 KiB | 57.4% |
| mermaid13-chrome 13.0.0, element screenshot | bench-pie-10 | 64 | 58.4 | 521.86 MiB | 564×450 | 42.4 KiB | 46.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-10 | 740 | 739.6 | 189.33 MiB | 168×911 | 14.8 KiB | 14.8% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-50 | 1031 | 1069.8 | 191.36 MiB | 168×4311 | 73.8 KiB | 14.9% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-flow-200 | 1757 | 1901.1 | 192.94 MiB | 168×17061 | 304.8 KiB | 15.1% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-sequence-20 | 453 | 467.9 | 193.02 MiB | 450×1977 | 91.6 KiB | 10.7% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-class-20 | 906 | 921.8 | 192.71 MiB | 94×2517 | 29.9 KiB | 53.3% |
| mermaid-cli 12.2.0 (mermaid 12.4.1) | bench-pie-10 | 462 | 495.9 | 193.49 MiB | 562×450 | 49.2 KiB | 45.6% |

### PNG from native CLIs (one process per PNG)

| Engine | Input | Process ms | Peak working set | Pixels | PNG size | Drawn pixels |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| mmdr 0.3.1 | bench-flow-10 | 225.5 | 10.79 MiB | 145×1035 | 15.9 KiB | 47.9% |
| mmdr 0.3.1 | bench-flow-50 | 290.3 | 15.45 MiB | 147×4653 | 75.3 KiB | 51.0% |
| mmdr 0.3.1 | bench-flow-200 | 513.2 | 31.76 MiB | 156×15678 | 300.5 KiB | 50.5% |
| mmdr 0.3.1 | bench-sequence-20 | 136.1 | 15.81 MiB | 450×2013 | 63.6 KiB | 9.4% |
| mmdr 0.3.1 | bench-class-20 | 98.0 | 11.62 MiB | 109×3132 | 36.4 KiB | 52.6% |
| mmdr 0.3.1 | bench-pie-10 | 90.2 | 9.25 MiB | 442×360 | 30.2 KiB | 49.8% |
| merman 0.13.1 | bench-flow-10 | 46.6 | 20.45 MiB | 196×1031 | 14.8 KiB | 50.6% |
| merman 0.13.1 | bench-flow-50 | 94.4 | 22.50 MiB | 165×4096 | 63.9 KiB | 49.5% |
| merman 0.13.1 | bench-flow-200 | 174.9 | 23.24 MiB | 42×4096 | 48.8 KiB | 54.4% |
| merman 0.13.1 | bench-sequence-20 | 97.7 | 22.96 MiB | 450×2011 | 63.1 KiB | 9.0% |
| merman 0.13.1 | bench-class-20 | 85.7 | 22.34 MiB | 96×2627 | 43.8 KiB | 52.8% |
| merman 0.13.1 | bench-pie-10 | 55.2 | 18.02 MiB | 562×450 | 39.9 KiB | 46.7% |
| go-mermaid 0.3.0 | bench-flow-10 | 23.6 | 12.83 MiB | 124×994 | 13.8 KiB | 35.8% |
| go-mermaid 0.3.0 | bench-flow-50 | 45.7 | 19.74 MiB | 124×4674 | 70.4 KiB | 37.6% |
| go-mermaid 0.3.0 | bench-flow-200 | 145.0 | 44.32 MiB | 132×18474 | 302.2 KiB | 37.1% |
| go-mermaid 0.3.0 | bench-sequence-20 | 33.4 | 16.23 MiB | 194×1534 | 65.2 KiB | 10.3% |
| go-mermaid 0.3.0 | bench-class-20 | 29.0 | 14.93 MiB | 112×2336 | 32.7 KiB | 18.9% |
| go-mermaid 0.3.0 | bench-pie-10 | 27.0 | 12.52 MiB | 492×303 | 32.1 KiB | 35.5% |

### Draws the diagram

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
