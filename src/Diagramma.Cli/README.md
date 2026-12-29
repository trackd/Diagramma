# Diagramma.Cli

Draws [Mermaid](https://mermaid.js.org) diagrams on the command line, without a browser or Node.js.

```
dotnet tool install -g Diagramma.Cli
diagramma flow.mmd                 # in the terminal
diagramma flow.mmd -o flow.svg     # or .png, .txt
```

It takes the options of Mermaid's own `mmdc`. `diagramma --help` lists them.

The guide: <https://github.com/trackd/diagramma/blob/main/docs/guide/command-line.md>
