# Mermaid 13 visual and correctness review — 2026-12-13

Status: reviewed light and dark presentation fixes implemented in the explicit
modern path. See the dark-reference correction and modern dark implementation
below for evidence and remaining limits. This review
supersedes any impression that passing the earlier label/render probes establishes
visual correctness. The user found important notation, layout and readability
differences in the five-renderer gallery.

## Direction

Use Mermaid **13.0.0-beta.6** as the pinned visual reference for this batch.
Aim for its modern appearance and correct notation, with readable output.
The legacy yellow/lavender presentation is not the desired modern default.
Mermaid 12 can help explain historical behavior; it is not the visual destination.
The user personally prefers aspects of Mermaider's styling, especially Class,
but explicitly recognizes that this is different from Mermaid.js fidelity.

Record native behavior, user preference and unresolved questions separately.
Preserve source spans, typed meaning, authored configuration and host theme/font
overrides. Do not equate palette changes, accepted syntax or visible label text
with full conformance.

## Saved comparison and calibration

The original review is `artifacts/four-way/gallery.html`, with `report.md`,
`probes.json`, exact `.mmd` inputs, SVGs and PNGs in `results/`, and raw measurements.
An independent dated copy is preserved at:

- [Saved gallery](../../../artifacts/evaluation/visual-review-20261213/four-way/gallery.html)
- [Saved report](../../../artifacts/evaluation/visual-review-20261213/four-way/report.md)
- [Snapshot manifest](../../../artifacts/evaluation/visual-review-20261213/snapshot-manifest.json)
- [Portable local archive](../../../artifacts/evaluation/visual-review-20261213/comparison.zip)

The saved artifacts are deliberately local/ignored. This document and the todo
record the requested work in the repository; the evidence is not published or
committed by this task. Keep the dated snapshot unchanged. Write new renders into
new before/after directories.

Important calibration: the comparison's `Runner/Program.cs` used
`PixelLayoutOptions { Theme = DiagramTheme.Default, AvailableWidth = 800 }`.
That is the **classic** theme, not `DiagramTheme.Mermaid13`. The latter already
exists in `src/Diagramma/Layout/DiagramTheme.cs`. The comparison used a frozen
dirty working-build DLL at Git base `b5757966539462f57c5e236a3adbd034562a9cef`;
its exact hash is saved in `diagramma-binary.json`. Later working-tree fixes are
not represented by that DLL.

The gallery normalizes screenshots into fixed display boxes. An apparently equal
box size or larger font may be caused by intrinsic canvas dimensions and scaling,
as well as actual node sizing and typography. Compare SVG viewBoxes, intrinsic
geometry, measured text, font family/size/weight, min dimensions and padding at
the same available width. Re-render current Diagramma with both explicit classic
and Mermaid13 themes before classifying a difference as a renderer defect.
Do not silently replace the reviewed baseline or assume choosing Mermaid13 fixes
all of the following.

## User observations and required follow-up

| Probe | User observation | Follow-up / acceptance evidence |
| --- | --- | --- |
| `probe-flow-basic` | `TRANSFER` has no border/box. | Match native v13 edge-label furniture: enclosing background/border, padding, placement and readable text. Check that the label retains its edge/source ownership. |
| `probe-flow-subgraph` | Wrong group background; the yellow looks very legacy and is disliked. | Compare the explicit modern path and match v13 group fill, border and header styling. Avoid a legacy yellow default in the intended modern presentation. |
| `probe-flow-markdown` | Native boxes appear similarly sized despite different text; ours size directly from the text. The user is unsure which behavior is correct. | Investigation, not a confirmed fixed-width requirement: inspect native minimum width, padding, text measurement/wrapping and SVG scaling. Match the demonstrated rules without forcing every node to one size. Keep bold/italic content correct. |
| `probe-sequence-loop` | Mermaid 12/13 have nicer colors and smaller text; ours feels cramped. | Match v13 participant/frame/message colors and typography. Check loop-tab/caption fit, message spacing, frame padding and readable density at natural size and narrow widths. |
| `probe-class-members` | Wrong colors; empty cells below `Admin` are missing; font appears larger. Mermaider is personally attractive but differs from Mermaid.js. | Restore empty attribute/method compartments and their dividers where native v13 draws them. Match native colors and typography, retaining members and inheritance semantics. Do not substitute Mermaider's design for the reference. |
| `probe-state-composite` | Missing header border, wrong color, composite box too thin, no border on the start marker; overall pretty unreadable. | High-priority readability/notation work: match composite header separation, fill/stroke, usable width/padding and start-marker outline. Inspect nested ownership, transitions and start/final markers with readable labels at equal scale. |
| `probe-er` | Wrong colors; no divider between `string` and `name`; no border around `places`. The connector at `ORDER` is too small to notice; `ORDER` has an oversized, wrong-color, bold font. | Match attribute-column dividers, entity/header typography and colors, relationship-label enclosure, cardinality/endpoint marker size and visibility. Check endpoint semantics as well as appearance. |
| `probe-pie` | Ours resembles the legacy Mermaid 12 design; the newer design is nicer. | Adopt v13 pie presentation: palette, labels, typography, legend and surrounding furniture; preserve values, slice proportions and source configuration. |
| `probe-gantt` | Legacy Mermaid 12 colors; adapt Mermaid 13 design. | Compare v13 task/section/grid/title roles and typography. Preserve task dates, durations and dependencies. |
| `probe-mindmap` | Legacy Mermaid 12 colors; adapt Mermaid 13 design. | Match v13 branch/depth/node presentation and typography while preserving hierarchy and shapes. |
| `probe-timeline` | Legacy Mermaid 12 colors; adapt Mermaid 13 design. | Match v13 event/period/section roles and typography; keep chronological grouping and captions readable. |
| `probe-xy` | Legacy Mermaid 12 colors; adapt Mermaid 13 design. | Match v13 plot palette, axes/grid, labels and title treatment; retain the 20/80 bars and 0–100 range in this probe. |
| `probe-packet` | Legacy Mermaid 12 colors; adapt Mermaid 13 design. User typed `probe-packetm`; this refers to the gallery's `probe-packet`. | Match v13 field/bit-label fills, borders and typography; preserve bit ranges and visible bit numbering. |
| `probe-accessibility` | Slightly large. | Compare intrinsic bounds and typography at equal scale; reduce inappropriate visual sizing while retaining accessible title/description and visible labels. |
| `probe-frontmatter` | User noted “bold font on title.” | Verify the title-weight difference against native v13 and match its font weight, sizing and placement. Do not assume a universal bold-title rule from this shorthand observation. Keep front-matter metadata intact. |

## Execution order

1. Reproduce the exact saved probes with current native v13 and current Diagramma
   in explicit classic and Mermaid13 modes, with matched available width and font
   context. Save theme/configuration and intrinsic geometry with the outputs.
2. Resolve high-priority structural notation and readability: State composite,
   Class empty compartments, ER dividers/endpoint visibility, and Flowchart/ER
   relationship-label boxes. Keep these separate from palette-only changes.
3. Audit shared modern paint and typography roles across the listed families.
   Check existing modern implementations before editing common defaults. Preserve
   useful explicit classic behavior and authored/host overrides; document the
   intended default selection instead of changing every palette globally.
4. Investigate Markdown minimum sizing and the accessibility/front-matter size
   and weight questions using intrinsic measurements. Then apply demonstrated
   sizing/typography rules across the affected renderers.
5. Review the same-source before/after gallery, plus representative light/dark,
   narrow and dense cases. Expand focused regression evidence around each fix.

## Done criteria and verification

- Each issue has its exact source, pinned native reference, local before/after
  SVG/PNG and a short explanation of the behavior changed.
- Tests check meaningful structure, styling or geometry (such as compartment
  count, divider/label enclosure, endpoint size and text bounds), not merely that
  an SVG parses or contains the label text. Image review remains necessary.
- Review fonts at equal scale, padding, clipping, label/edge overlap, marker
  visibility, source mapping and responsiveness. Pixel identity is not required;
  a similarity percentage is not a completion threshold.
- Keep theme configuration and output paths explicit and retain the original
  dated comparison. User observations remain open until verified with evidence.
- Use **BenchmarkDotNet with MemoryDiagnoser** for .NET performance/allocation
  measurements and comparisons. Run focused measurements when changes affect
  parsing/layout/rendering cost; keep JS measurements separate and label limits.
- Existing concurrent ZenUML edits belong to separate work: preserve them and
  re-read the current todo/checkpoints. The frozen comparison's ZenUML failure
  may be outdated; reproduce before treating it as a current defect.

The initial documentation task only recorded this review. The subsequent
implementation is recorded below; neither task commits or publishes the evidence.

## Implementation checkpoint

Evidence is saved separately under `artifacts/evaluation/visual-fixes-20261213/`:
`gallery.html`, exact `fixtures/`, `before/`, `after/`, `narrow/`, `native/`,
`native-narrow/`, intrinsic/text/rectangle metrics, test logs and raw BDN runs.
The reference is the installed, version-checked **13.0.0-beta.6**, rendered afresh
with Arial and `availableWidth: 800` (320 for narrow cases). Diagramma uses its
Arial advance metrics and equivalent SVG font family, explicit themes, the same
width budget and a fixed Gantt clock. SVG encoding retains the default 1.25 stroke
multiplier; geometry and typography comparisons do not assume pixel identity.
Gallery thumbnails normalize sizes; natural-size PNGs/SVGs and recorded viewBoxes
are the evidence for font/node size, rather than thumbnail impressions.

| Finding | Verified outcome in the reviewed modern probe |
| --- | --- |
| Flowchart label/group | `TRANSFER` already had a bordered enclosure in modern mode. Groups now use native pastel slot fills/borders and wider side padding, preserving authored and host group paint. Ordinary nodes use beta.6's lavender fill/purple border. |
| Markdown/accessibility | Modern nodes already use the native minimum-width policy and 14px text. The short Markdown and `END` boxes are similarly sized without imposing one width on all content. Accessibility labels retain their metadata; their modern intrinsic sizing is already close to native. |
| Class | Modern mode already retained both empty `Admin` compartments and 14px members. Text now follows the updated modern node ink, with the dedicated class ink override still supported. Inheritance and original source ownership are retained. |
| State | Composite outline/header separation already existed in modern mode. Removed the incorrect pink slot border, matched lavender header/node paint, reserved 20px child side clearance, strengthened transitions and outlined initial markers. Modern compound notation also survives named source themes. |
| ER | Modern mode already had the attribute-column divider, enclosed `places`, normal 14px `ORDER` and full cardinalities. Updated ink/marker background and stronger edge/endpoint strokes improve visibility. |
| Sequence | Modern frames/messages now use consistent measured/painted message fonts and line heights. Loop tabs use the native 35px default height. Long captions wrap, sit above messages and clear crossing lifelines; explicit frame metrics and actor/role overrides remain supported. |
| Pie | Native slot colors mix at 50% against the surface, with per-slice/legend outlines and no visible default outer black ring. Values and proportions remain unchanged. |
| Gantt | Modern section shading and task outlines now use the native lavender roles; task dates, durations and clock configuration remain unchanged. |
| Mindmap | Lavender bold root, pastel outlined branches, dark branch lines and shadows replace the saturated fills. Host scale palettes remain authoritative. |
| Timeline | Pastel outlined boxes and shadows replace saturated period/event fills. Ordinary 800px comparison width retains the natural composition; narrow budgets still compact the layout. Period/event order remains unchanged. |
| XY/Packet | XY uses lavender translucent bars with outlines; the 20/80 values and 0–100 range are retained. Packet fields use pastel slots while retaining bit ranges and numbering. |
| Front matter | Native Flowchart title is **18px normal**, while classic remains 16px bold. This is a Flowchart-specific correction; Timeline's native bold title remains bold. |

Verification includes exact probes plus dense State/Class/ER/Sequence/Flowchart
sources at 800/320px, in light and named dark source themes. Representative PNGs
were visually inspected for label clearance, compartments, markers, clipping,
contrast and natural-scale typography. New regressions cover group paint
precedence, label enclosure, composite header/child clearance/start outline,
empty class compartments, ER cardinalities/divider/header, caption placement,
title weight and host Mindmap palettes. Existing relevant family/configuration
tests were also run; raw test results accompany the evidence.
The final focused family/configuration run passed **3,941 tests**, followed by
an **8-test** visual-regression run. These are focused results, not a full-suite
or JIT/NativeAOT parity claim for this batch.

`integrity.json` verifies all **17 exact classic SVGs remain byte-identical** to
the fresh pre-change capture. All **1,279 saved snapshot files** still match their
manifest and the saved comparison ZIP still matches its SHA-256. No parser/model
changes were needed for this batch. Concurrent ZenUML work is separate.

BenchmarkDotNet **0.15.8 with MemoryDiagnoser** measures parse/arrange/SVG using
reused parser contexts, comparing the original reviewed frozen DLL with current
source in separate BDN jobs. These are short validation runs; their wide timing
intervals do not establish a speed change. Extra outlines/shadows add commands,
SVG output and allocations. The baseline includes the original dirty build and
is not an isolated single-change performance experiment. JavaScript renders are
reference generation only; no JS speed/allocation claim is made here.
The final five-probe run completed all ten cases (baseline/current). Allocation
ratios round to 1.00 for State and Sequence, 1.04 for Timeline and 1.08 for Pie;
Flowchart group measurements are retained in the raw table. Do not infer a
timing regression or improvement from these short runs.

Limits remain explicit: classic is still the default, so hosts request the modern
presentation with `new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }`.
The original dark-reference observations in this checkpoint were invalidated by
the harness correction below. The subsequent modern dark implementation is
recorded separately below.
Native Packet and dense Sequence can retain widths beyond the supplied
budget; Diagramma's documented width fitting remains in effect. Broader theme
variable parity, general layout conformance, and native Gantt tick-density
differences remain outside closure of these exact reviewed findings.

## Dark-reference correction after user review

The user correctly challenged the dark results for Class, ER, Flowchart, Gantt,
Mindmap, Packet, Pie, Sequence and State, including dense variants. At that
checkpoint, the local source `dark` theme calculated legacy dark paint and cleared
`ReduxColorSlots`, so several modern family styling/font paths were lost. Retaining `ReduxStyle`
alone is insufficient. The previous completion statement was too broad.

The comparison harness also had an independent mistake: generated dark variants
used `%%{init:{theme:'dark'}}%%`. Native beta.6 requires valid JSON and emitted
`INVALID_DIRECTIVE` (expected a string key); the reference script did not retain
the warnings. The directive was ignored while the screenshot background was made
dark. This produced unreadable native Sequence and partly light State pictures.
Those images do **not** establish native bugs.

All 21 dark fixtures now use `%%{init:{"theme":"dark"}}%%`; the gallery's local
and native SVG/PNG outputs and metrics were regenerated. Previous invalid native
captures are retained under
`artifacts/evaluation/dark-review-20261213/previous-invalid-directives/`.
The original dated snapshot is unchanged.

A separate native investigation renders Flowchart, Class, Sequence and composite
State in `dark`, `redux-dark` and `redux-dark-color`, using a fresh API instance
for each valid directive, YAML front matter and initialization path. All **36**
runs have no warnings and matching computed paint across selection methods.
`verification.json`, exact inputs, SVGs and PNGs accompany the focused
`artifacts/evaluation/dark-review-20261213/gallery.html` comparison.

Correctly selected native `dark` uses dark blue/purple surfaces with light ink
and colored outlines; `redux-dark` is substantially neutral, while
`redux-dark-color` retains colored outlines on darker surfaces. Sequence and
State are readable in these corrected examples. This does not certify every
dark reference case or every contrast combination.

The user subsequently selected colored accents on dark surfaces with readable
text/arrows. That direction is implemented below; a neutral dark variant remains
a separate aesthetic choice.

## Modern dark implementation

`DiagramTheme.Mermaid13Dark` is the explicit host theme. A source `theme: dark`
also selects this presentation when the host uses `DiagramTheme.Mermaid13`.
Classic `DiagramTheme.Dark` and classic source-theme selection remain unchanged.
`UseSourceTheme = false` retains the host theme and its overrides.

The modern dark profile preserves color slots and compact modern fonts rather
than replacing them with classic dark styling. Its default canvas is `#13141f`,
ordinary nodes use `#23254a`, and class/entity/participant slots use `#232341`
with colored borders. Text and arrows use `#e8e9f7`. Composite State keeps a
separate header and background; Timeline and Packet mix 16% accent color into
their dark surfaces. Pie keeps its colored slices and outlines against the dark
canvas. Gantt grids are subdued while task/date semantics and supported authored
paint roles remain intact. Dark shadows are light and subtle, as in the reference.

Only the unconfigured default palette is cached. Source color variables remain
per-render, and optional Sequence roles continue to inherit host actor, line
and text overrides unless explicitly supplied. Regression cases cover host and
source selection, independent paint roles, palette entries, compartments,
markers and default contrast. Default node text and canvas arrows exceed 7:1;
default node/slot borders exceed 3:1. Authored custom colors remain authoritative.

The focused family/configuration run passes **5,508 tests**, including 14 modern
dark regressions. All **21 dark sources** have updated SVG/PNG evidence at 800px
and 320px alongside corrected native beta.6 renders. Exact probes and dense
Class/ER/Flowchart/Sequence/State cases were visually inspected. Natural viewBoxes
and text metrics are retained in `geometry.md` and the full gallery metrics.

The focused gallery now shows **before / after / native dark**. Natural-size PNG
links retain the correct dark host background; original native SVG sources are
available separately, without injecting a background into the reference SVG.
Local evidence is under `artifacts/evaluation/dark-review-20261213/` and the full
gallery remains under `artifacts/evaluation/visual-fixes-20261213/`.

`preservation.json` confirms **65 byte-identical SVGs** across classic light,
classic dark and modern light compared with the saved pre-dark working DLL.
The original dated comparison still matches all 1,279 manifest hashes and the
ZIP hash. This batch makes no parser/model changes; the concurrently committed
ZenUML and parser fixes remain separate. The competitor source seed is parked
in the ignored local `artifacts/evaluation/competitor-comparison-parked-20261213/`
folder, with all 240 file hashes verified after moving it.

### Integration review before commit

Reviewed through `7f63880`, including Flowchart colon identifiers, Sequence empty
aliases and ZenUML control-flow/source-ownership changes. No conflicts were found.
Two added integration cases verify connected endpoint identities and explicit
blank participant labels under modern light and dark themes.

The full core suite passes **18,393 tests**. The subsequently added integration
cases pass in the **16-test** modern-dark run; the Windows font suite passes
**24 tests**. Fresh native beta.6 renders confirm the shared ink/node palette for
Architecture, Journey, Radar, Quadrant, Git, Railroad and Fishbone. Existing
geometry assertions now select those updated paints. JSON keeps its native white
light table surface independently of the primary node fill, preserving readable
typed value inks and explicit custom fills. The 65 classic/light preservation
checks still pass after this integration review.

BenchmarkDotNet with MemoryDiagnoser compares the saved pre-dark DLL with the
current implementation using the same five dark sources, parse/arrange/SVG
operations and reused parser context. The ten-case short run is recorded under
`bdn-complete/`, with its raw log. It measures the new modern presentation as well
as default-palette caching, not an isolated paint operation. Timing intervals are
too broad for a general speed claim; allocation results are retained explicitly.

| Dark sample | Before allocated/render | After allocated/render |
| --- | ---: | ---: |
| Flowchart group | 43.33 KiB | 37.77 KiB |
| Pie | 51.25 KiB | 48.32 KiB |
| Sequence loop | 43.10 KiB | 36.64 KiB |
| State composite | 79.16 KiB | 72.71 KiB |
| Timeline | 30.50 KiB | 24.41 KiB |

These are observed totals for the five workloads (about 6–20% lower allocations),
not an allocation guarantee for other sources or host configurations.

These are reviewed presentation fixes, not complete native conformance. Small
text-measurement/spacing differences remain (for example dense Class width and
Flowchart/State padding), and Packet/dense diagrams may retain the documented
host fitting or intrinsic overflow behavior. Broader theme-variable and geometry
parity remain separate work.
