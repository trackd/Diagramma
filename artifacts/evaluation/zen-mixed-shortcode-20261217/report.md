# ZenUML mixed lexer recovery and shortcode prefixes

## Behavior

Unclosed method/constructor arguments now recover across later string lexer errors
at the first physical line separator. Diagnostics before that boundary survive;
speculative tail diagnostics are discarded and reported once during replay.
Unterminated block comments remain a hard boundary. Following calls, caller scope,
comments and raw UTF-16 source spans survive without repairing the parser input.

Shortcode tokens follow the current native lexical contract: nonempty brackets
without nested opening brackets or line breaks, followed by a name or quoted name
after spaces/tabs. The grammar accepts unknown shortcode names. Participant
identity and aliases remain plain; a source-backed ShortcodeSpan and Shortcode
expose the first prefix. Later declarations preserve that metadata. Methods,
group headings and fragment captions retain their prefixes. Reference arguments
reject shortcode prefixes, as the current native parser does.

Pixel rendering uses readable literal [shortcode] text. Glyph/icon substitution
is a remaining presentation decision because the embedded font has no emoji
coverage; no string dictionary or dependency was added to the parser. Prefixes
participate in length budgets and XML text validation before materialization.

## Reference review

Each comparison refreshed npm reference versions: Mermaid 12.4.1 and 13.0.0.
Native model observations are in native-models.json and are reproducible with
observe.mjs plus the installed @mermaid-js/diagram-zenuml parser.js path.

Nine valid shortcode cases have source-matched native model fixtures. Two other
malformed shortcode cases retain full recovery-model checks; repeated prefixes
are separately tested as invalid. Native retains an empty frame for that invalid
input; Diagramma discards it. No expected model was generated from Diagramma.

Four original historical mixed-error inputs retain exact source-matched reviews.
Their structural expectations derive from complete-call controls, with the
original malformed argument slice retained. mixed-policy.mjs reproduces those
reviews. Historical snapshots remain unchanged. Current native mixed-later
recovery can invent a broken self-call after the bad quote; this is not a target
for local recovery.

## Verification

- Focused ZenUML, diagnostic, shared typography and theme checks: 6,780 passed.
- Warmed mixed-error parsing and shortcode parsing allocate zero managed bytes.
  Caption/method normalization allocates only its requested result string.
  These are focused allocation assertions, not a whole-render performance claim.
- Sixteen inputs in four completed three-way contexts (modern/classic, 300/600):
  64 fixture contexts, 36 valid Diagramma renders and 28 expected error rejections.
  v12's legacy extension reports two warnings and can recover malformed inputs
  lossily; a successful reference render is not a strict grammar oracle.
- Geometry: 36 valid scenes, no reported issues and no fitted font below eight.
- JIT runtime: 9 sources, 36 scenes, 180 outputs across SVG, CPU PNG, Sixel, Kitty
  and iTerm2; 116 source parts. Hash: 2AFC4B0A5273A8A5759B51D0.
- Visual inspection covered all three engines for loop and actor examples,
  plus local group, alias and method examples. Local captions are contained and
  calls are readable. The references overlap the person shortcode text with the
  actor label; that layout defect is not copied.
- No new AOT claim or broad timing estimate is made in this checkpoint.

## Reproduction and cleanup

Run the focused test filter:
FullyQualifiedName~ZenUml|FullyQualifiedName~Diagnostic|FullyQualifiedName~SharedTypography|FullyQualifiedName~ThemeValue

Use sources/ for compare.mjs and valid-sources/ for the existing readability and
runtime probes. All builds, browser installations and npm execution caches used
the task-owned C: scratch directory. Only compact reports, reference observations,
test proof and completed galleries are retained here. Portable duplicate galleries
and reference execution bundles are removed. Cleanup completion is recorded below.

Task scratch removed: 1149039223 logical bytes. No task build/browser cache remains on C:; no task bin/obj trees were created on D:. Compact retained evidence is approximately 4.5 MB.
