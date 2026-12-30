#:project ../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/HostClasses.cs -- [output-directory]
// Host classes, font icons and borrowed RGBA images, shared by SVG and CPU output.
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;
using Diagramma.Text;

if (args.Length > 1) {
    Console.Error.WriteLine("Usage: HostClasses [output-directory]");
    return 1;
}
string directory = args.Length == 0 ? "." : args[0];
Directory.CreateDirectory(directory);
var renderer = new ImageRenderer();
var hostStyles = new HostClasses();
var options = new PixelLayoutOptions { Theme = DiagramTheme.Default, ClassResolver = hostStyles, IconResolver = hostStyles, ImageResolver = hostStyles };
foreach (var (name, source) in new[] {
    ("flowchart", "flowchart LR\nplan@{icon: \"host:attention\", form: \"circle\", label: \"Plan\", pos: \"t\"}\nship@{icon: \"host:star\", form: \"rounded\", label: \"Ship\"}\nplan --> ship"),
    ("swimlane", "swimlane-beta LR\nsubgraph Work\nplan@{icon: \"host:attention\", form: \"square\", label: \"Plan\"}\nship@{icon: \"host:star\", label: \"Ship\"}\nplan --> ship\nend"),
    ("agentflow", "agentflow LR\nplan@{icon: \"host:attention\", form: \"circle\", label: \"Plan\"}\nship@{icon: \"host:star\", form: \"rounded\", label: \"Ship\"}\nplan --> ship"),
    ("mindmap", "mindmap\n  root[Project]\n    plan[Plan]\n    :::active\n    ::icon(host attention)\n    ship[Ship]\n    :::done\n    ::icon(host star)"),
    ("kanban", "kanban\n  todo[To do]\n    plan[Plan]\n    :::active\n    ::icon(host attention)\n  complete[Complete]\n    ship[Ship]\n    :::done\n    ::icon(host star)"),
    ("architecture", "architecture-beta\nservice plan(host:attention)[Plan]\nservice ship(host:star)[Ship]\nplan:R --> L:ship"),
    ("treeview", "%%{init:{treeView:{showIcons:true,extensionIcons:{cs:\"host:star\"}},themeVariables:{treeViewLineColor:'#64748b',treeViewDescriptionColor:'#397748'}}}%%\ntreeView-beta\nsrc/\n  Program.cs :::entry ## Entry point\n  Review.txt icon(host:attention) ## Review before shipping"),
    ("flowchart-image", "flowchart LR\nstatus@{ img: \"host:status\", label: \"Build\", h: 48, constraint: \"on\" } --> done[Done]"),
    ("swimlane-image", "swimlane-beta LR\nsubgraph Delivery\nstatus@{ img: \"host:status\", label: \"Build\", pos: \"t\", h: 48, constraint: \"on\" } --> done[Done]\nend"),
}) {
    var scene = MermaidDiagram.Arrange(source, options);
    string path = Path.Combine(directory, name + "-host-classes");
    File.WriteAllText(path + ".svg", renderer.RenderSvg(scene, new ImageOptions()));
    File.WriteAllBytes(path + ".png", renderer.RenderPng(scene, new ImageOptions()));
    Console.WriteLine(path);
}
return 0;

sealed class HostClasses : IDiagramClassResolver, IDiagramIconResolver, IDiagramImageResolver {
    private readonly GeometryImage _image = CreateImage();

    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
        // Keep decoded pixels immutable and alive while their scenes are used.
        bool found = reference is "host:status";
        image = found ? _image : default;
        return found;
    }

    private static GeometryImage CreateImage() {
        byte[] pixels = new byte[32 * 16 * 4];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 32; x++) {
                int at = (y * 32 + x) * 4;
                int color = x < 16 ? 0x2563eb : 0x15803d;
                pixels[at] = (byte)(color >> 16);
                pixels[at + 1] = (byte)(color >> 8);
                pixels[at + 2] = (byte)color;
                pixels[at + 3] = 255;
            }
        return new(32, 16, pixels);
    }

    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
        // These glyphs use the embedded face. Supply DiagramIcon.Face for an icon font
        // that the host measures and rasterizes through ILabelFontFace.
        icon = reference switch {
            "host attention" or "host:attention" => new() { Glyph = "!" },
            "host star" or "host:star" => new() { Glyph = "*" },
            _ => default,
        };
        return reference is "host attention" or "host:attention" or "host star" or "host:star";
    }

    public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
        // A real host can consult its own CSS context or reuse a cached class registry.
        // The resolver receives the original span and need not allocate a name string.
        style = name switch {
            "active" => new() {
                Stroke = TextColor.FromRgb(0x2563eb),
                Fill = TextColor.FromRgb(0xdbeafe),
                Color = TextColor.FromRgb(0x1e3a8a),
                Decoration = LabelDecoration.Bold,
                StrokeWidth = 2,
            },
            "done" => new() { Stroke = TextColor.FromRgb(0x15803d), Fill = TextColor.FromRgb(0xdcfce7), Color = TextColor.FromRgb(0x14532d) },
            "entry" => new() { Color = TextColor.FromRgb(0x2563eb), Decoration = LabelDecoration.Bold },
            _ => default,
        };
        return name is "active" or "done" or "entry";
    }
}
