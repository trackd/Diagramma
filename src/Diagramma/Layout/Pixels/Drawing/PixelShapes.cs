using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>Node shapes in pixels: the size a label needs, the outline edges are clipped to, and the drawing.</summary>
internal static class PixelShapes {
    /// <summary>Enough points for any <see cref="Outline"/>.</summary>
    internal const int MaxPoints = 256;
    /// <summary>Flowchart's <c>&gt;text]</c>; only pixels draw it, so it is not one of the public kinds.</summary>
    internal const ShapeKind Asymmetric = (ShapeKind)200;
    /// <summary>Cloud and bang outlines.</summary>
    internal const ShapeKind Cloud = (ShapeKind)201, Bang = (ShapeKind)202;
    /// <summary>Use case's ellipses, and actors: a figure with its name below it.</summary>
    internal const ShapeKind Ellipse = (ShapeKind)203, Actor = (ShapeKind)204, ActorHollow = (ShapeKind)205, ActorAwesome = (ShapeKind)206, ActorIcon = (ShapeKind)207;
    /// <summary>A document with a wavy lower edge.</summary>
    internal const ShapeKind Document = (ShapeKind)208;
    /// <summary>Upward- and downward-pointing triangles.</summary>
    internal const ShapeKind Triangle = (ShapeKind)209, InvertedTriangle = (ShapeKind)210;
    /// <summary>A flat-left rectangle with a rounded right end.</summary>
    internal const ShapeKind Delay = (ShapeKind)211;
    /// <summary>C4's person: a head above a rounded, labeled body.</summary>
    internal const ShapeKind C4Person = (ShapeKind)212;
    /// <summary>C4's rounded element box.</summary>
    internal const ShapeKind C4Box = (ShapeKind)213;
    /// <summary>C4's horizontal queue cylinder.</summary>
    internal const ShapeKind C4Queue = (ShapeKind)214;
    /// <summary>Mermaid 13 mindmap outlines, with their own padding and corners.</summary>
    internal const ShapeKind MindmapRounded = (ShapeKind)215, MindmapCircle = (ShapeKind)216, MindmapHexagon = (ShapeKind)217, MindmapRectangle = (ShapeKind)218;
    internal const ShapeKind MindmapClassicDefault = (ShapeKind)219, MindmapClassicRounded = (ShapeKind)220,
        MindmapClassicCircle = (ShapeKind)221, MindmapClassicHexagon = (ShapeKind)222;
    internal const ShapeKind Mermaid13Document = (ShapeKind)223, Mermaid13Hexagon = (ShapeKind)224;
    /// <summary>Symbols of one size that show no label: hourglass, lightning bolt, crossed circle, open start circle, small diamond and a bare point.</summary>
    internal const ShapeKind Hourglass = (ShapeKind)225, Bolt = (ShapeKind)226, CrossedCircle = (ShapeKind)227, SmallCircle = (ShapeKind)228, Choice = (ShapeKind)229, Anchor = (ShapeKind)230;
    /// <summary>Rectangles with a cut corner, a rule, a slope or a wave; <see cref="Boxed"/> gives what each needs beyond a rectangle.</summary>
    internal const ShapeKind Datastore = (ShapeKind)231, NotchedRectangle = (ShapeKind)232, NotchedPentagon = (ShapeKind)233, LinedRectangle = (ShapeKind)234, DividedRectangle = (ShapeKind)235,
        WindowPane = (ShapeKind)236, TaggedRectangle = (ShapeKind)237, SlopedRectangle = (ShapeKind)238, Folder = (ShapeKind)239, TaggedDocument = (ShapeKind)240, LinedDocument = (ShapeKind)241, HorizontalCylinder = (ShapeKind)242;
    /// <summary>A cylinder with a second rim.</summary>
    internal const ShapeKind LinedCylinder = (ShapeKind)243;
    /// <summary>A label beside a curly brace, or between two, without a box.</summary>
    internal const ShapeKind Brace = (ShapeKind)244, BraceRight = (ShapeKind)245, Braces = (ShapeKind)246;
    /// <summary>More variants of a rectangle that <see cref="Boxed"/> gives room.</summary>
    internal const ShapeKind CurvedTrapezoid = (ShapeKind)247, BowRectangle = (ShapeKind)248, Flag = (ShapeKind)249, Bucket = (ShapeKind)250, StackedDocument = (ShapeKind)251, StackedRectangle = (ShapeKind)252,
        Console = (ShapeKind)253, Browser = (ShapeKind)254, Person = (ShapeKind)255;
    /// <summary>Mermaid 13's slants, a quarter of the height, and its cylinder caps. Pixels only, so above the numbers a node shape can have.</summary>
    internal const ShapeKind Mermaid13LeanRight = (ShapeKind)256, Mermaid13LeanLeft = (ShapeKind)257, Mermaid13Trapezoid = (ShapeKind)258, Mermaid13TrapezoidAlternate = (ShapeKind)259,
        Mermaid13Cylinder = (ShapeKind)260, Mermaid13LinedCylinder = (ShapeKind)261;
    /// <summary>Mermaid 13's flowchart bang: 14 spikes, the notches between them at 0.82 of the way out (shared/src/shapes/extended.ts bangPoints).</summary>
    internal const ShapeKind Mermaid13Bang = (ShapeKind)263;
    /// <summary>neo's plain mindmap node: the top corners rounded, the bottom ones square (diagram-mindmap render/shapes.ts plainPath).</summary>
    internal const ShapeKind MindmapFlatDefault = (ShapeKind)262;
    /// <summary>A mindmap's cloud and bang, arcs around a frame (<see cref="ArcFrame"/>) that decides them: ones of the same size can have different frames.</summary>
    internal const ShapeKind MindmapCloud = (ShapeKind)264, MindmapBang = (ShapeKind)265;
    private const float BraceRoom = 12, Wave = 10, FlagRoom = 8, BucketRim = 5, RectangleStack = 5, DocumentStack = 10, ConsoleBar = 20, BrowserBar = 18, HeadOverlap = 0.27f;
    private const float Rule = 8, Notch = 10, Slope = 10, Tag = 12;
    // An actor's figure and what is round it: 10 on every side, and 8 over its name (diagram-usecase layout/metrics.ts).
    private const float FigureWidth = 56, FigureHeight = 72, FigureGap = 8, FigurePad = 10;
    internal const float PersonRadius = 49.68f;
    private const float PersonBodyTop = 86.27f;

    /// <summary>
    /// A C4 person's head radius for a figure <paramref name="width"/> wide: 0.23 × the width, held between 16 and 80, so a wider
    /// person has a bigger head (Mermaid 13 shared shapes/kit.ts `personHead`); 216 px gives <see cref="PersonRadius"/>.
    /// </summary>
    internal static float C4PersonHead(float width) => Math.Clamp(width * 0.23f, 16, 80);

    /// <summary>Where a C4 person's body starts below its top: the head's diameter less its overlap (`personNeck`).</summary>
    private static float C4PersonBodyTop(float width) => PersonBodyTop * C4PersonHead(width) / PersonRadius;

    /// <summary>How far a C4 person's head reaches into its body; the text sits below it.</summary>
    internal static float C4PersonOverlap(float width) => HeadOverlap * C4PersonHead(width);

    /// <summary>The least height of a C4 person: its body at least 0.6 × its width under the head (`personSize`).</summary>
    internal static float C4PersonFloor(float width) => (0.6f * width) + ((2 - HeadOverlap) * C4PersonHead(width));
    // How far in the outline of a cloud or a bang comes, and about how long each bulge or spike is.
    private const float CloudDepth = 7, CloudPuff = 30, BangDepth = 8, BangSpike = 16;
    private const float Bars = 8, Ring = 5, Corner = 5;

    /// <summary>A symbol keeps its size and proportions and never shows its label.</summary>
    internal static bool IsSymbol(ShapeKind kind) => kind is >= Hourglass and <= Anchor;

    /// <summary>Whether <see cref="Boxed"/> sizes it.</summary>
    internal static bool IsBoxed(ShapeKind kind) => kind is (>= Datastore and <= HorizontalCylinder) or (>= Brace and <= Person);

    /// <summary>Braces never fill what is behind their label.</summary>
    internal static bool IsBrace(ShapeKind kind) => kind is >= Brace and <= Braces;

    /// <summary>The size a variant of a rectangle has where a plain one would be <paramref name="rectangle"/>.</summary>
    internal static Vector2 Boxed(ShapeKind kind, Vector2 rectangle) => kind switch {
        LinedRectangle => rectangle + new Vector2(Rule, 0),
        DividedRectangle => rectangle + new Vector2(0, Rule),
        WindowPane => rectangle + new Vector2(Rule),
        SlopedRectangle => rectangle + new Vector2(0, Slope),
        Folder => new(MathF.Max(rectangle.X, 64), rectangle.Y + Rule),
        TaggedDocument => rectangle + new Vector2(0, 10),
        LinedDocument => rectangle + new Vector2(Rule, 10),
        HorizontalCylinder => rectangle + new Vector2(2 * SideCap(rectangle.Y), 0),
        Brace or BraceRight => rectangle + new Vector2(BraceRoom, 0),
        Braces => rectangle + new Vector2(2 * BraceRoom, 0),
        CurvedTrapezoid => rectangle + new Vector2(0.6f * rectangle.Y, 0),
        BowRectangle => rectangle + new Vector2(0.4f * rectangle.Y, 0),
        Flag => rectangle + new Vector2(0, 2 * FlagRoom),
        // The sides of a tall bucket come in far; Mermaid's 20 alone would let them cut the last lines.
        Bucket => rectangle + new Vector2(MathF.Max(20, ((rectangle.Y + 10) / 3) - 16), 10),
        StackedDocument => rectangle + new Vector2(2 * DocumentStack, (2 * DocumentStack) + Wave),
        StackedRectangle => rectangle + new Vector2(2 * RectangleStack),
        Console => Window(rectangle, ConsoleBar),
        Browser => Window(rectangle, BrowserBar),
        Person => PersonSize(rectangle),
        _ => rectangle,
    };

    /// <summary>A console's or a browser's window around a padded label.</summary>
    private static Vector2 Window(Vector2 content, float bar) => new(MathF.Max(content.X, 90), content.Y + bar);

    private static Vector2 PersonSize(Vector2 content) {
        float width = MathF.Max(content.X, 56), head = Math.Clamp(width * 0.23f, 16, 80);
        return new(width, MathF.Max((HeadOverlap * head) + content.Y, width * 0.6f) + ((2 - HeadOverlap) * head));
    }

    /// <summary>The radius of a person's head; a figure stretched sideways keeps a body.</summary>
    private static float PersonHead(Vector2 size) => MathF.Min(Math.Clamp(size.X * 0.23f, 16, 80), size.Y / 3);

    /// <summary>How much of a person's sides edge ends spread along, down and across: the head above, the body beside (extended.ts `person`).</summary>
    internal static Vector2 PersonSpans(Vector2 size) {
        float head = PersonHead(size);
        return new(1.2f * head, size.Y - (2 * (2 - HeadOverlap) * head) - OrthogonalRoutes.SideCorner);
    }

    /// <summary>How far a bucket's sides come in toward its bottom.</summary>
    private static float BucketSlant(Vector2 size) => MathF.Min(size.Y / 6, size.X * 0.4f);

    private static Vector2 C4Cylinder(Vector2 label, float minimumWidth, float minimumHeight, Vector2 padding) {
        float width = MathF.Max(minimumWidth, label.X + padding.X);
        return new(width, MathF.Max(minimumHeight, label.Y + padding.Y + (Cap(Mermaid13Cylinder, width) * 3)));
    }

    private static Vector2 C4QueueSize(Vector2 label, float minimumWidth, float height, float padding) =>
        new(MathF.Max(minimumWidth, label.X + padding + (2 * SideCap(height))), height);

    /// <summary>Explicit C4 padding leaves room for its icons and curved outlines, even on tiny requested cards.</summary>
    internal static Vector2 C4Size(ShapeKind kind, Vector2 label, float padding, float minimumWidth, float minimumHeight, Vector2 cylinderPadding) {
        Vector2 content = label + new Vector2(MathF.Max(4, padding) * 2);
        float width = MathF.Max(minimumWidth, content.X);
        float height = MathF.Max(minimumHeight, content.Y);
        return kind switch {
            C4Person => new(MathF.Max(PersonRadius * 2, width), MathF.Max(MathF.Max(minimumHeight, C4PersonFloor(MathF.Max(PersonRadius * 2, width))),
                C4PersonBodyTop(MathF.Max(PersonRadius * 2, width)) + MathF.Max(71, C4PersonOverlap(MathF.Max(PersonRadius * 2, width)) + content.Y))),
            Mermaid13Cylinder => C4Cylinder(label, minimumWidth, minimumHeight, cylinderPadding),
            // Half the cylinder's padding and its two ends (diagram-c4/src/layout/shapes.ts shapeSize).
            C4Queue => C4QueueSize(label, minimumWidth, MathF.Max(minimumHeight, label.Y + (cylinderPadding.Y / 2)), cylinderPadding.X / 2),
            _ => new(width, height)
        };
    }

    /// <summary>The box a shape needs around a label of <paramref name="label"/>, so the label's whole rectangle lies inside the outline.</summary>
    /// <summary>As the size without <paramref name="tokens"/>, for a mindmap's rectangle and circle with the theme's own padding (<c>nodePaddingX</c>, <c>nodePaddingY</c>, <c>circlePadding</c>).</summary>
    internal static Vector2 Size(ShapeKind kind, Vector2 label, float padding, ThemeTokens tokens) => kind switch {
        MindmapCircle => new(label.Length() + (2 * tokens.CirclePadding.Of(padding, 10))),
        MindmapRectangle => label + (2 * new Vector2(tokens.NodePaddingX.Of(padding, 10), tokens.NodePaddingY.Of(padding, 10))),
        _ => Size(kind, label, padding),
    };

    internal static Vector2 Size(ShapeKind kind, Vector2 label, float padding) {
        float width = label.X + (padding * 4), height = label.Y + (padding * 2);
        switch (kind) {
            case Hourglass:
                return new(32, 40);
            case Bolt:
                return new(36, 56);
            case CrossedCircle:
                return new(44);
            case SmallCircle:
                return new(14);
            case Choice:
                return new(28);
            case Anchor:
                return new(2);
            case LinedCylinder:
                return new(width, height + (Cap(width) * 3) + Rule);
            case ShapeKind.Decision: {
                // A rectangle w × h fits a diamond W × H when w / W + h / H ≤ 1; equal shares of the sum keep it near square.
                float side = label.X + label.Y + (padding * 2);
                return new(side, side);
            }
            case Asymmetric:
                return new(width + (height / 2), height);
            case Cloud or Bang:
                // The label's corners lie on the ellipse the outline comes in to.
                return ((label + new Vector2(padding)) * MathF.Sqrt(2)) + new Vector2(2 * (kind == Cloud ? CloudDepth : BangDepth));
            case Ellipse:
                return ((label + new Vector2(padding * 0.6f, padding * 0.4f)) * MathF.Sqrt(2)) + new Vector2(padding, 0);
            case Document:
                return new(width, height * 1.25f);
            case Triangle or InvertedTriangle:
                return new((label.X + (padding * 2)) * 2, height * 2);
            case Delay: {
                float radius = height / 2, labelHalf = label.Y / 2;
                float clearance = radius - MathF.Sqrt(MathF.Max(0, (radius * radius) - (labelHalf * labelHalf)));
                return new(MathF.Max(radius, label.X + (padding * 2) + (clearance * 2) + 2), height);
            }
            case C4Person:
                return new(MathF.Max(216, width), C4PersonBodyTop(MathF.Max(216, width)) + MathF.Max(71, height));
            case C4Queue:
                return new(width / 0.9f, height);
            case Actor or ActorHollow or ActorAwesome or ActorIcon:
                return new(MathF.Max(FigureWidth, label.X) + (FigurePad * 2), (FigurePad * 2) + FigureHeight + FigureGap + label.Y);
            case ShapeKind.Text:
                return new(label.X + 12, label.Y + 4);
            case ShapeKind.Circle:
                return new(label.Length() + padding);
            // Mermaid 13 pads these mindmap shapes by fixed px (layout/metrics.ts): its theme shapes by the neo paddings, the classic
            // rounded one by 15 a side; `mindmap.padding` reaches only the classic default, circle, hexagon, cloud, and bang.
            case MindmapCircle:
                return new(label.Length() + 32);
            case MindmapRounded:
                return label + new Vector2(30);
            case MindmapRectangle:
                return label + new Vector2(32, 24);
            case MindmapClassicDefault or MindmapFlatDefault:
                return label + new Vector2(padding * 4, padding);
            case MindmapClassicRounded:
                return label + new Vector2(30);
            case MindmapClassicCircle:
                return new(label.Length() + (padding * 2));
            case MindmapClassicHexagon: {
                float h = label.Y + (padding * 2);
                return new(label.X + (padding * 2) + (h / 2), h);
            }
            case MindmapHexagon: {
                float h = label.Y + 32;
                return new(label.X + 70 + (2 * h / 3.5f), h);
            }
            case ShapeKind.DoubleCircle:
                return new(label.Length() + padding + (Ring * 2));
            case ShapeKind.Stadium:
                return new(label.X + (padding * 2) + (height / 2), height);
            case ShapeKind.Subroutine:
                return new(width + (Bars * 2), height);
            case ShapeKind.Hexagon:
                return new(label.X + (padding * 2) + (height / 2), height);
            case ShapeKind.Parallelogram or ShapeKind.ParallelogramAlternate or ShapeKind.Trapezoid or ShapeKind.TrapezoidAlternate:
                return new(label.X + (padding * 2) + (Slant(height) * 2), height);
            case ShapeKind.Cylinder:
                return new(width, height + (Cap(width) * 3));
            default:
                return Boxed(kind, new(width, height));
        }
    }

    /// <summary>The label's center relative to the shape's: a cylinder's text sits below its rim.</summary>
    internal static Vector2 LabelOffset(ShapeKind kind, Vector2 size) => kind is >= Actor and <= ActorIcon ? new(0, (FigureHeight + FigureGap) / 2) : kind == C4Person ? new(0, C4PersonBodyTop(size.X) / 2) : kind == ShapeKind.Cylinder ? new(0, Cap(size.X) / 2) : kind == Document ? new(0, -size.Y / 10) : kind == Mermaid13Document ? new(0, -5) : kind == Triangle ? new(0, size.Y / 4) : kind == InvertedTriangle ? new(0, -size.Y / 4) : kind switch {
        LinedRectangle => new(Rule / 2, 0),
        DividedRectangle or Folder => new(0, Rule / 2),
        WindowPane => new(Rule / 2),
        SlopedRectangle => new(0, Slope / 2),
        TaggedDocument => new(0, -5),
        LinedDocument => new(Rule / 2, -5),
        LinedCylinder or Mermaid13LinedCylinder => new(0, (Cap(kind, size.X) + Rule) / 2),
        Mermaid13Cylinder => new(0, Cap(kind, size.X) / 2),
        // Beside the near half of its open end (diagram-c4 layout/shapes.ts).
        C4Queue => new(-SideCap(size.Y) / 2, 0),
        Bucket => new(0, 3),
        // On the front layer of a stack.
        StackedDocument => new(-DocumentStack, DocumentStack - (Wave / 2)),
        StackedRectangle => new(-RectangleStack, RectangleStack),
        Console => new(0, ConsoleBar / 2),
        Browser => new(0, BrowserBar / 2),
        Person => new(0, PersonHead(size)),
        _ => Vector2.Zero,
    };

    private static float SideCap(float height) => MathF.Min(12, height / 4);

    private static float Slant(float height) => height / 3;

    private static float Cap(ShapeKind kind, float width) => kind is Mermaid13Cylinder or Mermaid13LinedCylinder ? Math.Clamp(width / 14, 6, 12) : Cap(width);

    /// <summary>Mermaid 13's cylinder around a label with its whole padding.</summary>
    internal static Vector2 CylinderSize(ShapeKind kind, Vector2 padded) {
        float width = MathF.Max(padded.X, 56);
        return new(width, padded.Y + (Cap(kind, width) * 3) + (kind == Mermaid13LinedCylinder ? Rule : 0));
    }

    // Mermaid's ten arcs around a frame from its top left corner: each radius in frame widths, and how far the arc goes, in
    // frame widths and heights.
    private static ReadOnlySpan<float> CloudArcs => [
        0.15f, 0.15f, 0.25f, -0.1f, 0,
        0.35f, 0.35f, 0.4f, -0.1f, 0,
        0.25f, 0.25f, 0.35f, 0.2f, 0,
        0.15f, 0.15f, 0.15f, 0, 0.35f,
        0.2f, 0.2f, -0.15f, 0, 0.65f,
        0.25f, 0.15f, -0.25f, 0.15f, 0,
        0.35f, 0.35f, -0.5f, 0, 0,
        0.15f, 0.15f, -0.25f, -0.15f, 0,
        0.15f, 0.15f, -0.1f, 0, -0.35f,
        0.2f, 0.2f, 0.1f, 0, -0.65f,
    ];
    // And the fourteen of a mindmap's bang (diagram-mindmap layout/outline.ts bangOutline), which bulge into the frame.
    private static ReadOnlySpan<float> BangArcs => [
        0.15f, 0.15f, 0.25f, 0, -0.1f,
        0.15f, 0.15f, 0.25f, 0, 0,
        0.15f, 0.15f, 0.25f, 0, 0,
        0.15f, 0.15f, 0.25f, 0, 0.1f,
        0.15f, 0.15f, 0.15f, 0, 0.33f,
        0.12f, 0.12f, 0, 0, 0.34f,
        0.15f, 0.15f, -0.15f, 0, 0.33f,
        0.15f, 0.15f, -0.25f, 0, 0.15f,
        0.15f, 0.15f, -0.25f, 0, 0,
        0.15f, 0.15f, -0.25f, 0, 0,
        0.15f, 0.15f, -0.25f, 0, -0.15f,
        0.15f, 0.15f, -0.1f, 0, -0.33f,
        0.12f, 0.12f, 0, 0, -0.34f,
        0.15f, 0.15f, 0.1f, 0, -0.33f,
    ];

    /// <summary>
    /// The frame of a mindmap's cloud or bang around its label, and the width its arcs' radii are parts of, a bang's before its
    /// least growth (diagram-mindmap layout/prepare.ts `frameOf`); no value for another shape.
    /// </summary>
    internal static Vector3? ArcFrame(ShapeKind kind, Vector2 label, float padding) => kind switch {
        MindmapCloud => Vector3.Max(Vector3.One, new(label + new Vector2(padding), label.X + padding)),
        MindmapBang => Vector3.Max(Vector3.One, new(label + Vector2.Max(padding * new Vector2(5, 4), new(20)), label.X + (padding * 5))),
        _ => null,
    };

    /// <summary>The size of Mermaid 13's cloud around a frame, and where the frame's center is from the cloud's.</summary>
    internal static (Vector2 Size, Vector2 Offset) CloudBox(Vector2 frame) => ArcBox(MindmapCloud, new(frame, frame.X));

    /// <summary>The size of a cloud or a bang around a frame, and where the frame's center is from the shape's.</summary>
    internal static (Vector2 Size, Vector2 Offset) ArcBox(ShapeKind kind, Vector3 frame) {
        Span<Vector2> points = stackalloc Vector2[MaxPoints];
        (Vector2 min, Vector2 max) = ArcPoints(kind, frame, points, out _);
        return (max - min, -(min + max) / 2);
    }

    /// <summary>That size to a part of a pixel: rounding does not make two bangs of one height differ, which decides the sides of a mindmap's branches.</summary>
    internal static Vector2 ArcSize(ShapeKind kind, Vector3 frame) => Vector2.Round(ArcBox(kind, frame).Size * 256) / 256;

    /// <summary>Mermaid 13's cloud around a frame. The frame decides it: clouds of one size can have different frames.</summary>
    internal static int CloudOutline(Vector2 center, Vector2 frame, Span<Vector2> points) => ArcOutline(MindmapCloud, center, new(frame, frame.X), points);

    internal static int ArcOutline(ShapeKind kind, Vector2 center, Vector3 frame, Span<Vector2> points) {
        (Vector2 min, Vector2 max) = ArcPoints(kind, frame, points, out int count);
        Vector2 shift = center - ((min + max) / 2);
        foreach (ref Vector2 point in points[..count])
            point += shift;
        return count;
    }

    private static (Vector2 Min, Vector2 Max) ArcPoints(ShapeKind kind, Vector3 frame, Span<Vector2> points, out int count) {
        // The arcs of either stay within MaxPoints.
        bool cloud = kind == MindmapCloud;
        ReadOnlySpan<float> arcs = cloud ? CloudArcs : BangArcs;
        int steps = cloud ? 24 : 16, side = cloud ? 1 : -1;
        Vector2 from = new Vector2(frame.X, frame.Y) / -2, min = from, max = from;
        count = 0;
        for (int arc = 0; arc < arcs.Length; arc += 5) {
            ReadOnlySpan<float> data = arcs.Slice(arc, 5);
            Vector2 radii = new(data[0] * frame.Z, data[1] * frame.Z), to = from + new Vector2(data[2] * frame.X, (data[3] * frame.X) + (data[4] * frame.Y));
            // The center as SVG finds it, on the circle the ellipse is squeezed from; radii too short for the chord grow.
            Vector2 start = from / radii, chord = (to / radii) - start;
            float half = chord.Length() / 2, scale = MathF.Max(1, half);
            Vector2 middle = start + (chord / 2) + (new Vector2(-chord.Y, chord.X) * side / (2 * half) * MathF.Sqrt((scale * scale) - MathF.Min(half * half, scale * scale)));
            float first = Angle.Atan2(start.Y - middle.Y, start.X - middle.X), sweep = side * 2 * Angle.Asin(MathF.Min(1, half / scale));
            for (int step = 0; step < steps; step++) {
                (float sin, float cos) = Angle.SinCos(first + (sweep * step / steps));
                Vector2 point = (middle + (new Vector2(cos, sin) * scale)) * radii;
                points[count++] = point;
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            from = to;
        }
        return (min, max);
    }

    private static float Cap(float width) => Math.Clamp(width / (5 + (width / 25)), 4, 12);

    /// <summary>
    /// A cloud's or bang's outline, apart from <see cref="Outline"/> so that its sample table on the stack keeps the
    /// <c>stackalloc</c> out of that method, which then stays quick-jitted on its first call.
    /// </summary>
    private static int CloudOutline(ShapeKind kind, Vector2 center, Vector2 half, Span<Vector2> points) {
        // Bulges that meet in creases, or spikes, spaced evenly along an ellipse and standing on it.
        const int Samples = 180;
        float depth = kind == Cloud ? CloudDepth : BangDepth;
        var inner = Vector2.Max(half - new Vector2(depth), new Vector2(1));
        Span<float> lengths = stackalloc float[Samples + 1];
        lengths[0] = 0;
        for (int i = 1; i <= Samples; i++)
            lengths[i] = lengths[i - 1] + Vector2.Distance(inner * Around(i - 1, Samples), inner * Around(i, Samples));
        int parts = kind == Cloud ? Math.Clamp((int)(lengths[Samples] / CloudPuff), 6, 20) : Math.Clamp((int)(lengths[Samples] / BangSpike), 10, 60);
        parts += parts % 2;
        int steps = kind == Cloud ? 12 : 2, count = parts * steps, at = 0;
        for (int i = 0; i < count; i++) {
            float length = lengths[Samples] * i / count;
            while (lengths[at + 1] < length)
                at++;
            (float sin, float cos) = Angle.SinCos(MathF.Tau * (at + ((length - lengths[at]) / (lengths[at + 1] - lengths[at]))) / Samples);
            var outward = Vector2.Normalize(new Vector2(cos * inner.Y, sin * inner.X));
            float rise = kind == Cloud ? Angle.Sin(MathF.PI * (i % steps) / steps) : i % 2;
            points[i] = center + (inner * new Vector2(cos, sin)) + (outward * depth * rise);
        }
        return count;
    }

    /// <summary><see cref="Mermaid13Bang"/>'s outline; without its notches, where edges end, so that an arrowhead never reaches into one.</summary>
    internal static int BangOutline(Vector2 center, Vector2 half, Span<Vector2> points, bool notches) {
        const int Spikes = 14;
        int count = notches ? Spikes * 2 : Spikes;
        for (int i = 0; i < count; i++) {
            // From the top.
            Vector2 way = Around(i, count);
            points[i] = center + (half * new Vector2(way.Y, -way.X) * (notches && i % 2 == 1 ? 0.82f : 1));
        }
        return count;
    }

    /// <summary>The outline as a polygon, curves flattened, clockwise on screen. Returns the point count.</summary>
    internal static int Outline(ShapeKind kind, Vector2 center, Vector2 size, Span<Vector2> points, float? cornerRadius = null) {
        Vector2 half = size / 2;
        float left = center.X - half.X, right = center.X + half.X, top = center.Y - half.Y, bottom = center.Y + half.Y;
        float slant = kind is >= Mermaid13LeanRight and <= Mermaid13TrapezoidAlternate ? MathF.Min(size.Y / 4, half.X) : Slant(size.Y);
        switch (kind) {
            case C4Person: {
                float head = C4PersonHead(size.X), neck = C4PersonBodyTop(size.X);
                float bodyTop = top + neck, radius = PersonCorner(size);
                float angle = Angle.Asin((neck - head) / head);
                int count = PixelPainter.Arc(points[..128], center.X, top + head, head, head, Math.PI - angle, Math.PI + (2 * angle), false);
                count += PixelPainter.Arc(points.Slice(count, 32), right - radius, bodyTop + radius, radius, radius, -Math.PI / 2, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, 32), right - radius, bottom - radius, radius, radius, 0, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, 32), left + radius, bottom - radius, radius, radius, Math.PI / 2, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, 32), left + radius, bodyTop + radius, radius, radius, Math.PI, Math.PI / 2, false);
                return count;
            }
            case Delay: {
                float radius = MathF.Min(size.X, half.Y);
                points[0] = new(left, top);
                int count = 1 + PixelPainter.Arc(points[1..^1], right - radius, center.Y, radius, half.Y, -Math.PI / 2, Math.PI, false);
                points[count++] = new(left, bottom);
                return count;
            }
            case Triangle:
                return Put(points, [new(center.X, top), new(right, bottom), new(left, bottom)]);
            case InvertedTriangle:
                return Put(points, [new(left, top), new(right, top), new(center.X, bottom)]);
            case Document: {
                const int Steps = 50;
                float amplitude = size.Y / 10, baseline = bottom - amplitude;
                points[0] = new(left, top);
                points[1] = new(right, top);
                for (int i = 0; i <= Steps; i++) {
                    float fraction = 1 - (i / (float)Steps);
                    points[i + 2] = new(left + (size.X * fraction), baseline + (amplitude * Angle.Sin(fraction * MathF.Tau * 0.8f)));
                }
                return Steps + 3;
            }
            case Mermaid13Document or TaggedDocument or LinedDocument: {
                const int Steps = 40;
                float baseline = bottom - 10;
                points[0] = new(left, top);
                points[1] = new(right, top);
                for (int i = 0; i <= Steps; i++) {
                    float fraction = 1 - (i / (float)Steps);
                    float u = fraction >= 0.5f ? 2 * (1 - fraction) : 2 * fraction;
                    float dip = 24 * u * (1 - u) * (fraction >= 0.5f ? -1 : 1);
                    points[i + 2] = new(left + (size.X * fraction), baseline + dip);
                }
                return Steps + 3;
            }
            case Asymmetric:
                return Put(points, [new(left, top), new(right, top), new(right, bottom), new(left, bottom), new(left + MathF.Min(size.Y / 4, half.X), center.Y)]);
            case Cloud or Bang:
                return CloudOutline(kind, center, half, points);
            case Mermaid13Bang:
                return BangOutline(center, half, points, notches: true);
            case Actor or ActorHollow or ActorAwesome or ActorIcon:
                return Put(points, [new(left, top), new(right, top), new(right, bottom), new(left, bottom)]);
            case Hourglass:
                // Two triangles that meet in the middle.
                return Put(points, [new(left, top), new(right, top), new(left, bottom), new(right, bottom)]);
            case Bolt:
                return Put(points, [center + (size * new Vector2(0.15f, -0.5f)), center + (size * new Vector2(-0.5f, 0.08f)), center + (size * new Vector2(-0.05f, 0.08f)),
                    center + (size * new Vector2(-0.15f, 0.5f)), center + (size * new Vector2(0.5f, -0.08f)), center + (size * new Vector2(0.05f, -0.08f))]);
            case NotchedRectangle:
                return Put(points, [new(left + Notch, top), new(right, top), new(right, bottom), new(left, bottom), new(left, top + Notch)]);
            case NotchedPentagon:
                return Put(points, [new(left + Notch, top), new(right - Notch, top), new(right, top + Notch), new(right, bottom), new(left, bottom), new(left, top + Notch)]);
            case SlopedRectangle:
                return Put(points, [new(left, top + Slope), new(right, top), new(right, bottom), new(left, bottom)]);
            case Folder: {
                float tab = left + MathF.Min(size.X * 0.4f, 48);
                return Put(points, [new(left, top), new(tab, top), new(tab + Rule, top + Rule), new(right, top + Rule), new(right, bottom), new(left, bottom)]);
            }
            case CurvedTrapezoid: {
                // A point on the left and half an ellipse on the right.
                float depth = MathF.Min(size.Y * 0.3f, half.X);
                points[0] = new(left + depth, top);
                int count = 1 + PixelPainter.Arc(points[1..^2], right - depth, center.Y, depth, half.Y, -Math.PI / 2, Math.PI, false);
                points[count++] = new(left + depth, bottom);
                points[count++] = new(left, center.Y);
                return count;
            }
            case BowRectangle: {
                // Bowed out on the left and in on the right.
                float depth = MathF.Min(size.Y * 0.2f, half.X);
                int count = PixelPainter.Arc(points[..(MaxPoints / 2)], right, center.Y, depth, half.Y, -Math.PI / 2, -Math.PI, false);
                return count + PixelPainter.Arc(points.Slice(count, MaxPoints / 2), left + depth, center.Y, depth, half.Y, Math.PI / 2, Math.PI, false);
            }
            case Flag: {
                const int Steps = 40;
                for (int i = 0; i <= Steps; i++) {
                    float fraction = i / (float)Steps, u = MathF.Abs((2 * fraction) - 1);
                    float x = left + (size.X * fraction), shift = 20 * u * (1 - u) * (fraction < 0.5f ? -1 : 1);
                    points[i] = new(x, top + FlagRoom + shift);
                    points[(2 * Steps) + 1 - i] = new(x, bottom - FlagRoom + shift);
                }
                return 2 * (Steps + 1);
            }
            case Bucket: {
                int count = PixelPainter.Arc(points[..(MaxPoints / 2)], center.X, top + BucketRim, half.X, BucketRim, Math.PI, Math.PI, false);
                return count + PixelPainter.Arc(points.Slice(count, MaxPoints / 2), center.X, bottom - BucketRim, half.X - BucketSlant(size), BucketRim, 0, Math.PI, false);
            }
            case StackedRectangle or StackedDocument: {
                // What the three layers cover together, the back one at the top right.
                float step = kind == StackedRectangle ? RectangleStack : DocumentStack;
                int count = 0;
                points[count++] = new(left + (2 * step), top);
                points[count++] = new(right, top);
                for (int layer = 0; layer < 3; layer++) {
                    float end = right - (layer * step), start = layer == 2 ? left : end - step, floor = bottom - ((2 - layer) * step);
                    if (kind == StackedRectangle) {
                        points[count++] = new(end, floor);
                        points[count++] = new(start, floor);
                        continue;
                    }
                    int steps = layer == 2 ? 40 : 4;
                    for (int i = 0; i <= steps; i++) {
                        float x = end + ((start - end) * i / steps);
                        points[count++] = new(x, floor - Wave + WaveDip((end - x) / (size.X - (2 * step))));
                    }
                }
                points[count++] = new(left, top + (2 * step));
                points[count++] = new(left + step, top + (2 * step));
                points[count++] = new(left + step, top + step);
                points[count++] = new(left + (2 * step), top + step);
                return count;
            }
            case Person: {
                // The head stands on the body, whose top it covers.
                float head = PersonHead(size), bodyTop = top + ((2 - HeadOverlap) * head), radius = MathF.Min(12, MathF.Min(half.X, (bottom - bodyTop) / 2));
                double angle = Math.Asin(1 - HeadOverlap);
                int count = PixelPainter.Arc(points[..128], center.X, top + head, head, head, Math.PI - angle, Math.PI + (2 * angle), false);
                count += PixelPainter.Arc(points.Slice(count, 32), right - radius, bodyTop + radius, radius, radius, -Math.PI / 2, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, 32), right - radius, bottom - radius, radius, radius, 0, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, 32), left + radius, bottom - radius, radius, radius, Math.PI / 2, Math.PI / 2, false);
                return count + PixelPainter.Arc(points.Slice(count, 32), left + radius, bodyTop + radius, radius, radius, Math.PI, Math.PI / 2, false);
            }
            case ShapeKind.Decision when cornerRadius is > 0:
                return Rounded(points, [new(center.X, top), new(right, center.Y), new(center.X, bottom), new(left, center.Y)], cornerRadius.Value);
            case ShapeKind.Decision or Choice:
                return Put(points, [new(center.X, top), new(right, center.Y), new(center.X, bottom), new(left, center.Y)]);
            case ShapeKind.Hexagon or Mermaid13Hexagon or MindmapHexagon or MindmapClassicHexagon: {
                // In a cell much taller than it is wide its corners meet, and do not cross.
                float point = MathF.Min(size.Y / (kind is MindmapHexagon or Mermaid13Hexagon ? 3.5f : 4), half.X);
                return Put(points, [new(left + point, top), new(right - point, top), new(right, center.Y),
                    new(right - point, bottom), new(left + point, bottom), new(left, center.Y)]);
            }
            case ShapeKind.Parallelogram or Mermaid13LeanRight:
                return Put(points, [new(left + slant, top), new(right, top), new(right - slant, bottom), new(left, bottom)]);
            case ShapeKind.ParallelogramAlternate or Mermaid13LeanLeft:
                return Put(points, [new(left, top), new(right - slant, top), new(right, bottom), new(left + slant, bottom)]);
            case ShapeKind.Trapezoid or Mermaid13Trapezoid:
                return Put(points, [new(left + slant, top), new(right - slant, top), new(right, bottom), new(left, bottom)]);
            case ShapeKind.TrapezoidAlternate or Mermaid13TrapezoidAlternate:
                return Put(points, [new(left, top), new(right, top), new(right - slant, bottom), new(left + slant, bottom)]);
            case Ellipse or ShapeKind.Circle or MindmapCircle or MindmapClassicCircle or ShapeKind.DoubleCircle or ShapeKind.InitialState or ShapeKind.FinalState or CrossedCircle or SmallCircle:
                return PixelPainter.Arc(points[..MaxPoints], center.X, center.Y, half.X, half.Y, 0, Math.Tau, false) - 1;
            case ShapeKind.Cylinder or LinedCylinder or Mermaid13Cylinder or Mermaid13LinedCylinder: {
                float cap = Cap(kind, size.X);
                int count = PixelPainter.Arc(points[..(MaxPoints / 2)], center.X, top + cap, half.X, cap, Math.PI, Math.PI, false);
                return count + PixelPainter.Arc(points.Slice(count, MaxPoints / 2), center.X, bottom - cap, half.X, cap, 0, Math.PI, false);
            }
            case C4Queue or HorizontalCylinder: {
                float cap = MathF.Min(SideCap(size.Y), half.X);
                int count = PixelPainter.Arc(points[..(MaxPoints / 2)], right - cap, center.Y, cap, half.Y, -Math.PI / 2, Math.PI, false);
                return count + PixelPainter.Arc(points.Slice(count, MaxPoints / 2), left + cap, center.Y, cap, half.Y, Math.PI / 2, Math.PI, false);
            }
            case ShapeKind.Stadium or ShapeKind.RoundedRectangle or C4Box or MindmapRounded or MindmapClassicDefault or MindmapClassicRounded or Console or Browser: {
                float radius = CornerRadius(kind, half, cornerRadius);
                if (radius == 0)
                    return Put(points, [new(left, top), new(right, top), new(right, bottom), new(left, bottom)]);
                int count = 0;
                for (int corner = 0; corner < 4; corner++) {
                    count += PixelPainter.Arc(points.Slice(count, MaxPoints / 4), corner is 1 or 2 ? right - radius : left + radius,
                        corner < 2 ? top + radius : bottom - radius, radius, radius, (corner + 2) * Math.PI / 2, Math.PI / 2, false);
                }
                return count;
            }
            case MindmapFlatDefault: {
                float radius = MathF.Min(Corner, MathF.Min(half.X, half.Y));
                int count = PixelPainter.Arc(points[..(MaxPoints / 4)], left + radius, top + radius, radius, radius, Math.PI, Math.PI / 2, false);
                count += PixelPainter.Arc(points.Slice(count, MaxPoints / 4), right - radius, top + radius, radius, radius, -Math.PI / 2, Math.PI / 2, false);
                return count + Put(points[count..], [new(right, bottom), new(left, bottom)]);
            }
            default:
                return Put(points, [new(left, top), new(right, top), new(right, bottom), new(left, bottom)]);
        }
    }

    private static Vector2 Around(int index, int count) {
        (float sin, float cos) = Angle.SinCos(MathF.Tau * index / count);
        return new(cos, sin);
    }

    private static float CornerRadius(ShapeKind kind, Vector2 half, float? cornerRadius = null) =>
        kind == ShapeKind.Stadium ? MathF.Min(half.X, half.Y) : kind is Console or Browser ? MathF.Min(12, MathF.Min(half.X, half.Y)) : kind is ShapeKind.RoundedRectangle or C4Box or MindmapRounded or MindmapClassicDefault or MindmapClassicRounded ? MathF.Min(cornerRadius ?? (kind is C4Box or MindmapRounded ? 12 : Corner), MathF.Min(half.X, half.Y)) : 0;

    /// <summary>How far below its line a document's wave is, at a fraction of the width from the right.</summary>
    private static float WaveDip(float fraction) {
        float u = fraction <= 0.5f ? 1 - (2 * fraction) : (2 * fraction) - 1;
        return 24 * u * (1 - u) * (fraction < 0.5f ? -1 : 1);
    }

    private static float PersonCorner(Vector2 size) => MathF.Min(12, MathF.Min(size.X / 2, (size.Y - C4PersonBodyTop(size.X)) / 2));

    /// <summary>Straight pieces each rounded corner is drawn in (Mermaid 13's <c>TIP_STEPS</c>, shared/src/shapes/kit.ts).</summary>
    private const int TipSteps = 4;

    /// <summary>
    /// The polygon <paramref name="corners"/> with every corner rounded by <paramref name="radius"/>, as Mermaid 13's
    /// <c>roundedPolygon</c> (a theme's <c>diamondRadius</c>, D909): each corner a quadratic curve between the points
    /// <paramref name="radius"/> from it along its two sides (at most half of each), in <see cref="TipSteps"/> pieces.
    /// </summary>
    private static int Rounded(Span<Vector2> points, ReadOnlySpan<Vector2> corners, float radius) {
        int count = 0;
        for (int i = 0; i < corners.Length; i++) {
            Vector2 corner = corners[i];
            Vector2 start = Toward(corners[(i + corners.Length - 1) % corners.Length]), end = Toward(corners[(i + 1) % corners.Length]);
            for (int step = 0; step <= TipSteps; step++) {
                float u = step / (float)TipSteps;
                points[count++] = ((1 - u) * (1 - u) * start) + (2 * u * (1 - u) * corner) + (u * u * end);
            }

            Vector2 Toward(Vector2 other) {
                float length = Vector2.Distance(corner, other);
                return length > 0 ? corner + ((other - corner) * MathF.Min(radius / length, 0.5f)) : corner;
            }
        }
        return count;
    }

    private static int Put(Span<Vector2> points, ReadOnlySpan<Vector2> outline) {
        outline.CopyTo(points);
        return outline.Length;
    }

    /// <summary>The first point of the outline met going from <paramref name="outside"/> to <paramref name="inside"/>; <paramref name="inside"/> when there is none.</summary>
    internal static Vector2 Clip(ReadOnlySpan<Vector2> outline, Vector2 outside, Vector2 inside) {
        Vector2 direction = inside - outside;
        float best = float.PositiveInfinity;
        Vector2 previous = outline[^1];
        foreach (Vector2 point in outline) {
            Vector2 side = point - previous;
            float cross = (direction.X * side.Y) - (direction.Y * side.X);
            if (MathF.Abs(cross) > 1e-6f) {
                Vector2 between = previous - outside;
                float along = ((between.X * side.Y) - (between.Y * side.X)) / cross;
                float across = ((between.X * direction.Y) - (between.Y * direction.X)) / cross;
                if (along is >= 0 and <= 1 && across is >= -0.001f and <= 1.001f)
                    best = MathF.Min(best, along);
            }
            previous = point;
        }
        return float.IsFinite(best) ? outside + (direction * best) : inside;
    }

    /// <summary>Fills (unless <paramref name="fill"/> is null) and strokes a shape.</summary>
    internal static void Draw(PixelSceneBuilder scene, ShapeKind kind, Vector2 center, Vector2 size, int? fill, int stroke, float width, StrokePattern? pattern = null, float? cornerRadius = null, bool drawOutline = true) {
        Vector2 half = size / 2, min = center - half, max = center + half;
        switch (kind) {
            case C4Person: {
                float headRadius = C4PersonHead(size.X);
                Vector2 body = new(min.X, min.Y + C4PersonBodyTop(size.X));
                Vector2 head = new(center.X, min.Y + headRadius);
                if (fill is { } color)
                    scene.FillRectangle(body, max, PersonCorner(size), color);
                scene.StrokeRectangle(body, max, PersonCorner(size), stroke, width, pattern);
                if (fill is { } cover)
                    scene.FillEllipse(head, new(headRadius), cover);
                scene.StrokeEllipse(head, new(headRadius), stroke, width, pattern);
                return;
            }
            case ShapeKind.Text:
                if (fill is { } ground)
                    scene.FillRectangle(min, max, 0, ground);
                return;
            case Anchor:
                return;
            case ShapeKind.InitialState:
                scene.FillEllipse(center, half, fill ?? stroke);
                // Mermaid 13 fills a solid symbol plainly and runs a gradient round it (shared/src/svg/node-paint.ts plainStroke).
                if (stroke == PixelScene.GradientOutline)
                    scene.StrokeEllipse(center, half, stroke, width, pattern);
                return;
            case ShapeKind.FinalState:
                scene.StrokeEllipse(center, half, stroke, width, pattern);
                scene.FillEllipse(center, half - new Vector2(3.5f), fill ?? stroke);
                return;
            case ShapeKind.ForkState or ShapeKind.JoinState:
                scene.FillRectangle(min, max, 2, fill ?? stroke);
                if (stroke == PixelScene.GradientOutline)
                    scene.StrokeRectangle(min, max, 2, stroke, width, pattern);
                return;
            case Actor or ActorHollow or ActorAwesome or ActorIcon:
                Figure(scene, kind, center, size, fill, stroke, width, pattern, business: false);
                return;
            case Ellipse or ShapeKind.Circle or MindmapCircle or ShapeKind.DoubleCircle or CrossedCircle or SmallCircle:
                if (fill is { } disc)
                    scene.FillEllipse(center, half, disc);
                if (drawOutline)
                    scene.StrokeEllipse(center, half, stroke, width, pattern);
                if (kind == ShapeKind.DoubleCircle)
                    scene.StrokeEllipse(center, Vector2.Max(Vector2.Zero, half - new Vector2(cornerRadius ?? Ring)), stroke, width, pattern);
                if (kind == CrossedCircle) {
                    Vector2 reach = half * MathF.Sqrt(0.5f);
                    scene.StrokeLine(center - reach, center + reach, stroke, width, pattern);
                    scene.StrokeLine(new(center.X + reach.X, center.Y - reach.Y), new(center.X - reach.X, center.Y + reach.Y), stroke, width, pattern);
                }
                return;
            case Datastore:
                // Open at the sides.
                if (fill is { } store)
                    scene.FillRectangle(min, max, 0, store);
                scene.StrokeLine(min, new(max.X, min.Y), stroke, width, pattern);
                scene.StrokeLine(new(min.X, max.Y), max, stroke, width, pattern);
                return;
            case Brace or BraceRight or Braces:
                if (kind != BraceRight)
                    DrawBrace(scene, new(min.X + BraceRoom, center.Y), size.Y, -1, stroke, width, pattern);
                if (kind != Brace)
                    DrawBrace(scene, new(max.X - BraceRoom, center.Y), size.Y, 1, stroke, width, pattern);
                return;
            case StackedRectangle or StackedDocument: {
                float step = kind == StackedRectangle ? RectangleStack : DocumentStack;
                for (int layer = 0; layer < 3; layer++)
                    Draw(scene, kind == StackedRectangle ? ShapeKind.Rectangle : Mermaid13Document, center + new Vector2((1 - layer) * step, (layer - 1) * step), size - new Vector2(2 * step), fill, stroke, width, pattern);
                return;
            }
            case Person: {
                float head = PersonHead(size);
                Vector2 body = new(min.X, min.Y + ((2 - HeadOverlap) * head)), face = new(center.X, min.Y + head);
                float radius = MathF.Min(12, MathF.Min(half.X, (max.Y - body.Y) / 2));
                if (fill is { } shirt)
                    scene.FillRectangle(body, max, radius, shirt);
                scene.StrokeRectangle(body, max, radius, stroke, width, pattern);
                if (fill is { } skin)
                    scene.FillEllipse(face, new(head), skin);
                scene.StrokeEllipse(face, new(head), stroke, width, pattern);
                return;
            }
            case CurvedTrapezoid or BowRectangle or Flag or Bucket or Hourglass or Bolt or Choice or NotchedRectangle or NotchedPentagon or SlopedRectangle or Folder or TaggedDocument or LinedDocument or HorizontalCylinder or LinedCylinder
                or Document or Mermaid13Document or Delay or Triangle or InvertedTriangle or Asymmetric or Cloud or Bang or C4Queue or ShapeKind.Decision or ShapeKind.Hexagon or Mermaid13Hexagon or MindmapHexagon or MindmapFlatDefault or ShapeKind.Parallelogram or ShapeKind.ParallelogramAlternate
                or ShapeKind.Trapezoid or ShapeKind.TrapezoidAlternate or ShapeKind.Cylinder or (>= Mermaid13LeanRight and <= Mermaid13LinedCylinder) or Mermaid13Bang: {
                DrawOutline(scene, kind, center, size, cornerRadius, fill, drawOutline, stroke, width, pattern);
                if (kind is ShapeKind.Cylinder or LinedCylinder or Mermaid13Cylinder or Mermaid13LinedCylinder) {
                    float cap = Cap(kind, size.X);
                    scene.StrokeArc(new(center.X, min.Y + cap), new(half.X, cap), 0, MathF.PI, stroke, width, pattern);
                    if (kind is LinedCylinder or Mermaid13LinedCylinder)
                        scene.StrokeArc(new(center.X, min.Y + cap + Rule), new(half.X, cap), 0, MathF.PI, stroke, width, pattern);
                }
                else if (kind == HorizontalCylinder) {
                    float cap = SideCap(size.Y);
                    scene.StrokeArc(new(max.X - cap, center.Y), new(cap, half.Y), MathF.PI / 2, MathF.PI, stroke, width, pattern);
                }
                else if (kind == Bucket) {
                    scene.StrokeArc(new(center.X, min.Y + BucketRim), new(half.X, BucketRim), 0, MathF.PI, stroke, width, pattern);
                }
                else if (kind == TaggedDocument) {
                    scene.StrokeLine(new(max.X - Tag, max.Y - 14), new(max.X, max.Y - 14 - Tag), stroke, width, pattern);
                }
                else if (kind == LinedDocument) {
                    // The rule runs down to the wave.
                    float u = MathF.Min(1, Rule / half.X);
                    scene.StrokeLine(new(min.X + Rule, min.Y), new(min.X + Rule, max.Y - 10 + (24 * u * (1 - u))), Inner(stroke), width, pattern);
                }
                return;
            }
            default: {
                float radius = CornerRadius(kind, half, cornerRadius);
                // A pane's and a subroutine's rules are one path, which a gradient runs across; a lone rule is plain in 13.0.0.
                int rule = kind == WindowPane ? stroke : Inner(stroke);
                if (fill is { } back)
                    scene.FillRectangle(min, max, radius, back);
                if (drawOutline)
                    scene.StrokeRectangle(min, max, radius, stroke, width, pattern);
                if (kind == ShapeKind.Subroutine) {
                    scene.StrokeLine(new(min.X + Bars, min.Y), new(min.X + Bars, max.Y), stroke, width, pattern);
                    scene.StrokeLine(new(max.X - Bars, min.Y), new(max.X - Bars, max.Y), stroke, width, pattern);
                }
                if (kind is LinedRectangle or WindowPane)
                    scene.StrokeLine(new(min.X + Rule, min.Y), new(min.X + Rule, max.Y), rule, width, pattern);
                if (kind is DividedRectangle or WindowPane)
                    scene.StrokeLine(new(min.X, min.Y + Rule), new(max.X, min.Y + Rule), rule, width, pattern);
                if (kind == TaggedRectangle)
                    scene.StrokeLine(new(max.X - Tag, max.Y), new(max.X, max.Y - Tag), stroke, width, pattern);
                if (kind == Console) {
                    // A prompt, ">_", as lines: it is no part of the label.
                    scene.StrokePolyline([min + new Vector2(13, 8), min + new Vector2(19, 11.5f), min + new Vector2(13, 15)], stroke, 1.5f, false);
                    scene.StrokeLine(min + new Vector2(21, 18), min + new Vector2(29, 18), rule, 1.5f);
                }
                if (kind == Browser) {
                    scene.StrokeLine(new(min.X, min.Y + BrowserBar), new(max.X, min.Y + BrowserBar), rule, width, pattern);
                    for (int i = 0; i < 3; i++)
                        scene.FillEllipse(min + new Vector2(12 + (9 * i), 9), new(2.5f), stroke);
                    scene.StrokeRectangle(min + new Vector2(44, 4), min + new Vector2(44 + MathF.Max(size.X - 56, 10), 14), 3, stroke == PixelScene.Foreground ? new RgbaColor(stroke) : new RgbaColor(stroke, 153), width);
                }
                return;
            }
        }
    }

    /// <summary>The color of a rule Mermaid 13 draws in the border color where the outline is a gradient.</summary>
    private static int Inner(int stroke) => stroke == PixelScene.GradientOutline ? PixelScene.PlainOutline : stroke;

    /// <summary>
    /// The outline filled and stroked. Its points are on this frame's stack, so that <see cref="Draw"/>, which loops, has no
    /// <c>stackalloc</c> and is quick-jitted on its first call rather than fully optimised.
    /// </summary>
    private static void DrawOutline(PixelSceneBuilder scene, ShapeKind kind, Vector2 center, Vector2 size, float? cornerRadius, int? fill, bool drawOutline,
        int stroke, float width, StrokePattern? pattern) {
        Span<Vector2> points = stackalloc Vector2[MaxPoints];
        points = points[..Outline(kind, center, size, points, cornerRadius)];
        Vector2 half = size / 2;
        // A cylinder is its two caps' arcs, each half of the points, and the sides between them.
        bool upright = kind is ShapeKind.Cylinder or LinedCylinder or Mermaid13Cylinder or Mermaid13LinedCylinder;
        if (upright || kind is C4Queue or HorizontalCylinder) {
            ArcRuns caps = new(upright ? new(half.X, Cap(kind, size.X)) : new(MathF.Min(SideCap(size.Y), half.X), half.Y), points.Length / 2, points.Length / 2);
            if (fill is { } tube)
                scene.FillPolygon(points, caps, new RgbaColor(tube));
            if (drawOutline)
                scene.StrokePolygon(points, caps, new RgbaColor(stroke), width, pattern);
            // The near half of a queue's right end (shared/shapes/kit.ts queueRim).
            if (drawOutline && kind == C4Queue)
                scene.StrokeArc(new(center.X + half.X - caps.Radii.X, center.Y), caps.Radii, MathF.PI / 2, MathF.PI, stroke, width);
        }
        else {
            if (fill is { } inside)
                scene.FillPolygon(points, inside);
            if (drawOutline)
                scene.StrokePolygon(points, stroke, width, pattern);
        }
    }

    /// <summary>
    /// A cylinder on its side with ends <paramref name="cap"/> deep, the right one's whole ellipse drawn, over the drop shadow
    /// of <paramref name="shadow"/> when there is one.
    /// </summary>
    internal static void DrawSideCylinder(PixelSceneBuilder scene, Vector2 center, Vector2 size, float cap, int? fill, int stroke, float width, DiagramTheme? shadow) {
        Buffer128<Vector2> buffer = default;
        Span<Vector2> points = buffer;
        Vector2 half = size / 2, radii = new(cap, half.Y);
        float near = center.X - half.X + cap, far = center.X + half.X - cap;
        int count = PixelPainter.Arc(points[..64], far, center.Y, cap, half.Y, -Math.PI / 2, Math.PI, false);
        count += PixelPainter.Arc(points.Slice(count, 64), near, center.Y, cap, half.Y, Math.PI / 2, Math.PI, false);
        points = points[..count];
        var caps = new ArcRuns(radii, count / 2, count / 2);
        if (fill is { } tube) {
            if (shadow is not null)
                GraphDrawing.DropShadow(scene, points, shadow);
            scene.FillPolygon(points, caps, new RgbaColor(tube));
        }
        scene.StrokePolygon(points, caps, new RgbaColor(stroke), width);
        scene.StrokeArc(new(far, center.Y), radii, MathF.PI / 2, MathF.PI, stroke, width);
    }

    /// <summary>A curly brace as tall as the node, its ends at <paramref name="at"/> and its tip <see cref="BraceRoom"/> to one side.</summary>
    private static void DrawBrace(PixelSceneBuilder scene, Vector2 at, float height, int direction, int stroke, float width, StrokePattern? pattern) {
        const int Steps = 4;
        float half = height / 2, bend = MathF.Min(BraceRoom / 2, half / 2), side = direction * BraceRoom / 2;
        Span<Vector2> points = stackalloc Vector2[4 * (Steps + 1)];
        for (int i = 0; i <= Steps; i++) {
            float t = i / (float)Steps, rest = (1 - t) * (1 - t);
            // The end bends into the side, and the side into the tip; the lower half mirrors them.
            Vector2 end = new(at.X + (side * (1 - rest)), bend * t * t), tip = new(at.X + (side * (1 + (t * t))), bend * rest);
            points[i] = new(end.X, at.Y - half + end.Y);
            points[Steps + 1 + i] = new(tip.X, at.Y - tip.Y);
            points[^(Steps + 2 + i)] = new(tip.X, at.Y + tip.Y);
            points[^(1 + i)] = new(end.X, at.Y + half - end.Y);
        }
        scene.StrokePolyline(points, new RgbaColor(stroke), width, pattern is { IsSolid: false }, pattern);
    }

    internal static bool IsActor(ShapeKind kind) => kind is >= Actor and <= ActorIcon;

    /// <summary>
    /// An actor's figure at the top of its box, as Mermaid 13 draws it (diagram-usecase render/glyphs.ts and render/assets.ts),
    /// and the chord across the head of a business actor.
    /// </summary>
    internal static void Figure(PixelSceneBuilder scene, ShapeKind kind, Vector2 center, Vector2 size, int? fill, int stroke, float width, StrokePattern? dash, bool business) {
        Vector2 middle = new(center.X, center.Y - (size.Y / 2) + FigurePad + (FigureHeight / 2)), head = middle;
        float radius = 0;
        switch (kind) {
            case ActorIcon: {
                // Without a glyph for its icon the frame is drawn alone.
                Vector2 low = middle + new Vector2(-26, -28), high = middle + new Vector2(26, 24);
                if (fill is { } ground)
                    scene.FillRectangle(low, high, 4, ground);
                scene.StrokeRectangle(low, high, 4, stroke, width, dash);
                return;
            }
            case ActorAwesome: {
                // A head and shoulders.
                const int Steps = 8;
                Span<Vector2> body = stackalloc Vector2[(4 * Steps) + 2];
                int count = 0;
                Curve(body, new(-24, 25), new(-24, 7), new(-14, -3), new(0, -3));
                Curve(body, new(0, -3), new(14, -3), new(24, 7), new(24, 25));
                Curve(body, new(24, 25), new(24, 28), new(21, 30), new(18, 30));
                body[count++] = middle + new Vector2(18, 30);
                Curve(body, new(-18, 30), new(-21, 30), new(-24, 28), new(-24, 25));
                (head, radius) = (middle + new Vector2(0, -21), 13);
                if (fill is { } inside) {
                    scene.FillPolygon(body[..count], inside);
                    scene.FillEllipse(head, new(radius), inside);
                }
                scene.StrokePolygon(body[..count], stroke, width, dash);
                break;

                void Curve(Span<Vector2> points, Vector2 from, Vector2 first, Vector2 second, Vector2 to) {
                    for (int i = 0; i < Steps; i++)
                        points[count++] = middle + Between.Cubic(from, first, second, to, i / (float)Steps);
                }
            }
            case ActorHollow: {
                // An outline with nothing in it.
                ReadOnlySpan<Vector2> half = [new(22, -10), new(22, 0), new(6, 0), new(22, 17), new(13, 28), new(0, 13)];
                Span<Vector2> body = stackalloc Vector2[(half.Length * 2) - 1];
                for (int i = 0; i < half.Length; i++) {
                    body[i] = middle + half[i];
                    body[^(i + 1)] = middle + new Vector2(-half[i].X, half[i].Y);
                }
                (head, radius) = (middle + new Vector2(0, -23), 9);
                scene.StrokePolygon(body, stroke, width, dash);
                break;
            }
            default:
                (head, radius) = (middle + new Vector2(0, -24), 12);
                if (fill is { } face)
                    scene.FillEllipse(head, new(radius), face);
                scene.StrokeLine(middle + new Vector2(0, -12), middle + new Vector2(0, 8), stroke, width, dash);
                scene.StrokeLine(middle + new Vector2(-17, -5), middle + new Vector2(17, -5), stroke, width, dash);
                scene.StrokeLine(middle + new Vector2(0, 8), middle + new Vector2(-15, 28), stroke, width, dash);
                scene.StrokeLine(middle + new Vector2(0, 8), middle + new Vector2(15, 28), stroke, width, dash);
                break;
        }
        scene.StrokeEllipse(head, new(radius), stroke, width, dash);
        if (business) {
            // 0.6 of the radius off the head's centre, at 60 degrees.
            Vector2 chord = head + (radius * new Vector2(0.5196152f, 0.3f)), along = radius * new Vector2(0.4f, -0.6928203f);
            scene.StrokeLine(chord - along, chord + along, stroke, width);
        }
    }

    /// <summary>The mark of a business use case: from beside its label's block, low on the ellipse's right, to its edge, high on it.</summary>
    internal static void Slash(PixelSceneBuilder scene, Vector2 center, Vector2 size, int stroke, float width) {
        const float Inset = 2, Beside = 20;
        Vector2 radii = size / 2;
        float from = radii.X - Beside + Inset, to = radii.X - Inset;
        scene.StrokeLine(center + new Vector2(from, Edge(from)), center + new Vector2(to, -Edge(to)), stroke, width);

        float Edge(float x) {
            return radii.Y * MathF.Sqrt(MathF.Max(0, 1 - (x / radii.X * (x / radii.X))));
        }
    }

    /// <summary>The points of <see cref="TopRounded"/>.</summary>
    internal const int TopRoundedPoints = 16;

    /// <summary>The outline, from the lower left corner, of a box whose top corners are v12's quadratic curves of <paramref name="radius"/>.</summary>
    internal static void TopRounded(Span<Vector2> outline, Vector2 min, Vector2 size, float radius) {
        const int Steps = 6;
        float right = min.X + size.X;
        int n = 0;
        outline[n++] = new(min.X, min.Y + size.Y);
        for (int i = 0; i <= Steps; i++)
            outline[n++] = Quadratic(new(min.X, min.Y + radius), min, new(min.X + radius, min.Y), i / (float)Steps);
        for (int i = 0; i <= Steps; i++)
            outline[n++] = Quadratic(new(right - radius, min.Y), new(right, min.Y), new(right, min.Y + radius), i / (float)Steps);
        outline[n] = new(right, min.Y + size.Y);

        static Vector2 Quadratic(Vector2 from, Vector2 control, Vector2 to, float t) {
            return ((1 - t) * (1 - t) * from) + (2 * (1 - t) * t * control) + (t * t * to);
        }
    }
}
