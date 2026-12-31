using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

internal static partial class EventModelingLayout {
    private sealed class Lane(int band, string? space, int index, int order) {
        internal readonly int Band = band, Index = index, Order = order;
        internal readonly string? Namespace = space;
        internal float Right, X, Y, Width, Height;
        /// <summary>Its place among the lanes and the middle of its turned title, under <c>layout: swimlane</c> only.</summary>
        internal int Place;
        internal Vector2? Title;
        internal readonly List<int> Boxes = [];
        internal readonly string Label = space is null ? band switch { 0 => "UI/Automation", 1 => "Command/Read Model", _ => "Events" }
            : (band switch { 0 => "UI/A: ", 1 => "C/RM: ", _ => "Stream: " }) + space;
    }

    private sealed class Relation(int source, int target, SourceSpan span) {
        internal readonly int Source = source, Target = target;
        internal readonly SourceSpan Span = span;
        internal float Channel, FromX, ToX;
    }

    private sealed class Box(EventModelingFrame frame, Lane lane, string id, string name, PixelText text) {
        internal readonly EventModelingFrame Frame = frame;
        internal readonly Lane Lane = lane;
        internal readonly string Id = id;
        internal readonly string Name = name;
        internal readonly PixelText Text = text;
        internal List<(string Text, float Indent, float Width)> Data = [];
        internal float DataWidth, DataHeight;
        internal float X, Y, Width, Height;
        internal int Part;
    }

    /// <summary>The theme variables the drawing reads its colours from.</summary>
    private readonly struct Palette(IReadOnlyDictionary<string, string> variables) {
        internal RgbaColor Color(string key, int fallback) => ColorInk(key, new RgbaColor(fallback));
        internal bool HasColor(string key) => variables.TryGetValue(key, out string? value) && CssColor.TryRead(value, out _);
        internal RgbaColor ColorInk(string key, RgbaColor fallback) =>
            variables.TryGetValue(key, out string? value) && CssColor.TryRead(value, out RgbaColor ink) ? ink : fallback;
        internal float Size(string key, float fallback) =>
            variables.TryGetValue(key, out string? value) && EventModelingConfiguration.TrySize(value, out float size) ? size : fallback;
        internal bool Bold(string key, bool fallback) =>
            variables.TryGetValue(key, out string? value) && EventModelingConfiguration.TryWeight(value, out bool bold) ? bold : fallback;
    }

    /// <summary>What the stages of <c>Arrange</c> hand on: the chart, the lanes, boxes and relations, and the frame.</summary>
    private struct LowerState {
        internal PixelChart Chart;
        internal PixelSceneBuilder Scene;
        internal LayoutSettings Layout;
        internal Palette Palette;
        internal float Padding, LineHeight, HeaderWidth, RightPadding, Right, Width, Height;
        internal float BoxRadius, LaneRadius, BoxStroke, RelationStroke, LaneSpacing;
        internal bool Indigo, Dark, NameBold, LaneBold;
        internal LabelFont LaneFont, Mono;
        internal List<Lane> Lanes;
        internal List<Box> Boxes;
        internal Dictionary<string, int> ById;
        internal List<Relation> Relations;
        internal List<List<Vector2>> Routes;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        (float padding, bool useMaxWidth, float? fontSize, LabelFont font, IReadOnlyDictionary<string, string> variables) = EventModelingConfiguration.EventModeling(document, options);
        // The indigo family (default, dark) has its own colours; its lengths are in the tokens.
        ThemeTokens themeTokens = options.Theme?.Tokens ?? ThemeTokens.Classic;
        EventModelingTokens tokens = themeTokens.EventModeling;
        bool indigo = themeTokens.Family == ThemeFamily.Indigo;
        float sizeOverride = fontSize ?? themeTokens.Font(options.Font).Size;
        LayoutSettings layout = options with { Font = font with { Size = sizeOverride } };
        var chart = new PixelChart(layout, null);
        // A lane's label is bold in the body font, as v12's; the indigo family's is a 12 px semibold (drawn bold) with 0.4 px
        // between its letters. A box name is bold too, but regular in the indigo family (emNameFontWeight). The indigo family
        // rounds a box by 8 and draws boxes and relations 1.5 px wide; the classic family keeps v12's 3 and 1 px. An authored
        // theme variable wins over its family's value.
        var palette = new Palette(variables);
        LabelFont laneFont = chart.Font with { Size = palette.Size("emSwimlaneLabelFontSize", tokens.LaneFontSize ?? chart.Font.Size) };
        float lineHeight = layout.Font.LineHeight;
        (scene, size) = (chart.Scene, default);
        scene.UseMaxWidth = useMaxWidth;
        var state = new LowerState {
            Chart = chart,
            Scene = scene,
            Layout = layout,
            Palette = palette,
            Padding = padding,
            LineHeight = lineHeight,
            Indigo = indigo,
            LaneFont = laneFont,
            Lanes = [],
            Boxes = [],
            BoxRadius = palette.Size("emBoxRadius", tokens.BoxRadius),
            LaneRadius = palette.Size("emSwimlaneRadius", 3),
            BoxStroke = SceneStroke(palette.Size("emBoxStrokeWidth", tokens.StrokeWidth)),
            RelationStroke = SceneStroke(palette.Size("emRelationStrokeWidth", tokens.StrokeWidth)),
            LaneSpacing = palette.Size("emSwimlaneLabelLetterSpacing", tokens.LaneLetterSpacing),
            NameBold = palette.Bold("emNameFontWeight", tokens.NameBold),
            LaneBold = palette.Bold("emSwimlaneLabelFontWeight", true),
        };
        if (!MeasureBoxes(document, in options, ref state))
            return false;
        bool swimlanes = options.Engine == GraphEngine.Swimlane;
        ShiftLanes(in options, ref state);
        if (!Relate(document, in options, ref state) || !(swimlanes ? ArrangeLanes(document, in options, ref state) : Frame(document, ref state)))
            return false;
        DrawLanes(in options, ref state);
        foreach (Box box in state.Boxes)
            box.Part = scene.Part(ScenePartKind.Node, box.Id, box.Name, sourceSpan: box.Frame.Node.Span);
        if (!swimlanes)
            Route(ref state);
        DrawBoxes(document, in options, ref state);
        chart.Finish(state.Width, state.Height);
        size = chart.Size;
        return true;
    }

    /// <summary>
    /// The width the scene is given for a theme line width: the scene draws a width 1.25 times as wide, v12's 1 px line
    /// included, so a width of up to 1 is passed as it is and a wider one is passed as the width it is drawn at.
    /// </summary>
    private static float SceneStroke(float width) => MathF.Max(MathF.Min(width, 1), width / 1.25f);

    /// <summary>A lane label's width: its text in the lane font, and the letter spacing after each of its characters.</summary>
    private static float LaneLabelWidth(string label, LabelFont laneFont, bool bold, float spacing) {
        float width = laneFont.Measure(label, bold);
        if (spacing == 0)
            return width;
        int characters = 0;
        foreach (Rune _ in label.EnumerateRunes())
            characters++;
        return width + (characters * spacing);
    }

    /// <summary>Each frame's lane, box and data lines, the boxes in source order along their lanes.</summary>
    private static bool MeasureBoxes(MermaidDocument document, in LayoutSettings options, ref LowerState state) {
        LayoutSettings layout = state.Layout;
        float padding = state.Padding, lineHeight = state.LineHeight;
        bool indigo = state.Indigo;
        LabelFont laneFont = state.LaneFont;
        List<Lane> lanes = state.Lanes;
        List<Box> boxes = state.Boxes;
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        var dataBlocks = new Dictionary<string, (string Text, SourceSpan Span)>(StringComparer.Ordinal);
        foreach (EventModelingDataBlock block in document.Descendants<EventModelingDataBlock>()) {
            foreach (EventModelingData data in block.Data) {
                dataBlocks.TryAdd(block.GetNameText(), (data.GetValueText(), data.TextSpan));
                break;
            }
        }
        LabelFont mono = layout.Font with { Kind = LabelFontKind.Monospace, Face = null, AuthoredFamily = null };
        bool monoResolved = false;
        HashSet<SourceSpan>? warnedData = null;
        Dictionary<string, (List<(string Text, float Indent, float Width)> Lines, float Width, float WrapWidth)>? dataLayouts = null;
        float headerWidth = 0;
        int nextLane = 0;
        int[] nextIndex = [1, 101, 201];
        foreach (EventModelingFrame frame in document.Descendants<EventModelingFrame>()) {
            if (boxes.Count >= options.MaxNodes) {
                document.Error(frame.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "frames", host: true));
                return false;
            }
            ReadOnlySpan<char> nameSpan = frame.Name;
            if (!EventModelingParser.IsPlainName(nameSpan))
                nameSpan = frame.GetNameText().AsSpan();
            int dot = nameSpan.IndexOf('.');
            bool qualified = dot >= 0 && !nameSpan[(dot + 1)..].Contains('.');
            ReadOnlySpan<char> space = qualified ? nameSpan[..dot] : default;
            string label = (qualified ? nameSpan[(dot + 1)..] : nameSpan).ToString();
            int band = frame.Kind switch { EventModelingKind.Ui or EventModelingKind.Processor => 0, EventModelingKind.Command or EventModelingKind.ReadModel => 1, _ => 2 };
            Lane? lane = null;
            foreach (Lane candidate in lanes) {
                if (candidate.Band == band && (qualified
                    ? candidate.Namespace is not null && space.SequenceEqual(candidate.Namespace.AsSpan())
                    : candidate.Namespace is null)) {
                    lane = candidate;
                    break;
                }
            }
            if (lane is null) {
                int index = qualified ? nextIndex[band]++ : band * 100;
                lane = new Lane(band, qualified ? space.ToString() : null, index, nextLane++);
                headerWidth = MathF.Max(headerWidth, LaneLabelWidth(lane.Label, laneFont, state.LaneBold, state.LaneSpacing));
                lanes.Add(lane);
            }
            float nameWidth = 430;
            if (options.Width is float hostWidth) {
                float minimum = MathF.Max(160, layout.Font.Size * 8);
                // A title turned along its lane takes a line's height of the width.
                float header = options.Engine == GraphEngine.Swimlane ? laneFont.LineHeight : headerWidth + 50;
                nameWidth = MathF.Min(nameWidth, MathF.Max(minimum, hostWidth - (padding * 2) - header - 25 - 40));
            }
            PixelText text = new(label.AsMemory(), layout.Font, nameWidth, bold: state.NameBold, lineHeight, breakLongWords: true, javascriptWhitespace: true);
            var box = new Box(frame, lane, frame.GetIdText(), label, text);
            string? content = null;
            SourceSpan contentSpan = default;
            ReadOnlySpan<char> dataReference = frame.DataReference;
            if (dataReference.Contains("%%{", StringComparison.Ordinal))
                dataReference = frame.GetDataReferenceText().AsSpan();
            if (frame.HasDataReference && dataBlocks.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(dataReference, out (string Text, SourceSpan Span) referenced)) {
                (content, contentSpan) = referenced;
            }
            else {
                foreach (EventModelingData inline in frame.InlineData) {
                    content = inline.GetValueText();
                    contentSpan = inline.TextSpan;
                    break;
                }
            }
            if (!string.IsNullOrEmpty(content)) {
                if (!SceneParser.IsXmlText(content.AsSpan()) && (warnedData ??= []).Add(contentSpan)) {
                    document.Report(DiagnosticSeverity.Warning, contentSpan, DiagnosticCode.NotRendered,
                        DiagnosticMessages.EventModelingInvalidXmlText.AsSpan(), default);
                }

                if (!monoResolved) {
                    ILabelFontFace? face = options.FontResolver?.Resolve("monospace", LabelFontKind.Monospace);
                    if (face is not null && string.IsNullOrWhiteSpace(face.Family))
                        throw new InvalidOperationException("The font face must have a CSS family.");
                    mono = mono with { Face = face };
                    monoResolved = true;
                }
                dataLayouts ??= new(StringComparer.Ordinal);
                if (dataLayouts.TryGetValue(content, out (List<(string Text, float Indent, float Width)> Lines, float Width, float WrapWidth) cached) && cached.WrapWidth == nameWidth) {
                    (box.Data, box.DataWidth) = (cached.Lines, cached.Width);
                }
                else {
                    foreach (Range lineRange in content.AsSpan().Split('\n')) {
                        ReadOnlyMemory<char> line = content.AsMemory()[lineRange];
                        ReadOnlySpan<char> body = JavaScriptWhitespace.TrimStart(line.Span);
                        int prefix = line.Length - body.Length;
                        float indent = MathF.Min(mono.Measure(line.Span[..prefix]), 215);
                        float wrapWidth = nameWidth < 430 ? MathF.Max(mono.Size * 4, nameWidth - indent) : 430 - indent;
                        ReadOnlyMemory<char> bodyMemory = line[prefix..];
                        foreach (Range segmentRange in bodyMemory.Span.Split('\r')) {
                            PixelText wrapped = new(bodyMemory[segmentRange], mono, wrapWidth, bold: false, lineHeight, breakLongWords: true, javascriptWhitespace: true, mermaidData: true);
                            foreach ((string textLine, float lineWidth) in wrapped.Lines) {
                                box.Data.Add((textLine, indent, lineWidth));
                                box.DataWidth = MathF.Max(box.DataWidth, indent + lineWidth);
                            }
                        }
                    }
                    dataLayouts[content] = (box.Data, box.DataWidth, nameWidth);
                }
                box.DataHeight = box.Data.Count * lineHeight;
            }
            float combinedHeight = text.Size.Y + (box.Data.Count > 0 ? lineHeight + box.DataHeight : 0);
            box.Width = MathF.Max(MathF.Max(text.Size.X, box.DataWidth) + 20, 80) + 20;
            box.Height = MathF.Max(combinedHeight + 20, 80) + 20;
            box.X = boxes.Count == 0 ? padding + 250 : MathF.Max(boxes[^1].X + boxes[^1].Width - 70, lane.Right == 0 ? 0 : lane.Right + 10);
            lane.Right = box.X + box.Width;
            lane.Height = MathF.Max(lane.Height, box.Height);
            byId.TryAdd(box.Id, boxes.Count);
            lane.Boxes.Add(boxes.Count);
            boxes.Add(box);
        }
        state.Mono = mono;
        state.ById = byId;
        state.HeaderWidth = headerWidth;
        return true;
    }

    /// <summary>Orders the lanes and moves everything right of the widest lane label.</summary>
    private static void ShiftLanes(in LayoutSettings options, ref LowerState state) {
        List<Lane> lanes = state.Lanes;
        List<Box> boxes = state.Boxes;
        float padding = state.Padding, headerWidth = state.HeaderWidth;
        lanes.Sort(static (a, b) => a.Index != b.Index ? a.Index.CompareTo(b.Index) : a.Order.CompareTo(b.Order));
        float shift = MathF.Max(0, padding + 50 + headerWidth - (padding + 250)), naturalRight = 0;
        foreach (Lane lane in lanes) {
            naturalRight = MathF.Max(naturalRight, lane.Right);
        }
        float rightPadding = lanes.Count > 0 ? 25 : 0;
        if (boxes.Count > 0 && headerWidth < 200 && options.Width is float available
            && naturalRight + shift + rightPadding + padding > available) {
            shift = 50 + headerWidth - 250;
        }

        if (shift != 0) {
            foreach (Box box in boxes)
                box.X += shift;
            foreach (Lane lane in lanes)
                lane.Right += shift;
        }
        state.RightPadding = rightPadding;
    }

    /// <summary>The relations: each frame's sources, or else the box before its run on the lane.</summary>
    private static bool Relate(MermaidDocument document, in LayoutSettings options, ref LowerState state) {
        List<Box> boxes = state.Boxes;
        Dictionary<string, int> byId = state.ById;
        List<Relation> relations = state.Relations = [];
        int edges = 0, runStart = 0;
        for (int target = 0; target < boxes.Count; target++) {
            Box end = boxes[target];
            if (target > 0 && boxes[target - 1].Lane != end.Lane)
                runStart = target;
            List<(int Index, SourceSpan Span)>? explicitSources = null;
            HashSet<int>? seenSources = null;
            int firstSource = -1;
            SourceSpan firstSpan = default;
            bool hasSources = false;
            foreach (EventModelingSource source in end.Frame.Sources) {
                hasSources = true;
                if (++edges > options.MaxEdges) {
                    document.Error(source.Node.Span, DiagnosticCode.TooManyEdges, Cap.Edges(options.MaxEdges, "links", host: true));
                    return false;
                }
                ReadOnlySpan<char> sourceId = source.Id;
                if (sourceId.Contains("%%{", StringComparison.Ordinal))
                    sourceId = source.GetIdText().AsSpan();
                if (!byId.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(sourceId, out int index) || index > target) {
                    continue;
                }
                if (firstSource < 0) {
                    firstSource = index;
                    firstSpan = source.Node.Span;
                }
                else if (explicitSources is null) {
                    if (index != firstSource) {
                        explicitSources = [(firstSource, firstSpan), (index, source.Node.Span)];
                        seenSources = [firstSource, index];
                    }
                }
                else if (seenSources!.Add(index)) {
                    explicitSources.Add((index, source.Node.Span));
                }
            }
            if (!hasSources && !end.Frame.IsReset) {
                int previous = runStart - 1;
                if (previous >= 0) {
                    if (++edges > options.MaxEdges) {
                        document.Error(end.Frame.Node.Span, DiagnosticCode.TooManyEdges, Cap.Edges(options.MaxEdges, "links", host: true));
                        return false;
                    }
                    relations.Add(new Relation(previous, target, default));
                }
            }
            if (explicitSources is not null) {
                explicitSources.Sort(static (left, right) => left.Index.CompareTo(right.Index));
                foreach ((int source, SourceSpan span) in explicitSources)
                    relations.Add(new Relation(source, target, span));
            }
            else if (firstSource >= 0) {
                relations.Add(new Relation(firstSource, target, firstSpan));
            }
        }
        return true;
    }

    /// <summary>Plans the channels under the boxes, stacks the lanes and sizes the frame; false when it is too large.</summary>
    private static bool Frame(MermaidDocument document, ref LowerState state) {
        List<Lane> lanes = state.Lanes;
        float padding = state.Padding, rightPadding = state.RightPadding;
        PlanUnder(lanes, state.Boxes, state.Relations);
        float y = padding, right = 0;
        foreach (Lane lane in lanes) {
            lane.Y = y;
            lane.Height = MathF.Max(70, lane.Height) + 30;
            y += lane.Height + 10;
            right = MathF.Max(right, lane.Right);
        }
        state.Right = right;
        foreach (Lane lane in lanes)
            (lane.X, lane.Width) = (padding, right + rightPadding - padding);
        return FitsPixels(document, MathF.Max(padding * 2, right + rightPadding + padding), MathF.Max(padding * 2, y - 10 + padding), ref state);
    }

    /// <summary>Sets the frame's size; false, and said so, when it is larger than a drawing can be.</summary>
    private static bool FitsPixels(MermaidDocument document, float width, float height, ref LowerState state) {
        // All drawing backends use an integer frame size. Reject an unrenderable
        // scene here so callers receive a source diagnostic instead of a later
        // checked-conversion overflow in GetSize, SVG or raster output.
        const float integerPixelLimit = 2147483648f;
        if (!(width >= 0 && width < integerPixelLimit && height >= 0 && height < integerPixelLimit)) {
            document.Report(DiagnosticSeverity.Error, document.Root.Span, DiagnosticCode.LayoutFailed,
                "Event modeling image dimensions exceed the supported integer pixel range; reduce padding, font size or content.".AsSpan(), default);
            return false;
        }
        (state.Width, state.Height) = (width, height);
        return true;
    }

    /// <summary>The lanes' fills, strokes and labels.</summary>
    private static void DrawLanes(in LayoutSettings options, ref LowerState state) {
        PixelChart chart = state.Chart;
        PixelSceneBuilder scene = state.Scene;
        Palette palette = state.Palette;
        bool indigo = state.Indigo;
        LabelFont laneFont = state.LaneFont;
        DiagramTheme? theme = options.Theme;
        bool dark = theme is not null && (theme.IsDark ?? (((((theme.Background.Rgb >> 16) & 255) * 299) + (((theme.Background.Rgb >> 8) & 255) * 587) + ((theme.Background.Rgb & 255) * 114)) < 128000));
        state.Dark = dark;
        // Mermaid 13's indigo family (default, dark) has its own lane look: a tinted lane, and a muted 12 px label
        // (emSwimlaneLabelColor); the classic family labels a lane in emTextColor.
        // Under `layout: swimlane` each lane has its slot of the palette, as a flowchart's (render/paint.ts laneSlot), where the
        // theme has one; a dark theme's has outlines only. A colour the author gives the lanes wins, which 13's slot hides.
        bool slots = options.Engine == GraphEngine.Swimlane && theme?.ReduxColorSlots == true;
        for (int i = 0; i < state.Lanes.Count; i++) {
            Lane lane = state.Lanes[i];
            float x = lane.X, laneWidth = lane.Width;
            SceneStyle slot = slots ? DiagramTheme.ReduxNodeStyle(i) : default;
            RgbaColor laneFill = slots && !dark && !palette.HasColor("emSwimlaneBackgroundOdd") ? new RgbaColor(slot.Fill.Rgb) : palette.Color("emSwimlaneBackgroundOdd", indigo ? dark ? 0x191a28 : 0xfafafc
                : theme is not null && dark ? ThemeVariables.Adjust(theme.Background.Rgb, 0, 0, 5) : 0xfafafa);
            if (theme is not null)
                chart.Fill(x, lane.Y, laneWidth, lane.Height, laneFill.Rgb, laneFill.Alpha, radius: state.LaneRadius);
            RgbaColor laneStroke = slots && !palette.HasColor("emSwimlaneBackgroundStroke") ? new RgbaColor(slot.Stroke.Rgb) : palette.Color("emSwimlaneBackgroundStroke", theme is null ? PixelScene.Foreground : indigo ? dark ? 0x2a2c45 : 0xe9eaf4
                : dark ? ThemeVariables.Adjust(theme.Background.Rgb, 0, 0, 12) : 0xf0f0f0);
            scene.StrokeRectangle(new(x, lane.Y), new(x + laneWidth, lane.Y + lane.Height), state.LaneRadius, laneStroke, 1);
            // An authored label color wins; else emTextColor where the author set it on a classic theme, else the family's ink.
            RgbaColor laneText = palette.HasColor("emSwimlaneLabelColor") ? palette.Color("emSwimlaneLabelColor", 0)
                : indigo ? new RgbaColor(dark ? 0xa9acd0 : 0x5b5e78) : palette.Color("emTextColor", (theme?.Text ?? PixelScene.Foreground).Rgb);
            // Kept from before Mermaid 13: an authored lane fill with no authored label ink takes black or white where its ink does not read on it
            // (Mermaid keeps its muted ink, which can vanish on a dark lane).
            if (theme is not null && palette.HasColor("emSwimlaneBackgroundOdd") && !palette.HasColor("emSwimlaneLabelColor") && (indigo || !palette.HasColor("emTextColor")))
                laneText = new RgbaColor(PixelChart.ReadableOn(laneText.Rgb, Composite(laneFill, theme.Background.Rgb)));
            if (lane.Title is { } title) {
                chart.Put(lane.Label, laneFont, title.X, title.Y, laneFont.Measure(lane.Label, state.LaneBold, state.LaneSpacing), laneText.Rgb,
                    state.LaneBold ? LabelDecoration.Bold : LabelDecoration.None, GeometryAnchor.Middle, rotation: -90, alpha: laneText.Alpha, letterSpacing: state.LaneSpacing);
                continue;
            }
            // Mermaid 13's label stands on a line 30 px down (metrics.ts laneLabelY); its middle is a third of its size above that.
            float labelY = lane.Y + MathF.Max(30 - (0.3465f * laneFont.Size), (chart.Line / 2) + 5);
            chart.Put(lane.Label, laneFont, x + 30, labelY, laneFont.Measure(lane.Label, state.LaneBold, state.LaneSpacing), laneText.Rgb,
                state.LaneBold ? LabelDecoration.Bold : LabelDecoration.None, alpha: laneText.Alpha, letterSpacing: state.LaneSpacing);
        }
    }

    /// <summary>The boxes with their names and data, then the relations with their hops and arrowheads.</summary>
    private static void DrawBoxes(MermaidDocument document, in LayoutSettings options, ref LowerState state) {
        PixelChart chart = state.Chart;
        PixelSceneBuilder scene = state.Scene;
        Palette palette = state.Palette;
        List<Box> boxes = state.Boxes;
        List<Relation> relations = state.Relations;
        List<List<Vector2>> routes = state.Routes;
        float lineHeight = state.LineHeight;
        bool indigo = state.Indigo, dark = state.Dark;
        LabelFont mono = state.Mono;
        DiagramTheme? theme = options.Theme;
        string? hopStyle = ThemeReader.LineHops(document);
        RgbaColor canvasLine = palette.Color("canvasLineColor", (theme?.CanvasLine ?? theme?.Line ?? PixelScene.Foreground).Rgb);
        float boxRadius = state.BoxRadius, boxStroke = state.BoxStroke, relationStroke = state.RelationStroke;
        foreach (Box box in boxes) {
            (int fill, int stroke) = indigo && theme is not null ? IndigoColors(box.Frame.Kind, theme, dark) : Colors(box.Frame.Kind, dark);
            (string fillKey, string strokeKey) = box.Frame.Kind switch {
                EventModelingKind.Ui => ("emUiFill", "emUiStroke"),
                EventModelingKind.Processor => ("emProcessorFill", "emProcessorStroke"),
                EventModelingKind.Command => ("emCommandFill", "emCommandStroke"),
                EventModelingKind.ReadModel => ("emReadModelFill", "emReadModelStroke"),
                _ => ("emEventFill", "emEventStroke"),
            };
            RgbaColor boxFill = palette.Color(fillKey, fill);
            RgbaColor textColor = palette.Color("emTextColor", (theme?.Text ?? PixelScene.Foreground).Rgb);
            if (theme is not null && palette.HasColor(fillKey) && !palette.HasColor("emTextColor")) {
                RgbaColor laneFill = palette.Color("emSwimlaneBackgroundOdd", dark ? ThemeVariables.Adjust(theme.Background.Rgb, 0, 0, 5) : 0xfafafa);
                textColor = new RgbaColor(PixelChart.ReadableOn(textColor.Rgb, Composite(boxFill, Composite(laneFill, theme.Background.Rgb))));
            }
            if (theme is not null)
                chart.Fill(box.X, box.Y, box.Width, box.Height, boxFill.Rgb, boxFill.Alpha, radius: boxRadius);
            scene.StrokeRectangle(new(box.X, box.Y), new(box.X + box.Width, box.Y + box.Height), boxRadius,
                palette.Color(strokeKey, theme is null ? PixelScene.Foreground : stroke), boxStroke);
            scene.Area(box.Part, new(box.X, box.Y), new(box.X + box.Width, box.Y + box.Height));
            float heightOfText = box.Text.Size.Y + (box.Data.Count > 0 ? lineHeight + box.DataHeight : 0);
            float textTop = box.Y + ((box.Height - heightOfText) / 2);
            chart.Block(box.Text, box.X + (box.Width / 2), textTop, GeometryAnchor.Middle, textColor.Rgb, state.NameBold ? LabelDecoration.Bold : LabelDecoration.None, lineHeight, textColor.Alpha);
            float dataY = textTop + box.Text.Size.Y + lineHeight + (lineHeight / 2);
            foreach ((string textLine, float indent, float lineWidth) in box.Data) {
                chart.Put(textLine, mono, box.X + 20 + indent, dataY, lineWidth, textColor.Rgb, alpha: textColor.Alpha, lineHeight: lineHeight);
                dataY += lineHeight;
            }
        }
        chart.EmitLabels();
        // `eventmodeling.curve`, then the top-level `curve`; an unknown name draws rounded and warns. Neither set is the
        // layout's own points (Mermaid 13 diagram-eventmodeling/src/render/curve.ts relationCurve).
        ThemeReader.CurveSetting curveSetting = ThemeReader.TypeCurve(document);
        ThemeReader.CurveKind? curveKind = curveSetting.Kind switch {
            ThemeReader.CurveKind.Absent or ThemeReader.CurveKind.Null => null,
            ThemeReader.CurveKind.Unsupported => ThemeReader.CurveKind.Rounded,
            _ => curveSetting.Kind,
        };
        // Hops go over straight runs alone, as in Mermaid 13: those of a curved line are sought each as a route of its own, from `firstRun` on.
        List<Vector2>[]? curves = curveKind is not null && hopStyle is not null ? new List<Vector2>[relations.Count] : null;
        List<List<Vector2>> hopRoutes = routes;
        int[]? firstRun = null;
        if (curves is not null) {
            (hopRoutes, firstRun) = ([], new int[relations.Count]);
            for (int edge = 0; edge < relations.Count; edge++) {
                firstRun[edge] = hopRoutes.Count;
                if (relations[edge].Source == relations[edge].Target) {
                    hopRoutes.Add(routes[edge]);
                }
                else {
                    Curve(edge, curves[edge] = []);
                    for (int at = 0; at + 3 < curves[edge].Count; at += 3) {
                        if (EventModelingCurve.IsRun(curves[edge], at))
                            hopRoutes.Add([curves[edge][at], curves[edge][at + 3]]);
                    }
                }
            }
        }
        Dictionary<(int Edge, int Segment), List<LineHops.Hop>>? hops = hopStyle is null ? null : LineHops.Find(hopRoutes);
        List<Vector2>? curved = null;
        for (int edge = 0; edge < relations.Count; edge++) {
            Relation relation = relations[edge];
            Box begin = boxes[relation.Source], end = boxes[relation.Target];
            SourceSpan span = relation.Span;
            List<Vector2> route = routes[edge];
            RgbaColor color = palette.ColorInk("emRelationStroke", canvasLine);
            int part = scene.Part(ScenePartKind.Edge, string.Empty, string.Empty, begin.Part, end.Part, true, span.IsEmpty ? null : span,
                ast: span.IsEmpty ? AstName.None : null);
            Vector2 tip = route[^1], delta = tip - route[^2];
            Vector2 along = delta == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(delta);
            // With a curve set every relation but a self relation is drawn by the shared route path, which stops at the
            // head's base, and the head follows the end of that path (Mermaid 13 render.ts drawRelation, D760).
            if (curveKind is not null && relation.Source != relation.Target) {
                along = Curve(edge, curved ??= []);
                Span<Vector2> line = CollectionsMarshal.AsSpan(curved);
                // What is drawn up to; a run with hops ends the piece before it.
                int drawn = 0;
                if (firstRun is not null) {
                    int run = firstRun[edge];
                    for (int at = 0; at + 3 < line.Length; at += 3) {
                        if (!EventModelingCurve.IsRun(curved, at) || !hops!.TryGetValue((run++, 0), out List<LineHops.Hop>? runHops))
                            continue;
                        if (at > drawn)
                            scene.StrokeBezier(line[drawn..(at + 1)], color, relationStroke);
                        DrawHops(scene, line[at], line[at + 3], runHops, color, hopStyle == "arc", relationStroke);
                        drawn = at + 3;
                    }
                }
                if (drawn + 3 < line.Length)
                    scene.StrokeBezier(line[drawn..], color, relationStroke);
            }
            else {
                for (int i = 1; i < route.Count; i++) {
                    if (hops is not null && hops.TryGetValue((firstRun?[edge] ?? edge, i - 1), out List<LineHops.Hop>? segmentHops))
                        DrawHops(scene, route[i - 1], route[i], segmentHops, color, hopStyle == "arc", relationStroke);
                    else
                        scene.StrokeLine(route[i - 1], route[i], color, relationStroke);
                }
            }
            scene.Line(part, [.. route]);
            Vector2 side = new(-along.Y, along.X);
            scene.FillPolygon([tip, tip - (along * 10) + (side * 3.5f), tip - (along * 10) - (side * 3.5f)],
                palette.ColorInk("emArrowhead", palette.ColorInk("emRelationStroke", canvasLine)));
        }

        Vector2 Curve(int edge, List<Vector2> curve) {
            Relation relation = relations[edge];
            return EventModelingCurve.Draw(CollectionsMarshal.AsSpan(routes[edge]), boxes[relation.Source].Lane == boxes[relation.Target].Lane && relation.Channel <= 0,
                relation.Channel > 0, curveKind!.Value, curve);
        }
    }

    private static int Composite(RgbaColor ink, int background) {
        int alpha = ink.Alpha, inverse = 255 - alpha;
        int red = ((((ink.Rgb >> 16) & 255) * alpha) + (((background >> 16) & 255) * inverse) + 127) / 255;
        int green = ((((ink.Rgb >> 8) & 255) * alpha) + (((background >> 8) & 255) * inverse) + 127) / 255;
        int blue = (((ink.Rgb & 255) * alpha) + ((background & 255) * inverse) + 127) / 255;
        return (red << 16) | (green << 8) | blue;
    }

    private static void DrawHops(PixelSceneBuilder scene, Vector2 start, Vector2 end, List<LineHops.Hop> hops, RgbaColor ink, bool arc, float width) {
        var direction = Vector2.Normalize(end - start);
        Vector2 normal = new(direction.Y, -direction.X);
        if (MathF.Abs(direction.X) >= MathF.Abs(direction.Y) ? normal.Y > 0 : normal.X < 0)
            normal = -normal;
        Vector2 cursor = start;
        const float kappa = 0.55228475f;
        foreach (LineHops.Hop hop in hops) {
            Vector2 center = start + (direction * hop.Distance);
            Vector2 before = center - (direction * hop.HalfWidth), after = center + (direction * hop.HalfWidth);
            scene.StrokeLine(cursor, before, ink, width);
            if (arc) {
                Vector2 top = center + (normal * hop.Height);
                scene.StrokeBezier([before, before + (normal * (kappa * hop.Height)),
                    top - (direction * (kappa * hop.HalfWidth)), top,
                    top + (direction * (kappa * hop.HalfWidth)), after + (normal * (kappa * hop.Height)), after], ink, width);
            }
            cursor = after;
        }
        scene.StrokeLine(cursor, end, ink, width);
    }

    private static void PlanUnder(List<Lane> lanes, List<Box> boxes, List<Relation> relations) {
        bool needed = false;
        foreach (Relation relation in relations) {
            if (relation.Source == relation.Target || (relation.Target - relation.Source > 1
                && boxes[relation.Source].Lane == boxes[relation.Target].Lane)) {
                needed = true;
                break;
            }
        }

        if (!needed)
            return;
        var looped = new HashSet<int>();
        foreach (Relation relation in relations) {
            if (relation.Source != relation.Target)
                continue;
            Box box = boxes[relation.Source];
            looped.Add(relation.Source);
            box.Lane.Height = MathF.Max(box.Lane.Height, box.Height + 25);
        }
        foreach (Lane lane in lanes) {
            var positions = new Dictionary<int, int>();
            for (int i = 0; i < lane.Boxes.Count; i++)
                positions.Add(lane.Boxes[i], i);
            float[] taken = new float[lane.Boxes.Count];
            Relation[] arcs = relations.Where(r => boxes[r.Source].Lane == lane && boxes[r.Target].Lane == lane &&
                    positions[r.Target] - positions[r.Source] > 1)
                .OrderBy(r => positions[r.Target] - positions[r.Source]).ThenBy(r => positions[r.Source]).ToArray();
            foreach (Relation arc in arcs) {
                int first = positions[arc.Source], last = positions[arc.Target];
                float depth = 0;
                for (int i = first; i <= last; i++) {
                    int index = lane.Boxes[i];
                    float bottom = 15 + boxes[index].Height;
                    depth = MathF.Max(depth, bottom + 25);
                    if (looped.Contains(index))
                        depth = MathF.Max(depth, bottom + 35);
                    if (i < last && taken[i] > 0)
                        depth = MathF.Max(depth, taken[i] + 10);
                }
                for (int i = first; i < last; i++)
                    taken[i] = depth;
                arc.Channel = depth;
                lane.Height = MathF.Max(lane.Height, depth - 15);
            }
            foreach (int index in lane.Boxes) {
                Box box = boxes[index];
                Relation[] ends = arcs.Where(a => a.Source == index || a.Target == index)
                    .OrderBy(a => a.Source == index ? 1 : 0)
                    .ThenBy(a => a.Source == index ? -a.Channel : a.Channel).ToArray();
                for (int i = 0; i < ends.Length; i++) {
                    float x = box.X + (box.Width / 3) + (box.Width / 3 * (i + 1) / (ends.Length + 1));
                    if (ends[i].Source == index)
                        ends[i].FromX = x;
                    else
                        ends[i].ToX = x;
                }
            }
        }
    }

    /// <summary>
    /// Mermaid 13's indigo family (D909): a screen and a processor are the theme's box (mainBkg, nodeBorder); a command,
    /// an event and a read model are the tint and outline of palette slots 10, 2 and 4 (sky, orange, green), the tint
    /// being the theme's pale fill or, in the dark theme with none, the outline mixed 16 % into the page.
    /// </summary>
    private static (int Fill, int Stroke) IndigoColors(EventModelingKind kind, DiagramTheme theme, bool dark) {
        int slot = kind switch {
            EventModelingKind.Command => 10,
            EventModelingKind.Event => 2,
            EventModelingKind.ReadModel => 4,
            _ => -1,
        };
        if (slot < 0)
            return (theme.NodeFill.Rgb, theme.NodeStroke.Rgb);
        SceneStyle style = DiagramTheme.ReduxNodeStyle(slot);
        int stroke = style.Stroke.Rgb;
        return (dark ? ThemeVariables.Mix(stroke, theme.Background.Rgb, 0.16) : style.Fill.Rgb, stroke);
    }

    private static (int Fill, int Stroke) Colors(EventModelingKind kind, bool dark) => (kind, dark) switch {
        (EventModelingKind.Ui, false) => (0xffffff, 0xdbdada),
        (EventModelingKind.Processor, false) => (0xedb3f6, 0xb88cbf),
        (EventModelingKind.Command, false) => (0xbcd6fe, 0x679ac3),
        (EventModelingKind.ReadModel, false) => (0xd3f1a2, 0xa3b732),
        (EventModelingKind.Event, false) => (0xffb778, 0xc19a0f),
        (EventModelingKind.Ui, true) => (0x2d2d2d, 0x555555),
        (EventModelingKind.Processor, true) => (0x78517b, 0x8a6d8c),
        (EventModelingKind.Command, true) => (0x3e547c, 0x5c6d8c),
        (EventModelingKind.ReadModel, true) => (0x547c3e, 0x6d8c5c),
        _ => (0x7c5f3e, 0x8c755c),
    };
}
