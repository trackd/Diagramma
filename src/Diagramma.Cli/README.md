# Diagramma.Cli

Draw Mermaid diagrams from a terminal or a CI job. The `diagramma` .NET tool reads files or standard input and writes SVG, PNG or terminal text. It runs locally without a browser or Node.js.

## Install and draw

With the .NET 10 SDK installed, run these commands in PowerShell 7 or Bash.

```sh
dotnet tool install --global Diagramma.Cli
echo 'flowchart LR; Cart --> Paid' > checkout.mmd
diagramma checkout.mmd -o - -e txt
```

```text
┌──────┐      ┌──────┐
│ Cart │─────▶│ Paid │
└──────┘      └──────┘
```

## Export and compare revisions

Save a copy for a web page, then add a packing step and highlight the change in a second SVG.

```sh
diagramma checkout.mmd -o checkout.svg
diagramma checkout.mmd -o checkout.png
echo 'flowchart LR; Cart --> Paid --> Packed' > revised.mmd
diagramma compare checkout.mmd revised.mmd -o changes.svg
```

## Use it in a build

- `diagramma docs docs/` updates illustrations paired with Mermaid blocks in Markdown.
- `diagramma docs docs/ --check` reports stale illustrations without rewriting files.
- `diagramma compare checkout.mmd revised.mmd --exit-code` returns 1 when the diagrams differ. Without the flag, a successful comparison returns 0 even when it finds changes.

Run `diagramma --help` for options. The [command-line guide](https://x64.se/lib/diagramma/command-line/) also covers drawing project dependencies and starting the local MCP server with `diagramma mcp`.
