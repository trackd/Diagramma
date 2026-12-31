# Security

A diagram's source is untrusted text. Drawing it must not run code, reach a network or a file, hang, or end the process, and what it draws must be safe
to put on a page or a terminal. How to use the library with text from strangers is in [the guide](../guide/limits-and-security.md); every number is in
[limits.md](limits.md).

## What always holds

| Part | Rule | Why |
|---|---|---|
| Fetching | The library opens no file and no address. Icons, images, fonts and classes come from the host's resolvers | nothing in a source can reach the host's network by itself |
| Callbacks | `click` and `callback` are kept as data and never run | the host decides |
| SVG text | One function escapes all text of a diagram, in elements and attributes. There is no `<script>`, `<foreignObject>` or `<style>` | a label can't become markup |
| Colours and numbers | Parsed to values and written from them; a number that is not finite is not written | `classDef`, `style` and theme variables can't carry CSS |
| Links | Checked by Mermaid 13's own rules (`SvgLinks`): decoded as HTML entities, percent codes and Mermaid's codes, controls and invisible characters stripped, then http, https, mailto or relative | the same checks hold for what the builders write |
| Terminal | Control characters of a source never reach text or a sequence; pictures are made of pixels, with fixed envelopes | text can't move the cursor or write an escape sequence |
| Nesting | Whatever calls itself asks .NET for room on the stack first | a full stack ends the process, and no host can catch it |
| Work | Every search has a budget counted in steps, not in time | a source looks the same on every machine and always ends |
| Mistakes | A source gives a diagnostic or a `MermaidException`, no other exception | a host needs one `catch` |

`SecurityProfile` narrows this further for text from strangers. It is opt-in, because it changes what an ordinary diagram may do: links, configuration,
images and the time it may take.

## What the host has to do

- Resolvers get a reference as it is written. `ReferencePolicy.Checked` refuses addresses in every spelling, but not a name such as `localhost` or one whose
  DNS record is a private address: only the host can check that, after it has resolved the name.
- `ScenePart.Link.Url` is as written. Take `SceneLink.TryGetSafeUrl` before it goes into HTML or a click handler.
- A page can't forbid by itself to be framed: the server that has the editor sends `frame-ancestors`.
- The editor's page trusts its own server for the WebAssembly files, as for its scripts.

## How it is tested

- `AdvisoryTests`: the published advisories for Mermaid, its renderers and its libraries, each by its id, with the input that was harmful there.
- `HostileInputTests` and `HostileTypeTests`: very long, very deep and broken sources of each type, with a deadline. Each fault that fuzzing finds
  becomes a row there.
- `ProfileCoverageTests` compares the table of calls in `limits.md` with the public API, so a new call can't miss a profile.
- `CorpusMutationFuzzTests`, in the process: it changes sources of the corpus and draws them in every format. After each: no exception, well-formed SVG
  without an element or attribute that runs, links that pass the check again, no control character in text, and the same output twice.
- [`tools/fuzz`](../../tools/fuzz/README.md): the same with libFuzzer in a process of its own, which also finds a full stack.

## Advisories

An advisory for Mermaid, d3, KaTeX, DOMPurify or an image library applies here only as a kind of input, since none of their code is in the
library. When a new one is published for Mermaid: add its input to `AdvisoryTests` under its id, for each type that it names.
