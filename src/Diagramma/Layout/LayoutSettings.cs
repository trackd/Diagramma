namespace Diagramma.Layout;

/// <summary>
/// <see cref="PixelLayoutOptions"/> as the layouts pass them: a value, so that a type's own changes to it allocate nothing, with what
/// the source and the type add. The host's options say what each member means.
/// </summary>
internal readonly record struct LayoutSettings {
    public LayoutSettings() {
    }

    private LayoutSettings(PixelLayoutOptions options) : this() {
        Mode = options.Mode;
        Font = options.Font;
        FontResolver = options.FontResolver;
        ClassResolver = options.ClassResolver;
        IconResolver = options.IconResolver;
        ImageResolver = options.ImageResolver;
        ImageLabels = options.ImageLabels;
        ForPicture = options.ForPicture;
        DataAst = options.DataAst;
        IncludeSource = options.IncludeSource;
        Security = options.Security;
        IdPrefix = options.IdPrefix;
        NodeSpacing = options.NodeSpacing;
        RankSpacing = options.RankSpacing;
        EdgeSpacing = options.EdgeSpacing;
        Padding = options.Padding;
        Width = options.Width;
        MaxLabelLength = options.MaxLabelLength;
        MaxStyleEntries = options.MaxStyleEntries;
        MaxVertices = options.MaxVertices;
        ReadsSourceTheme = options.Theme is null;
        if ((options.Theme ?? options.DefaultTheme) is { } theme)
            Theme = DiagramTheme.ForLayout(theme);
        Background = options.Background;
        ThemeValueResolver = options.ThemeValueResolver;
        CellColumns = options.CellColumns;
        Now = options.Now;
        Culture = options.Culture;
        _maxNodes = options.MaxNodes;
        _maxEdges = options.MaxEdges;
        _maxDepth = options.MaxDepth;
        if (options.Margin is { } margin)
            Margin = margin;
        if (options.WrapWidth is { } wrap)
            WrapWidth = wrap;
    }

    /// <summary>The host's options, or the defaults for null. A limit the host left null stays the type's own.</summary>
    public static implicit operator LayoutSettings(PixelLayoutOptions? host) => new(host ?? PixelLayoutOptions.Default);

    public string? IdPrefix { get; init; }
    public LayoutMode Mode { get; init; } = LayoutMode.Pixels;
    public LabelFont Font { get; init; } = new();
    public ILabelFontResolver? FontResolver { get; init; }
    public IDiagramClassResolver? ClassResolver { get; init; }
    public IDiagramIconResolver? IconResolver { get; init; }
    public IDiagramImageResolver? ImageResolver { get; init; }
    public bool ImageLabels { get; init; }
    public bool ForPicture { get; init; }
    public bool DataAst { get; init; }
    /// <summary>The scene is drawn once and given back (<see cref="PixelScene.Once"/>), so it records in arrays of the shared pool and names no part that nothing asks for.</summary>
    internal bool DrawnOnce { get; init; }

    public bool IncludeSource { get; init; }
    public SecurityProfile? Security { get; init; }
    public float NodeSpacing { get; init; } = 50;
    public float RankSpacing { get; init; } = 50;
    public float EdgeSpacing { get; init; } = DefaultEdgeSpacing;
    internal const float DefaultEdgeSpacing = 20;
    public float Padding { get; init; } = 10;
    public float Margin {
        get => _margin;
        init {
            _margin = value;
            HasMargin = true;
        }
    }
    private readonly float _margin = 8;
    /// <summary>Whether the host set <see cref="Margin"/>; a type whose Mermaid margin is not 8 uses its own until then.</summary>
    internal bool HasMargin { get; private init; }
    public float WrapWidth {
        get => _wrapWidth;
        init {
            _wrapWidth = value;
            HasWrapWidth = true;
        }
    }
    private readonly float _wrapWidth = 200;
    /// <summary>Whether the host set <see cref="WrapWidth"/>; a type whose Mermaid wrap width is its own uses that until then.</summary>
    internal bool HasWrapWidth { get; private init; }
    public float? Width { get; init; }
    public int MaxNodes { get => _maxNodes ?? 2000; init => _maxNodes = value; }
    private readonly int? _maxNodes;
    public int MaxEdges { get => _maxEdges ?? 4000; init => _maxEdges = value; }
    private readonly int? _maxEdges;
    public int MaxLabelLength { get; init; } = 16_384;
    public int MaxStyleEntries { get; init; } = Mermaid.Diagrams.MermaidLimits.MaxStyleEntries;
    public int MaxVertices { get; init; } = 200_000;
    public int MaxDepth { get => _maxDepth ?? 32; init => _maxDepth = value; }
    private readonly int? _maxDepth;
    /// <summary>The theme, or null for the host's colours (<see cref="DiagramTheme.Terminal"/>).</summary>
    public DiagramTheme? Theme { get; init; } = DiagramTheme.SharedDefault;
    /// <summary>Whether a theme and its variables in the source count: the host named none of its own.</summary>
    public bool ReadsSourceTheme { get; init; } = true;
    public RgbaColor? Background { get; init; }
    public IThemeValueResolver? ThemeValueResolver { get; init; }
    internal IReadOnlyDictionary<string, string>? ResolvedThemeVariables { get; init; }
    internal string? ResolvedFontFamily { get; init; }
    /// <summary>Whether <see cref="Font"/> already draws the document's own <c>fontFamily</c> (ThemeReader.SourceFamily), so a type reads it no more.</summary>
    internal bool SourceFamilyApplied { get; init; }
    internal Mermaid.Diagrams.Json.JsonAppearance? JsonAppearance { get; init; }
    internal bool JsonThemeResolved { get; init; }
    /// <summary>Set while a diagram with embedded diagrams is arranged.</summary>
    internal Mermaid.Parsing.EmbeddingContext? Embedding { get; init; }
    /// <summary>The engine the source's <c>layout</c> asks for (<see cref="Mermaid.Parsing.Configuration.LayoutEngines"/>); the type's own by default.</summary>
    internal Pixels.GraphEngine Engine { get; init; }
    /// <summary>What the source's <c>swimlane</c> section changes, where <see cref="Engine"/> is the lanes engine.</summary>
    internal Pixels.Swimlanes.LaneTuning LaneTuning { get; init; }
    /// <summary>Where a class namespace's, ER group's or state composite's title sits (<c>groupTitlePosition</c>); unset keeps the type's place.</summary>
    internal Mermaid.Diagrams.Flowchart.GroupTitlePlace GroupTitlePlace { get; init; }
    /// <summary>Extra room between a graph's title and its drawing: a type's <c>titleTopMargin</c> less Mermaid 13's default 25.</summary>
    internal float TitleShift { get; init; }
    /// <summary>
    /// Set where the title is Mermaid 13's root title (shared svg/document.ts titleAt and titledViewBox): the room around it
    /// that the view grows by, in whole pixels. ER's is 8.
    /// </summary>
    internal float? RootTitlePad { get; init; }
    /// <summary>The drawing's front matter title, whose runs a layout's title takes (<see cref="CaptionRuns"/>).</summary>
    internal Mermaid.Parsing.Labels.MermaidLabelText Caption { get; init; }
    /// <summary>The styled runs of <paramref name="title"/> where it is the front matter title a layout was given, else null.</summary>
    internal List<Pixels.Drawing.PixelTextLine>? CaptionRuns(string? title) => title is not null && ReferenceEquals(title, Caption.Text) ? Caption.Runs : null;
    /// <summary>The source's <c>tidyTree.orientation</c>, for <see cref="Pixels.GraphEngine.TidyTree"/>.</summary>
    internal Pixels.Tree.TidyTreeOrientation TidyTreeOrientation { get; init; }
    /// <summary>The source's <c>grid</c> section and where its diagnostics go, for <see cref="Pixels.GraphEngine.Grid"/>.</summary>
    internal Pixels.Grid.GridRun? Grid { get; init; }
    public int CellColumns { get; init; } = 80;
    public DateTime? Now { get; init; }
    public CultureInfo? Culture { get; init; }

    /// <summary>
    /// The options a type draws with when its own defaults are higher than the shared ones: each budget the host did not set
    /// takes the type's value (<see cref="Mermaid.Diagrams.MermaidLimits.TypeDefaults"/>), and a budget the host set is kept.
    /// </summary>
    internal LayoutSettings WithTypeDefaults(int nodes, int edges, int depth) =>
        this with { MaxNodes = _maxNodes ?? nodes, MaxEdges = _maxEdges ?? edges, MaxDepth = _maxDepth ?? depth };

    /// <summary>What a width that is not allowed is told.</summary>
    internal const string WidthRule = "The width is a positive number of pixels.";

    internal void Validate() {
        if (Mode > LayoutMode.Cells)
            throw new ArgumentOutOfRangeException(nameof(Mode));
        Font.Validate();
        Theme?.Validate();
        Range(NodeSpacing, 0, 1000, nameof(NodeSpacing));
        Range(RankSpacing, 24, 1000, nameof(RankSpacing));
        Range(EdgeSpacing, 1, 1000, nameof(EdgeSpacing));
        Range(Padding, 0, 200, nameof(Padding));
        Range(Margin, 8, 1000, nameof(Margin));
        Range(WrapWidth, 1, 1_000_000, nameof(WrapWidth));
        if (Width is float available && (!float.IsFinite(available) || available <= 0))
            throw new ArgumentOutOfRangeException(nameof(Width), available, WidthRule);
        if (Background is { } page && (page.Rgb is < 0 or > 0xffffff || page.Alpha is not (0 or 255)))
            throw new ArgumentOutOfRangeException(nameof(Background));
        Security?.Validate();
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxNodes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxEdges, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxLabelLength, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxStyleEntries, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxVertices, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxDepth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(CellColumns, 8);

        static void Range(float value, float low, float high, string name) {
            if (!(value >= low && value <= high))
                throw new ArgumentOutOfRangeException(name);
        }
    }
}
