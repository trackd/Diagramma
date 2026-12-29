# ZenUML title-first reference frames

The first argument of ref(title, participants...) now becomes the frame title
rather than a participant. Only covered participant arguments create lifelines.
Title-only frames, empty quoted titles, quoted/escaped/Unicode names, repeated
participants, nested scopes and following same-line calls have direct checks.
Title, argument and complete statement spans remain original UTF-16 ranges.

Reference arguments use existing pooled syntax/payload rows. Identity resolution
is deferred until the title/compatibility decision; the candidate title row is
detached from public syntax. No copied/repaired source, token strings or new
parser buffers are introduced. Three warmed title-first parses allocate zero.

Empty argument lists now fail and discard the incomplete frame while retaining
following calls. Existing strict malformed-body/tail errors remain errors.
Legacy trailing captions remain a compatibility extension. Recognizable following
calls (including quoted names and intervening block comments) are not consumed as
captions. Bare caption versus bare self-call ambiguity and malformed-list
declaration-retention policy remain explicit follow-up reviews; this checkpoint
does not claim complete current reference conformance.

## Independent evidence

Fresh reference discovery and every comparison resolve Mermaid 12.4.1/13.0.0.
observe.mjs records 18 current native observations; 13 accepted cases enter the
full semantic conformance corpus. policy.mjs reconciles ten unchanged historical
inputs. Four expectations use current native parsing directly; six malformed
tail/body cases use explicit valid native controls to retain the local strict
recovery policy without inventing calls or invalid body semantics. Actual parser
inputs and original historical snapshots remain unchanged.

Native AST/block-presence and renderer-adapter metadata are excluded from the
existing semantic projection. The tested empty-expression source-range control
now supplies an explicitly empty title rather than assuming ref(Api,Store) has
no title.

## Verification

- Focused ZenUML/diagnostic/shared-typography/theme checks: 7,081 passed.
- Warmed title-first parsing allocates zero managed bytes. This is a focused
  parser assertion, not an overall renderer allocation or speed claim.
- 16 inputs at modern/classic and 300/600 widths: 64 three-way fixture contexts,
  48 valid local renders and 16 expected malformed-input rejections.
- Geometry: 48 scenes, no reported issues and no fitted font below eight.
- JIT: 12 sources, 48 scenes, 240 outputs across SVG/CPU PNG/Sixel/Kitty/iTerm2,
  180 source parts. Hash C17A485DF65717F4078BB589.
- Visual inspection covers all three engines for the ordinary title-first frame,
  plus local title-only and scoped frames. Local coverage and captions are clear.
  v12's legacy extension can paint raw reference source text and reports two
  warnings; its no-op adapter parser is not a grammar oracle. The legacy trailing
  caption sample remains local compatibility behavior, not native-v13 parity.
- No new AOT claim or broad performance timing estimate is made.

## Next review

Resolve bare trailing-caption ambiguity against current native bare self-calls;
review malformed lists and incomplete delimiters independently of retained
legacy behavior. Continue bounded grammar/recovery and dense/narrow layouts.
Emoji/icon substitution remains a separate font/presentation follow-up.

## Reproduction and cleanup

observe.mjs and policy.mjs accept the exact installed native parser.js path.
Use comparison-sources/ for compare.mjs and valid-sources/ for the existing
readability/runtime probes. tests.zip retains initial review and final test proof.
Task builds, browser installs and reference execution caches used task-owned C:
scratch. Completed compact galleries are retained; duplicate portable galleries
and reference execution bundles are removed. Cleanup completion is recorded below.

Task scratch removed: 1134389836 logical bytes. No task build/browser trees remain on C: and no task bin/obj trees were created on D:. Retained compact evidence: 6800992 logical bytes.
