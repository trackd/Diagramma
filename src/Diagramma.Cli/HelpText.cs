namespace Diagramma.Cli;

internal static class HelpText {
    internal const string Compare = """
        Says or draws what changed between two versions of a diagram.

          diagramma compare old.mmd new.mmd                  a line for each change, with its place
          diagramma compare old.mmd new.mmd -o changes.svg   the newer diagram with the changes marked; also .png and .txt
          diagramma compare old.mmd new.mmd -e txt           the same in the terminal

        In the drawing, what was added has a green line and a +, what was removed a dashed red line and a −, and what was changed or
        moved a dotted amber line, a ~ and the older text. Where removed parts can't be drawn, as in a pie chart, a warning names them.

              --exit-code   ends with 1 when something changed, for scripts; without it a change ends with 0
          -h, --help

        -o, -e, -t, -b, -c, -w, --size, -s, -I, -q, --charset and --security are those of diagramma --help.

        """;
    internal const string Docs = """
        Keeps the pictures of Markdown files up to date with their Mermaid diagrams.

          diagramma docs README.md docs/          draws what is new or changed
          diagramma docs README.md docs/ --check  writes nothing, and fails when that would change something

        A diagram belongs to the image right above it, with nothing between them but blank lines and the opening of a <details>:

          ![Order flow](images/order-flow.svg)

          <details><summary>Source</summary>

          ```mermaid
          flowchart LR
          Cart --> Paid
          ```

          </details>

        The image is an .svg or .png beside the Markdown, in the folder that was named. A diagram without one is checked for mistakes.
        The Markdown itself is never changed.

              --check   Write nothing. It ends with 1 when a picture is missing or old, or a diagram has a mistake.
              --force   Also replace pictures that diagramma docs did not make
          -h, --help

        -t, -b, -c, -w, -s, -q and --security are those of diagramma --help. Give --check the same ones.

        """;
    internal const string Mcp = """
        An MCP server, with which an AI assistant checks and draws Mermaid diagrams. The assistant starts it and talks to it over stdin and stdout.

          diagramma mcp

        Its tools are check_diagram, draw_diagram and diagram_types. It reads and writes no files.

        """;
    internal const string Projects = """
        Draws the projects of a solution and what they refer to.

          diagramma projects                          the solution in this folder, or all projects below it
          diagramma projects My.slnx -o projects.svg  also .sln, a project or a folder
          diagramma projects My.slnx -o projects.mmd  the Mermaid text

              --packages                 Also the packages, with their versions
              --direction <TB|LR|BT|RL>  Where the arrows go
          -h, --help

        -o, -e, -t, -b, -c, -w, --size, -s, -I, -q, --charset, --no-source and --security are those of diagramma --help.

        The files are read as they are, without MSBuild: conditions, properties and imported files are not looked at.
        A reference that cannot be followed is drawn with a dashed line, and a warning names it.

        """;

    internal const string Draw = """
        Draws Mermaid diagrams.

          diagramma flow.mmd                  in the terminal
          diagramma flow.mmd -o flow.svg      to a file: .svg, .png or .txt
          diagramma readme.md -o out.md       Markdown, with a picture for each diagram
          diagramma -                         what is piped in
          diagramma flow.png -o flow.mmd      the Mermaid text in a picture that was drawn before
          diagramma compare old.mmd new.mmd   what changed between two versions; diagramma compare --help
          diagramma docs README.md docs/      the pictures of Markdown files; diagramma docs --help
          diagramma projects My.slnx          the projects of a solution; diagramma projects --help
          diagramma mcp                       a server for AI assistants; diagramma mcp --help

        The options are those of Mermaid's mmdc:
          -i, --input <file>             The file, or - for what is piped in. Without -o it writes <file>.svg, as mmdc does.
          -o, --output <file>            Where to write, or - for the output of the command
          -e, --outputFormat <format>    svg, png, txt, sixel, kitty or iterm2; else the ending of the file, or what the terminal shows
          -t, --theme <name>             default, dark, forest, neutral, base, neo, redux, ... A theme in the diagram wins.
          -b, --backgroundColor <color>  The page: transparent, a CSS name or '#f0f0f0'; else the theme's
          -c, --configFile <file>        Mermaid's configuration as JSON, for what a diagram does not say itself
          -w, --width <number>           The width to fit into: pixels, or columns for text
              --size <number>            As --width, and a PNG is enlarged as long as its longest side is not longer
          -s, --scale <1-8>              How many times larger the pixels of a PNG are
          -a, --artefacts <folder>       Where the pictures of a Markdown file go
          -I, --svgId <id>               The id of the SVG
          -q, --quiet                    Do not name the files that are written

        More options:
              --charset <name>           unicode or ascii, for text
              --no-source                Leave the Mermaid text out of the SVG or PNG. It is there otherwise, comments too, and makes the picture an input as an .mmd is.
              --security <name>          Standard, Strict or Stricter: what a diagram from a stranger may do
          -h, --help
          -V, --version

        It ends with 0 when all is well, 1 when a diagram has a mistake, and 2 for wrong arguments or files.

        """;
}
