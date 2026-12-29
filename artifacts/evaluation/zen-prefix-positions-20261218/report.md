# ZenUML prefix positions and assigned creation identity

Direct assigned creations now retain separate instance:Type identities:
a = new Api() and b = new Api() produce distinct lifelines. Nested callers,
explicit quoted qualified references, reopened aliases, repeated creations and
colon/escaped-name collisions follow the normalized identity. Arrow creations
retain their existing identity behavior.

Identity keys stream over original assignment/type spans through the pooled
identity index. No synthetic source or combined identity strings are created
during parsing. Public InstanceSpan retains the assignment component; NameSpan
retains the original type/name component. NormalizedName and default labels
materialize the combined identity only when requested. Shortcode metadata,
header text validation, label budgets and alias reuse account for the instance.
Instance declaration/mention extents cover the actual source components.

A broader regression run exposed stack exhaustion in the existing 258-level
nesting test. Block entry now uses the standard .NET stack-availability check
alongside the existing maximum depth. A constrained 512 KiB thread confirms a
nesting diagnostic and preservation of the following End.read() call.
nesting-crash-before.txt retains the original crash evidence.

## Independent grammar evidence

Fresh npm reference discovery and each comparison resolved Mermaid 12.4.1 and
13.0.0. observe.mjs records 22 shortcode-position observations, with 16 accepted
cases imported into the full semantic conformance corpus. instances.mjs adds
11 accepted instance cases and five exact-source historical reviews.
Original historical snapshots are unchanged. Expected models and creation-owner
AST ranges come from the current native parser, never Diagramma.

Native coreRecovery is renderer-adapter metadata rather than the public semantic
model; the prefix observations retain it, while the semantic fixtures exclude it.
The prefixed-constructor metadata is separately relevant to the reference render
defect below. Native AST keys and block-presence metadata follow the existing
semantic projection policy.

## Validation

- 6,983 focused ZenUML, diagnostics, shared typography and theme checks pass.
- Warmed parsing with 64 created instances and 64 qualified references allocates
  zero managed bytes. Identity normalization owns only its returned string.
  These are focused assertions, not a whole-render allocation/speed claim.
- 13 inputs in modern/classic at 300/600 widths: 52 three-way fixture contexts,
  44 valid local renders and eight expected malformed-prefix rejections.
- Geometry: 44 scenes, no reported issues and no fitted font below eight.
- JIT: 11 sources, 44 scenes, 220 outputs across SVG/CPU PNG/Sixel/Kitty/iTerm2,
  256 source parts. Hash C2816DFD91EF642508F09460.
- Visual inspection covered all three engines for qualified calls and prefixed
  creations, plus local group captions. Plain instance calls preserve separate
  lifelines in all three engines. With prefixed constructors, the native semantic
  model retains both instances but native pictures lose them or show a missing
  constructor; Diagramma keeps both lifelines. Reference renderer defects are
  not parity targets.
- No new AOT claim or broad timing estimate is made.

## Explicit next work

Review current native ref(title, participants...) grammar against v12 and the
existing trailing-title compatibility behavior. The prefix-reference-title
observation is rejected because of that grammar contract; it is not proof of a
general shortcode lexer defect. Do not silently reinterpret the old snapshots.
Continue bounded grammar/recovery and dense-layout work afterward. Emoji/icon
substitution still uses readable literal [shortcode] text pending font policy.

## Reproduction and cleanup

observe.mjs and instances.mjs accept the exact installed native parser.js path.
Use comparison-sources/ with compare.mjs and valid-sources/ with the existing
readability/runtime probes. tests.zip contains initial reference mismatches,
final focused proof and strengthened header-budget proof. All task builds,
browser installations and reference execution caches used task-owned C: scratch.
Only compact evidence is retained; duplicate portable galleries and reference
execution bundles are removed. Cleanup completion is recorded below.

Task scratch removed: 1138244676 logical bytes. No task build/browser trees remain on C: and no task bin/obj trees were created on D:. Retained evidence: 6476003 logical bytes.
