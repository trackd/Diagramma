# Benchmarks: Diagramma against Mermaid 13 and other implementations

Four axes: **support** (does each implementation accept and render each source), **correctness** (does the drawing say
and hold what Mermaid 13's does), **speed** and **memory**. Every row starts from the same Mermaid source and produces
that engine's default SVG. CanvasNet.Mermaid itself only rasterises (`canvasnet`); its SVG comes from the public Viewer
package beside it (`canvasnet-svg`). Nothing here is part of the solution, the library or its tests. `src/Diagramma` keeps no external
dependencies, and the competitors are referenced only from these projects. Its results are for our own
work and are not published. The comparison that is, with C# libraries alone, is [bench/Comparison](../../bench/Comparison).

| Path | What |
|---|---|
| `versions.mjs` | Where downloads and results go (`BENCH_CACHE`, or `.cache`) and the versions of the Rust, Go and NetWasm downloads. The NuGet versions are in `Directory.Build.props`, the npm ones in `js/package.json`. |
| `corpus.mjs` | Builds `.cache/corpus`. The support corpus has the repository comparison fixtures, the feature probes, and the independent documentation corpus (Mermaider README and ChartForgeX guide at the commits of the pinned package versions). The perf corpus has Flow10/50/200, Sequence20, Class20 and Pie10; small and medium inputs per type (the shortest and the median fixture); and large inputs per type (`tools/profiling gen`, at our caps). |
| `dotnet/Engines.cs` | The .NET engines: Diagramma (project reference), Mermaider, ChartForgeX.Mermaid, Meziantou.Framework.Mermaid, DemaConsulting.CanvasNet.Mermaid and DemaConsulting.CanvasNet.Viewer. |
| `dotnet/Compare` | Everything in one JIT process: `support` (accept/render, and with a third argument keeps every SVG), `bench` (BenchmarkDotNet with MemoryDiagnoser) and `exec` (wall time and peak working set of a child process). |
| `dotnet/Probe` | One engine per build (`-p:Engine=`), published as JIT and as Native AOT. It reports start-up, first render, warm renders, allocation and peak working set. |
| `dotnet/Wasm` | One engine per `browser-wasm` build, called from JavaScript through `[JSExport]`. |
| `js/` | `package.json` and lockfile: mermaid 13.0.0, @mermaid-js/mermaid-cli 12.2.0 with Puppeteer and Chrome, pele, beautiful-mermaid. `engines.mjs` also hosts merman's WASI module under `node:wasi`. |
| `run.mjs` | `support` runs the JS and native engines. `perf` covers JS in-process timing and V8-sampled allocation, the native CLIs, and the .NET probes for cold start. |
| `wasm.mjs` | The browser build modes in headless Chrome (start-up, per-render time, heap), plus payload sizes for every build. |
| `wasm-texts.mjs` | The like-for-like race in the browser, run by `wasm.mjs`: the same text again, one label changed per call, new texts, and the first drawing after loading. Mermaid 13 keeps the analysis of a text it has drawn; `wasm.mjs`' own rows draw one text again and again and so time that memory. |
| `png.mjs` | The PNG axis: `perf` (cold start per .NET engine with a PNG path, Mermaid through a browser, native CLIs) and `guard` (the "draws the diagram" check). See [PNG](#png). |
| `correctness.mjs` | Every engine's drawing against Mermaid 13's, in one browser under one set of rules, which its header writes down. `counters.json` says how an engine marks its shapes and links; `correctness.test.mjs` tests the rules (`node --test`). |
| `sheets.mjs` | One picture per diagram type: the median source as every .NET engine and Mermaid 13 draw it, with the scores above, to check the numbers by eye. |
| `report.mjs` | Writes the Markdown tables (`.cache/results/tables.md`) with all results, the PNG tables included when their results exist. |

Downloads, toolchains and raw results go to `tools/benchmarks/.cache/`, which git ignores. `BENCH_CACHE` moves all of it to
another folder (then read `.cache` below as that folder); with `NUGET_PACKAGES` inside it too, deleting that one folder and
the `bin`, `obj` and `node_modules` folders here removes every trace of a run, some 2 to 5 GB.

## Setup (once)

All commands run from the repository root, in Git Bash. `NODE` is a Node 22+ executable and `NPM` is an `npm-cli.js`.

```sh
# JS: installs Chrome for Puppeteer into .cache/puppeteer (node must be on PATH for the postinstall)
cd tools/benchmarks/js && PUPPETEER_CACHE_DIR=$PWD/../.cache/puppeteer "$NODE" "$NPM" ci && cd -

# Rust and Go: prebuilt releases, checked against their published SHA-256 files
mkdir -p tools/benchmarks/.cache/dl && cd tools/benchmarks/.cache/dl
gh release download v0.14.0 -R Latias94/merman -p "merman-cli-x86_64-pc-windows-msvc.zip*" -p "merman-sdk-wasi-standard-wasm32-wasip1.tar.xz*"
gh release download v0.3.1 -R 1jehuang/mermaid-rs-renderer -p mmdr-x86_64-pc-windows-msvc.zip
gh release download v0.4.3 -R zkrebbekx/go-mermaid -p go-mermaid_0.4.3_windows_amd64.zip -p checksums.txt
sha256sum -c merman-cli-x86_64-pc-windows-msvc.zip.sha256 merman-sdk-wasi-standard-wasm32-wasip1.tar.xz.sha256
grep windows_amd64 checksums.txt | sha256sum -c
# then unpack into ../bin/{merman,mmdr,go-mermaid}/ (Expand-Archive) and ../merman-wasi/ (tar -xJf)
cd -

# .NET: the compare tool, then JIT and Native AOT probes per engine
# (Native AOT needs the MSVC linker; put vswhere.exe on PATH)
export PATH="$PATH:/c/Program Files (x86)/Microsoft Visual Studio/Installer"
dotnet build tools/benchmarks/dotnet/Compare -c Release
for e in diagramma mermaider chartforgex meziantou canvasnet; do
  dotnet publish tools/benchmarks/dotnet/Probe -c Release -r win-x64 --self-contained false -p:Engine=$e -o tools/benchmarks/.cache/publish/jit-$e
  dotnet publish tools/benchmarks/dotnet/Probe -c Release -r win-x64 -p:Engine=$e -p:PublishAot=true -o tools/benchmarks/.cache/publish/aot-$e
  dotnet publish tools/benchmarks/dotnet/Wasm -c Release -p:Engine=$e -o tools/benchmarks/.cache/publish/wasm-interp-$e
  # needs the wasm-tools workload (machine-wide install, elevated):
  # dotnet publish tools/benchmarks/dotnet/Wasm -c Release -p:Engine=$e -p:RunAOTCompilation=true -o tools/benchmarks/.cache/publish/wasm-aot-$e
  # NetWasm 0.18.1 (third-party SDK; dotnet/NetWasm/nuget.config restores it from nuget.org only):
  dotnet publish tools/benchmarks/dotnet/NetWasm -c Release -p:Engine=$e -o tools/benchmarks/.cache/publish/netwasm-$e
done
# The live editor's own module, for wasm-texts.mjs:
dotnet publish src/Diagramma.Editor.Web -c Release -o tools/benchmarks/.cache/publish/editor
```

## Run

The machine must be quiet: no builds, tests or fuzzing in other worktrees. Record the load if it isn't.

```sh
"$NODE" tools/benchmarks/corpus.mjs
C=tools/benchmarks/dotnet/Compare/bin/Release/net10.0/Diagramma.Bench.Compare.dll
dotnet $C support tools/benchmarks/.cache/corpus tools/benchmarks/.cache/results/dotnet-support.json tools/benchmarks/.cache/results/drawings
"$NODE" --no-warnings tools/benchmarks/run.mjs support
"$NODE" --no-warnings tools/benchmarks/correctness.mjs      # after both support runs; --show ENGINE NAME explains one drawing
"$NODE" --no-warnings tools/benchmarks/sheets.mjs           # results/sheets/<source>.png
BENCH_CORPUS=$(cygpath -w $PWD/tools/benchmarks/.cache/corpus) dotnet $C bench --filter "*" --maxIterationCount 20 --artifacts tools/benchmarks/.cache/results/bdn --exporters json
BENCH_CORPUS=... BENCH_ENGINES=diagramma,mermaider,meziantou BENCH_INPUTS=flowchart-medium,sequence-medium,class-medium,state-small,er-medium,gantt-medium,pie-medium,mindmap-medium,xychart-medium,flowchart-large,sequence-large,class-large,state-large dotnet $C bench --filter "*" --iterationCount 7 --warmupCount 2 --launchCount 1 --artifacts tools/benchmarks/.cache/results/bdn-types --exporters json
"$NODE" --no-warnings tools/benchmarks/run.mjs perf
"$NODE" --no-warnings tools/benchmarks/wasm.mjs
"$NODE" tools/benchmarks/report.mjs
```

For a dry run, pass `--quick` to `run.mjs` and `wasm.mjs`, `--job Dry` to BenchmarkDotNet, and `--inputs=` to pick the
inputs. `--engines=` limits `run.mjs` to some engines. `wasm.mjs --builds=a,b --no-mermaid` re-measures only some
published builds, and `wasm.mjs --texts-only --modules=label=path/to/Module.mjs,...` races any builds of the module against Mermaid 13. `report.mjs` takes Diagramma rows re-timed at a later head from `.cache/results-after/` (same layout as
`results/`) and shows the earlier Diagramma rows as `diagramma-before`.

## PNG

The same inputs, measured from Mermaid source to PNG file bytes. Nothing here changes the SVG commands above:
`bench` still runs the SVG rows alone, and `run.mjs` is untouched.

### Which engines produce PNG

| Engine | PNG | Evidence |
|---|---|---|
| Diagramma | yes | `ImageRenderer.RenderPng(PixelScene, ImageOptions)`: its own painter and encoder, labels baked with the embedded outline font. |
| Mermaid 13.0.0 | through a browser | No PNG API. The page renders the SVG and Chrome screenshots the `<svg>` element (`png.mjs`, engine `mermaid13-chrome`). |
| @mermaid-js/mermaid-cli 12.2.0 | yes | `renderMermaid(browser, source, 'png', …)` (Puppeteer screenshot). It bundles mermaid 12.4.1, so it is Mermaid 12's drawing. |
| ChartForgeX.Mermaid 5.7.3 | yes | `MermaidRenderer.ToPng(MermaidDocument, MermaidRenderOptions)` in the package's XML documentation, plus one `ToPng` per diagram type. |
| DemaConsulting.CanvasNet.Mermaid 0.4.2 | yes | Its public API only rasterises: `MermaidDocument.Render` returns a `Surface`, and `DemaConsulting.CanvasNet.Codecs.PngCodec.Save(Surface, Stream, PngColorType)` writes it. |
| Mermaider 0.20.2 | no | The public renderer has `RenderSvg`, `RenderSvgAsync` and `RenderAscii` only. |
| Meziantou.Framework.Mermaid 1.0.22 | no | Its diagrams, charts and plots have `ToSvg` only (Meziantou.Framework.VectorGraphics and .Diagrams have no raster method). |
| mmdr 0.3.1 (Rust) | yes | README: `mmdr -i diagram.mmd -o output.png -e png`; the `png` feature rasterises its SVG with resvg/usvg. |
| merman 0.14.0 (Rust) | yes | merman-cli README: `merman-cli render diagram.mmd --format png` (also `jpg`, `pdf`). |
| go-mermaid 0.4.3 (Go) | yes | README: `mermaid -png -scale 2 -o d.png d.mmd`; the `raster` package. The harness passes `-scale 1`. |
| pele, beautiful-mermaid | not measured | SVG strings in Node; no PNG row. |

Engines choose their own canvas and none of them agree on it, so every PNG row reports its pixel size and file
size beside its time. Scale is 1 (one pixel per SVG unit) wherever an engine has a scale; no row is rescaled.

### Run

After the setup and `corpus.mjs` above. On Windows (Git Bash), `C` and `BENCH_CORPUS` as in [Run](#run):

```sh
# .NET probes with a PNG path (the JIT and Native AOT publishes of the setup already contain --png)
# .NET warm throughput: source to PNG per engine, and Diagramma's arrange / rasterise / encode split
BENCH_CORPUS=$(cygpath -w $PWD/tools/benchmarks/.cache/corpus) dotnet $C bench-png --filter "*" --maxIterationCount 20 --artifacts tools/benchmarks/.cache/results/bdn-png --exporters json
# every .NET engine's SVG and PNG of each perf input, as files, for the guard and the size columns
dotnet $C outputs tools/benchmarks/.cache/corpus tools/benchmarks/.cache/results/outputs
# cold start (probe --png), Mermaid through Chrome, native CLIs; their PNGs join results/outputs
"$NODE" --no-warnings tools/benchmarks/png.mjs perf
# "draws the diagram": drawn pixels per PNG, label words per SVG
"$NODE" --no-warnings tools/benchmarks/png.mjs guard
"$NODE" tools/benchmarks/report.mjs      # tables.md now ends with the PNG tables
```

On Linux the same commands run with these differences:

```sh
for e in diagramma chartforgex canvasnet; do
  dotnet publish tools/benchmarks/dotnet/Probe -c Release -r linux-x64 --self-contained false -p:Engine=$e -o tools/benchmarks/.cache/publish/jit-$e
done
cd tools/benchmarks/js && PUPPETEER_SKIP_DOWNLOAD=1 npm ci && cd -     # no browser download
export BENCH_CHROME=/path/to/chrome-headless-shell                     # the browser to use instead (not Edge)
export BENCH_CHROME_ARGS=--no-sandbox                                 # only as root in a container
export BENCH_CORPUS=$PWD/tools/benchmarks/.cache/corpus
```

`png.mjs` measures process time and peak working set itself there (`VmHWM` of `/proc/<pid>/status`); on Windows it
uses `Compare exec` as the SVG rows do. Windows has no load average, so `png-perf.json`'s `environment` records the
CPU load (CIM) and the free memory at the start instead; on a shared machine, also sample them during the run and
report both beside the tables. Native CLIs are looked for under `.cache/bin/<name>/` and skipped when
absent. `png.mjs perf` takes `--quick`, `--parts=probe,js,native`, `--engines=` and `--inputs=` (default: the six
`bench-*` inputs); `BENCH_INPUTS` and `BENCH_ENGINES` filter `bench-png` and `outputs` as they do `bench`.

### What is measured

- `PngBenchmark` (BenchmarkDotNet, MemoryDiagnoser): source to PNG bytes, for Diagramma, ChartForgeX and CanvasNet.
- `PngSplitBenchmark`: Diagramma alone. `Arrange` is source to scene (the part SVG shares), `Rasterize` is scene to
  RGBA pixels, `ScenePng` is scene to PNG bytes, so the encoder is `ScenePng − Rasterize`.
- `probe-<engine> --png`: first PNG in a fresh process, warm PNGs, managed allocation per PNG and peak working set.
- Browser rows are timed in Node around the call, so the DevTools round trip and the screenshot are included: that is
  what a caller pays. Their memory is the resident size of the browser's process tree after the renders (not a peak;
  on Windows it is read once through CIM).
- **Draws the diagram.** A PNG counts as a render only when at least 0.2% of its pixels are drawn: neither
  transparent nor the image's most common colour. An SVG counts only when it contains at least half of the input's
  label words (the words the source writes as labels: quoted, bracketed or after a colon; or else every word outside
  the header, comments, front matter and keywords). The check
  exists because a fast row once turned out to draw none of the input's states. It is a floor, not fidelity: it
  cannot tell a wrong drawing from a right one, and an engine that writes text as outlines fails the SVG half.

## Method notes

- **Support** is only accept/render. An engine renders a source when it returns, without error, an SVG that
  parses as XML with an `<svg>` root (CanvasNet: a non-empty raster), within 30 s (.NET) or 60 s (JS and native).
  "Unsupported" means the engine says so: an unknown diagram type, an `IsSupported` of false, or an unsupported header.
  "Wrong type" needs a reported type that differs from the source header, so it shows up only for engines that
  report one (ChartForgeX, Meziantou, CanvasNet).
- **Correctness** compares words, places and counts, not looks: colours, line styles, arrowheads, the direction of a layout
  and lines that run through a label are not scored. `sheets.mjs` is for those.
- .NET warm numbers come from BenchmarkDotNet (MemoryDiagnoser, default job unless stated). Cold numbers come from a
  fresh probe process per run, after one discarded launch (first-launch scanning). Peak working set uses
  `GetProcessMemoryInfo` on the exited process.
- JS numbers come from `performance.now()` inside the runtime. In Chrome the loop runs inside the page, so no
  DevTools round trip is timed. Allocation comes from V8 sampling (4 KiB interval, collected objects included); it
  excludes DOM and native memory, so it is not comparable with .NET's managed counters.
- Native CLIs are timed per process, from creation to exit, so process start-up is included. The marginal
  per-render cost comes from 10 renders in one process (go-mermaid: 10 inputs; merman: `batch` with `-j 1`). mmdr
  reports its own `--timing`.
