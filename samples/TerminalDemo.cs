#:project ../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
#:property NoWarn=$(NoWarn);SYSLIB1045
// Draws sample diagrams in the terminal, as images or as text:
//   dotnet run samples/TerminalDemo.cs -- [sixel|kitty|iterm2|unicode|ascii] [file.mmd]
// unicode and ascii draw box-drawing text, which every terminal shows; the others draw images.
using System.Text;
using System.Text.RegularExpressions;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

ImageProtocol protocol = ImageProtocol.Sixel;
CellCharset? charset = args.Length == 0 ? null
    : args[0].Equals("unicode", StringComparison.OrdinalIgnoreCase) ? CellCharset.Unicode
    : args[0].Equals("ascii", StringComparison.OrdinalIgnoreCase) ? CellCharset.Ascii
    : null;
if (args.Length > 0 && charset is null && (!Enum.TryParse(args[0], true, out protocol) || !Enum.IsDefined(protocol))) {
    Console.Error.WriteLine("Usage: TerminalDemo [sixel|kitty|iterm2|unicode|ascii] [file.mmd]");
    return 1;
}
int columns = Console.IsOutputRedirected ? 80 : Math.Max(Console.WindowWidth, 8);
const string Flow = "flowchart TD\nA[Start] --> B{Ready?}\nB -->|yes| C(Run job)\nB -.->|no| D[Wait]\nC --> E((Done))\nD --> B";
const string Clusters = "flowchart LR\nsubgraph web [Web tier]\n U[Browser] --> G{{Gateway}}\nend\nsubgraph back [Back end]\n G --> S1[Orders service]\n G --> S2[Billing service]\n S1 --> DB[(Orders DB)]\n S2 --> DB\nend\nclassDef hot fill:#fde68a,stroke:#b45309,color:#111\nclass DB hot";
const string Text = "flowchart LR\nA[Blåbär över] -->|größer| B[Żółć Привет Ωμέγα]\nstyle B font-weight:bold";
const string Pie = "pie\ntitle Languages (cell layout, labels baked)\n\"C#\" : 60\n\"PowerShell\" : 30\n\"Other\" : 10";
(string Title, string Source, int? Background, int Scale)[] samples = args.Length > 1
    ? [(args[1], File.ReadAllText(args[1]), 0x1e1e1e, 1)]
    : [
        ("1. Flowchart, opaque background", Flow, 0x1e1e1e, 1),
        ("2. Same, transparent background", Flow, null, 1),
        ("3. Same, scale 2", Flow, 0x1e1e1e, 2),
        ("4. Subgraphs and styles", Clusters, 0x1e1e1e, 1),
        ("5. Text", Text, 0x1e1e1e, 1),
        ("6. Pie", Pie, 0x1e1e1e, 1),
    ];
Console.OutputEncoding = new UTF8Encoding(false);
int? matte = charset is null ? TerminalBackground() : null;
if (charset is null)
    Console.WriteLine(matte is null ? "Terminal background: unknown" : $"Terminal background: #{matte:x6}");
var renderer = new ImageRenderer();
foreach ((string title, string source, int? background, int scale) in samples) {
    if (charset is not null && (background is null || scale != 1))
        continue; // background and scale change only images
    Console.WriteLine();
    Console.WriteLine(title);
    if (charset is { } glyphs) {
        // Text: the diagram laid out in character cells, fitted to the terminal's columns.
        if (MermaidDiagram.TryArrangeText(source, out TextScene? cells, new TextLayoutOptions { Width = columns }))
            Console.WriteLine(cells.ToText(glyphs));
        else
            Console.WriteLine("  no text drawing for this diagram");
        continue;
    }
    // No theme: the drawing takes the terminal's own colours, as asked for below.
    if (!MermaidDiagram.TryArrange(source, out PixelScene? scene, new PixelLayoutOptions { Theme = DiagramTheme.Terminal })) {
        Console.WriteLine("  cannot draw this diagram");
        continue;
    }
    Console.Write(renderer.RenderTerminal(scene, new ImageOptions {
        Protocol = protocol,
        Raster = new RasterOptions { Background = background, Matte = matte, Scale = scale, Labels = RasterLabels.Bake },
    }));
    Console.WriteLine();
}

// A builder has the same outputs, one call each: text in both glyph sets, and an image in the chosen protocol.
var build = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Node("Build")
    .Decision("green", "Green?")
    .Node("Ship")
    .Edge("Build", "green")
    .Edge("green", "Ship", "yes")
    .Edge("green", "Build", "no", FlowchartArrow.Dotted);
Console.WriteLine();
Console.WriteLine("7. A builder as Unicode text, ASCII text and an image");
Console.WriteLine(build.ToText(columns, CellCharset.Unicode));
Console.WriteLine(build.ToText(columns, CellCharset.Ascii));
if (charset is null)
    Console.WriteLine(build.ToTerminal(protocol: protocol));
return 0;

// Asks for the background (OSC 11), then for device attributes, which every terminal answers, so nothing is left unread.
static int? TerminalBackground() {
    if (Console.IsInputRedirected || Console.IsOutputRedirected)
        return null;
    Console.Write("\u001b]11;?\u001b\\\u001b[c");
    var reply = new StringBuilder(64);
    long start = Environment.TickCount64;
    while (Environment.TickCount64 - start < 500 && !(reply.Length > 0 && reply[^1] == 'c' && reply.ToString().Contains("[?", StringComparison.Ordinal))) {
        if (Console.KeyAvailable)
            reply.Append(Console.ReadKey(true).KeyChar);
        else
            Thread.Sleep(5);
    }
    Match match = Regex.Match(reply.ToString(), "rgb:([0-9a-fA-F]{2})[0-9a-fA-F]*/([0-9a-fA-F]{2})[0-9a-fA-F]*/([0-9a-fA-F]{2})");
    return match.Success ? Convert.ToInt32(match.Groups[1].Value + match.Groups[2].Value + match.Groups[3].Value, 16) : null;
}
