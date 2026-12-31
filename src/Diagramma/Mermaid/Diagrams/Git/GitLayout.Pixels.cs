using System.Linq;
using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Git;

internal static partial class GitLayout {
    /// <summary>Mermaid 13's tag box padding above and below its text (diagram-gitgraph layout/metrics.ts tag padY).</summary>
    private const float TagPadY = 2;

    /// <summary>LR: an id box's top below its commit (diagram-gitgraph layout/metrics.ts commitLabel boxTop).</summary>
    private const float IdBoxTop = 13.5f;

    /// <summary><paramref name="point"/> turned <paramref name="degrees"/> about <paramref name="about"/>, as SVG's <c>rotate</c>.</summary>
    private static Vector2 Turn(Vector2 point, Vector2 about, float degrees) =>
        degrees == 0 ? point : new PointRotation(degrees, about).Turn(point);

    /// <summary>
    /// Mermaid 13's default and dark themes' label box of a branch after the first, with the node colours: the slot's tint
    /// (<c>gitBranchLabelBkgN</c>) where the branch keeps its slot's colour, the slot's pale fill on a light theme, its outline
    /// mixed into the page at 16 % on a dark one.
    /// </summary>
    private static int IndigoLabelFill(DiagramTheme theme, in GitPaint paint, int branch, int color) {
        // Seven label slots go round the branches after the first (render/paint.ts slot): the ninth branch takes slot 1 again,
        // its authored fill or its tint (13.0.0 fills the ninth box with --_gbk1, as the second).
        int label = ((branch - 1) % GitPaint.BranchLabelSlots) + 1;
        if (paint.BranchLabelFill(label) is { } authored)
            return authored;
        SceneStyle slot = theme.SlotStyle(label);
        // gitPaletteColors is not read where the theme has a border palette (render/paint.ts plain, laneOf).
        if (slot.Stroke.Rgb != color)
            return color;
        return theme.IsDark == true ? ThemeVariables.Mix(color, theme.Background.Rgb, 0.16) : slot.Fill.Rgb;
    }

    /// <summary>
    /// A lane per branch. Links leave a lane at a commit and run along the other: branching off at the parent, merging at the
    /// child. They turn only at commits, so text beside a commit (rather than under it) is never in their way.
    /// </summary>
    private static bool Draw(PixelChart chart, List<Branch> branches, List<Commit> commits, string direction, GitPaint paint, GitConfiguration.GitSettings settings, string? title) {
        int[] order = LaneOrder(branches);
        for (int i = 0; i < order.Length; i++)
            branches[order[i]].Lane = i;
        bool vertical = direction is "TB" or "BT", reverse = direction is "BT" or "RL";
        // A commit's step along time: its index, or with parallelCommits one past its furthest parent made before it (roots at 0).
        int[] slot = new int[commits.Count];
        int slots = commits.Count;
        if (settings.ParallelCommits) {
            slots = 0;
            for (int i = 0; i < commits.Count; i++) {
                int step = 0;
                foreach (int parent in (ReadOnlySpan<int>)[commits[i].First, commits[i].Second, commits[i].Cherry]) {
                    if (parent >= 0 && parent < i)
                        step = Math.Max(step, slot[parent] + 1);
                }

                slot[i] = step;
                slots = Math.Max(slots, step + 1);
            }
        }
        else {
            for (int i = 0; i < slot.Length; i++)
                slot[i] = i;
        }
        // Mermaid 13's one layout in every theme; the theme family picks only the paint and its git tokens (GitPaint).
        bool classic = paint.ClassicLook;
        DiagramTheme theme = chart.Options.Theme ?? DiagramTheme.Mermaid12;
        // The theme's drop shadow (dropShadow): none in the classic family, or where the document sets none.
        bool shadow = theme.CastsShadow;
        // PixelScene applies the default 1.25 line width; compensate to preserve Mermaid's authored widths.
        static float Stroke(float width) {
            return width * 0.8f;
        }
        // Mermaid 13's paint (diagram-gitgraph render/paint.ts) follows the two flags, not the family: gitNodeColors puts the
        // node colours on the labels, tags and bullet insides (false: v12's classic label backgrounds, tag colours, 2-dash lane
        // lines and 3 px reverse crosses), and which branches take the node colours follows gitPaletteColors and whether the
        // theme has a border palette (Mermaid 13's default and dark, redux-color).
        bool nodeColors = paint.NodeColors, indigo = paint.Family == ThemeFamily.Indigo;
        // The texts' ink: the text colour in the default and dark themes (gitTextInk), else the node border (render/paint.ts textInk).
        int textInk = (paint.TextInk ?? (indigo ? theme.Text : theme.NodeStroke)).Rgb;
        bool bordered = paint.BorderPalette;
        float strokeWidth = theme.Tokens.StrokeWidth;
        bool dark = theme.IsDark == true;
        // The git palette is not read where the theme has a border palette: an authored git0 leaves the first branch the line ink.
        int mainInk = (paint.Ink ?? (!indigo ? theme.NodeStroke : paint.AuthoredGit0 ? theme.Line : chart.GitColor(0, false))).Rgb;
        // The classic paint's colours: v12's primaryColor and secondaryColor, which the default and dark themes leave at v12
        // dark's or #cccccc (render/paint.ts inset, commitLabel, tag).
        int primary = (paint.PrimaryColor ?? (!indigo ? theme.GitTagLabelBackground ?? theme.NodeFill : dark ? 0x1f2020 : 0xcccccc)).Rgb;
        int secondary = paint.SecondaryColor ?? (dark ? 0x474949 : ThemeVariables.Adjust(primary, -120));
        int inset = (nodeColors ? theme.NodeFill : primary).Rgb;
        // The title in 18 px regular, over the drawing (diagram-gitgraph layout/layout.ts titleOf).
        LabelFont titleFont = chart.Font with { Size = chart.Font.Size * (18 / 16f) };
        float top = chart.Begin(title, titleFont, bold: false);
        bool titled = chart.Scene.Heading is not null;
        float radius = paint.CommitRadius, gap = chart.Em(0.5f), margin = chart.Margin, pad = chart.Em(0.4f), side = 5;
        LabelFont idFont = chart.Font with { Size = chart.Font.Size * (paint.CommitLabelFontSize / 16) };
        LabelFont tagFont = chart.Font with { Size = chart.Font.Size * (paint.TagLabelFontSize / 16) };
        // Branch names are set in the theme's fontSize (diagram-gitgraph layout/env.ts fonts.branch): 16 px in the classic family, 14
        // in redux, indigo and neo; bold outside the classic look (Mermaid's 600 has no semibold here).
        float branchSize = theme.Tokens.FontSize;
        LabelFont branchFont = branchSize == 16 ? chart.Font : chart.Font with { Size = chart.Font.Size * (branchSize / 16) };
        LabelDecoration branchWeight = classic ? LabelDecoration.None : LabelDecoration.Bold, idWeight = classic ? LabelDecoration.None : LabelDecoration.Bold;
        // Mermaid 13: the name's lines, boxExtraY 4 and branchLabelPaddingY (diagram-gitgraph layout/labels.ts, metrics.ts branchLabel).
        float branchHeight = branchFont.LineHeight + 4 + paint.BranchLabelPaddingY;
        var ids = new PixelText[commits.Count];
        var tags = new List<string>[commits.Count];
        // LR: the last commit of each lane with a level id, and with tags; and the step that keeps each clear of the next.
        int[] lastId = new int[branches.Count], lastTag = new int[branches.Count];
        lastId.AsSpan().Fill(-1);
        lastTag.AsSpan().Fill(-1);
        float stride = 50;
        bool rotate = settings.RotateCommitLabel;
        // TB/BT: ids turn -45 degrees about their bullet (diagram-gitgraph layout/metrics.ts commitLabel.angle).
        float idAngle = rotate ? -45 : 0;
        for (int i = 0; i < commits.Count; i++) {
            string[] lines = commits[i].Label.Split('\n');
            bool showId = settings.ShowCommitLabel && commits[i].Cherry < 0 && (commits[i].Second < 0 || commits[i].ExplicitId);
            // Measured at the theme's fontWeight, as drawn: regular in the classic and neo families (diagram-gitgraph
            // layout/env.ts fonts.commit).
            ids[i] = new PixelText((showId ? lines[0] : "").AsMemory(), idFont, vertical ? chart.Em(20) : float.PositiveInfinity, !classic, literal: true);
            tags[i] = [.. lines.Skip(commits[i].Cherry >= 0 ? 2 : 1).Select(static tag => tag.StartsWith("🍒 ", StringComparison.Ordinal) ? "from " + tag[3..] : tag)];
            // Mermaid tags a cherry-pick with no `tag:` with the commit it picks; `tag: ""` writes none.
            bool picked = commits[i].Cherry >= 0 && tags[i].Count == 0 && !commits[i].Tagged && lines.Length > 1 && lines[1].StartsWith("🍒 ", StringComparison.Ordinal);
            if (picked)
                tags[i].Add(string.Concat("cherry-pick:", lines[1].AsSpan(3)));
            if (vertical)
                continue;
            int row = branches[commits[i].Branch].Lane;
            if (!rotate && ids[i].Size.X > 0) {
                if (lastId[row] is >= 0 and var before)
                    stride = MathF.Max(stride, (((ids[before].Size.X + ids[i].Size.X) / 2) + side) / Math.Max(1, slot[i] - slot[before]));
                lastId[row] = i;
            }
            if (tags[i].Count > 0) {
                if (lastTag[row] is >= 0 and var before)
                    stride = MathF.Max(stride, (((SideFlagWidth(tags[before]) + SideFlagWidth(tags[i])) / 2) + 16 + gap) / Math.Max(1, slot[i] - slot[before]));
                lastTag[row] = i;
            }
        }
        float BranchWidth(string text) {
            return BranchTextWidth(text) + 18 + paint.BranchLabelPaddingX;
        }

        float BranchTextWidth(string text) {
            return WidestLine(text, static (chart, font, line, classic) =>
                    font.Measure(line, !classic));
        }
        // A branch name of several lines (a quoted name with a line break, Mermaid 13 e2e git #97) stacks them in a taller box.
        float branchLine = branchFont.LineHeight;
        float BranchHeight(string text) {
            return branchHeight + (text.AsSpan().Count('\n') * branchLine);
        }

        float WidestLine(string text, Func<PixelChart, LabelFont, ReadOnlySpan<char>, bool, float> measure) {
            if (!text.Contains('\n'))
                return measure(chart, branchFont, text, classic);
            float most = 0;
            foreach (Range line in text.AsSpan().Split('\n'))
                most = MathF.Max(most, measure(chart, branchFont, text.AsSpan(line).Trim(), classic));
            return most;
        }
        // Mermaid 13 steps commits a fixed 50 px apart (diagram-gitgraph layout/metrics.ts axis: step 40 + offset 10). Not
        // Mermaid's: in LR the step grows where two level ids, or two commits' tags, of one lane would run into each other
        // (deliberate-differences.json, level commit labels).
        // TB/BT are laid out in Mermaid 13's own frame (diagram-gitgraph layout/place.ts, labels.ts): a lane's position across,
        // commits from 40 down in steps of 50, the lines from 30 to maxPos. Its bounds then move to the margin and the top.
        Span<Vector2> corners = stackalloc Vector2[6];
        float[] lanePos = new float[branches.Count];
        float maxPos = 30 + (slots * stride);
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        float length = (slots - 1) * stride;
        // LR's `gitLaneShift` moves the lanes, their labels, commits and arrows together, so the drawing is the same
        // (layout/place.ts, labels.ts, arrows.ts). Ids and tags stand off a bullet larger than the theme's by the difference
        // (deliberate-differences.json); at the theme's radius they are where Mermaid 13 puts them.
        float lift = MathF.Max(0, radius - paint.ThemeCommitRadius);
        // LR: every label box ends where the line starts, 10 before the first commit, less 35 (5 with level ids) and plus
        // gitBranchLabelPaddingX (layout/labels.ts lanesOf: the name, 4, 30 with turned ids and 19 to its left, 18 and the padding across).
        float labelRight = -10 - (rotate ? 35 : 5) + paint.BranchLabelPaddingX;
        // Not Mermaid's: the box ends at least 5 short of the first commit's bullet, where Mermaid 13 lets a wide
        // gitBranchLabelPaddingX or level ids run it into the bullet (deliberate-differences.json, level commit labels).
        labelRight = MathF.Min(labelRight, -radius - 5);
        // Lanes are 50 apart, 40 more with turned ids and, in TB and BT, half the branch name more; where a name's box would
        // overlap the one before, its lane moves out until they are labelGap (10) apart (layout/place.ts). LaneSpacing adds what
        // Mermaid's fixed pitch does not look at.
        int[] laneOf = new int[commits.Count];
        float[] along = new float[commits.Count];
        for (int i = 0; i < commits.Count; i++) {
            laneOf[i] = branches[commits[i].Branch].Lane;
            along[i] = AlongLanes(Along(slot[i], 0, true)).X;
        }
        var spacing = new LaneSpacing(laneOf, branches.Count, along, reverse);
        for (int i = 0; branches.Count > 1 && i < commits.Count; i++) {
            Vector2 center = Along(slot[i], 0, true);
            int lane = laneOf[i];
            spacing.Add(i, lane, 0, Quad.Box(along[i] - radius, along[i] + radius, -radius, radius));
            if (ids[i].Size.X > 0) {
                if (vertical)
                    SideIdBox(center, ids[i], corners);
                else
                    FlatIdBox(center, ids[i], corners);
                spacing.Add(i, lane, 1, new Quad(AlongLanes(corners[0]), AlongLanes(corners[1]), AlongLanes(corners[2]), AlongLanes(corners[3])));
            }
            if (tags[i].Count > 0) {
                // The flags' body, all of them: from the first one's far side to the last one's near side.
                float flagWidth = SideFlagWidth(tags[i]);
                Flag(center, 0, tags[i].Count, flagWidth, corners);
                (Vector2 a, Vector2 b) = vertical ? (corners[4], corners[5]) : (corners[2], corners[3]);
                Flag(center, tags[i].Count - 1, tags[i].Count, flagWidth, corners);
                (Vector2 c, Vector2 d) = vertical ? (corners[2], corners[3]) : (corners[4], corners[5]);
                spacing.Add(i, lane, 2, new Quad(AlongLanes(a), AlongLanes(b), AlongLanes(c), AlongLanes(d)));
            }
            spacing.Line(lane, along[i], along[i], paint.ArrowWidth);
            foreach (int parent in (ReadOnlySpan<int>)[commits[i].First, commits[i].Cherry]) {
                if (parent >= 0 && parent != i)
                    spacing.Line(lane, along[parent], along[i], paint.ArrowWidth);
            }
            if (commits[i].Second is >= 0 and var second && second != i && !Rerouted(i, second))
                spacing.Line(laneOf[second], along[second], along[i], paint.ArrowWidth);
        }
        float at = 0, nameEnd = float.NegativeInfinity;
        for (int l = 0; l < order.Length; l++) {
            string name = branches[order[l]].Name;
            float nameWidth = BranchTextWidth(name), boxWidth = BranchWidth(name), boxHeight = BranchHeight(name);
            if (settings.ShowBranches) {
                (float start, float size) = vertical ? (SideBoxLeft(nameWidth), boxWidth) : (-boxHeight / 2, boxHeight);
                if (at + start < nameEnd)
                    at = nameEnd + 10 - start;
                spacing.Name(l, vertical ? Quad.Box(SideBoxTop(boxHeight), SideBoxTop(boxHeight) + boxHeight, start, start + size)
                    : Quad.Box(labelRight - boxWidth, labelRight, start, start + size));
                nameEnd = start + size;
            }
            at = spacing.Clear(l, at, lanePos);
            nameEnd += at;
            lanePos[l] = at;
            at += 50 + (rotate ? 40 : 0) + (vertical ? nameWidth / 2 : 0);
        }
        if (vertical) {
            // What is drawn (layout/layout.ts drawnBounds): lines with half their stroke, label boxes, bullets, ids and tags
            // at every corner their turn moves.
            for (int b = 0; settings.ShowBranches && b < branches.Count; b++) {
                float pos = lanePos[branches[b].Lane], nameWidth = BranchTextWidth(branches[b].Name);
                Cover(new(pos, 30 - (strokeWidth / 2)));
                Cover(new(pos, maxPos + (strokeWidth / 2)));
                float boxTop = SideBoxTop(BranchHeight(branches[b].Name));
                Cover(new(pos + SideBoxLeft(nameWidth), boxTop));
                Cover(new(pos + SideBoxLeft(nameWidth) + BranchWidth(branches[b].Name), boxTop + BranchHeight(branches[b].Name)));
            }
            for (int i = 0; i < commits.Count; i++) {
                Vector2 center = SideAt(i);
                Cover(center - new Vector2(radius));
                Cover(center + new Vector2(radius));
                bool showId = settings.ShowCommitLabel && commits[i].Cherry < 0 && (commits[i].Second < 0 || commits[i].ExplicitId);
                if (showId) {
                    SideIdBox(center, ids[i], corners);
                    for (int k = 0; k < 4; k++)
                        Cover(corners[k]);
                }
                float flagWidth = SideFlagWidth(tags[i]);
                for (int t = 0; t < tags[i].Count; t++) {
                    SideFlag(center, t, tags[i].Count, flagWidth, corners);
                    for (int k = 0; k < 6; k++)
                        Cover(corners[k]);
                    SideFlagText(center, t, tags[i].Count, tagFont.Measure(tags[i][t]), corners);
                    for (int k = 0; k < 4; k++)
                        Cover(corners[k]);
                }
            }
            if (low.X > high.X)
                (low, high) = (Vector2.Zero, Vector2.Zero);
        }
        if (!vertical) {
            // LR, in a frame with the first commit of the first lane at 0 (layout/layout.ts drawnBounds): the lines from 10
            // before the first commit with half their stroke, the label boxes ending 35 before the line's start (5 with level
            // ids) less gitBranchLabelPaddingX, the bullets, the ids' boxes at every corner their turn moves, the tags and the
            // arrows' corners with half their stroke.
            for (int b = 0; settings.ShowBranches && b < branches.Count; b++) {
                float spine = lanePos[branches[b].Lane], width = BranchWidth(branches[b].Name), height = BranchHeight(branches[b].Name);
                Cover(new(-10 - (strokeWidth / 2), spine - (strokeWidth / 2)));
                Cover(new(length + 40 + (strokeWidth / 2), spine + (strokeWidth / 2)));
                Cover(new(labelRight - width, spine - (height / 2)));
                Cover(new(labelRight, spine + (height / 2)));
            }
            for (int i = 0; i < commits.Count; i++) {
                Vector2 center = Along(slot[i], branches[commits[i].Branch].Lane, true);
                Cover(center - new Vector2(radius));
                Cover(center + new Vector2(radius));
                bool showId = settings.ShowCommitLabel && commits[i].Cherry < 0 && (commits[i].Second < 0 || commits[i].ExplicitId);
                if (showId) {
                    FlatIdBox(center, ids[i], corners);
                    for (int k = 0; k < 4; k++)
                        Cover(corners[k]);
                }
                float flagWidth = SideFlagWidth(tags[i]);
                for (int t = 0; t < tags[i].Count; t++) {
                    FlatFlag(center, t, tags[i].Count, flagWidth, corners);
                    for (int k = 0; k < 6; k++)
                        Cover(corners[k]);
                }
                // A link's vertices (Link): both commits and its turn, at the parent's time on the child's lane (branching) or
                // at the child's on the parent's (merging).
                Vector2 reach = new(paint.ArrowWidth / 2);
                for (int k = 0; k < 3; k++) {
                    int parent = k switch { 0 => commits[i].First, 1 => commits[i].Second, _ => commits[i].Cherry };
                    if (parent < 0 || parent == i)
                        continue;
                    Vector2 from = Along(slot[parent], branches[commits[parent].Branch].Lane, true);
                    Vector2 turn = k == 1 ? Along(slot[i], branches[commits[parent].Branch].Lane, true) : Along(slot[parent], branches[commits[i].Branch].Lane, true);
                    (low, high) = (Vector2.Min(low, Vector2.Min(Vector2.Min(from, turn), center) - reach), Vector2.Max(high, Vector2.Max(Vector2.Max(from, turn), center) + reach));
                }
            }
            if (low.X > high.X)
                (low, high) = (Vector2.Zero, Vector2.Zero);
        }
        float titleCenter = 0, titleMiddle = 0;
        if (titled) {
            // Centred over the drawing, its baseline `gitGraph.titleTopMargin` (25) above 0, which is `gitLaneShift` less 2 over
            // the first lane in LR.
            Vector2 size = chart.TitleSize;
            float titleBottom = -25 - settings.TitleShift - (vertical ? 0 : paint.LaneShift - 2) + size.Y - titleFont.Ascent - chart.TitleLift(25 + settings.TitleShift);
            (titleCenter, titleMiddle) = ((low.X + high.X) / 2, titleBottom - (titleFont.LineHeight / 2));
            Cover(new(titleCenter - (size.X / 2), titleBottom - size.Y));
            Cover(new(titleCenter + (size.X / 2), titleBottom));
            top = margin;
        }
        Vector2 origin = new(margin - low.X, top - low.Y);
        if (titled)
            chart.SetTitleBottom(origin.Y + titleMiddle);
        // A commit's part has its index; a derived id is drawn but, like Mermaid's generated ids, is not the part's id.
        foreach (Commit commit in commits)
            chart.Scene.Part(ScenePartKind.Node, commit.ExplicitId ? commit.Id : string.Empty, commit.Label, sourceSpan: commit.Span, ast: commit.Ast);
        for (int b = 0; b < branches.Count; b++) {
            if (!settings.ShowBranches) {
                // Mermaid 13 draws neither the lane's line nor its label; the branch is still part of the graph.
                chart.Scene.Part(ScenePartKind.Group, branches[b].Name, branches[b].Name, sourceSpan: branches[b].Span, ast: branches[b].Span is null ? AstName.None : null);
                continue;
            }
            int lane = branches[b].Lane, color = BranchColor(lane);
            Vector2 start = AtStep(0, branches[b].Lane, false), end = AtStep(slots - 1, branches[b].Lane, false);
            Vector2 a = start - new Vector2(10, 0);
            Vector2 z = end + new Vector2(40, 0);
            if (vertical) {
                // TB runs from 30 down to maxPos, BT the other way (layout/labels.ts lanesOf).
                float pos = lanePos[branches[b].Lane];
                (a, z) = (origin + new Vector2(pos, reverse ? maxPos : 30), origin + new Vector2(pos, reverse ? 30 : maxPos));
            }
            int lineInk = (paint.CommitLineColor ?? (classic ? theme.Line : theme.ClusterStroke)).Rgb;
            chart.Scene.StrokeBezier([a, Between.Lerp(a, z, 1 / 3f), Between.Lerp(a, z, 2 / 3f), z], lineInk,
                Stroke(strokeWidth), true, nodeColors ? (4, 2) : (2, 2));
            float width = BranchWidth(branches[b].Name), height = BranchHeight(branches[b].Name);
            // TB/BT: the box starts half the name and 10 left of the lane, and `gitBranchLabelShiftX` more; it stands
            // `gitBranchLabelOffsetY` above 0 (TB) or below maxPos (BT) (layout/labels.ts labelSpan, lanesOf).
            float x = vertical ? origin.X + lanePos[branches[b].Lane] + SideBoxLeft(BranchTextWidth(branches[b].Name)) : origin.X + labelRight - width;
            float y = vertical ? origin.Y + SideBoxTop(height) : start.Y - (height / 2);
            int part = chart.Scene.Part(ScenePartKind.Group, branches[b].Name, branches[b].Name, sourceSpan: branches[b].Span, ast: branches[b].Span is null ? AstName.None : null);
            chart.Scene.Line(part, a, z);
            chart.Scene.Area(part, new(x, y), new(x + width, y + height));
            // The theme's drop shadow behind every branch label box, none in the classic family (render/paint.ts boxFilter).
            (int boxFill, int? boxStroke) = LabelBox(lane, color);
            if (shadow) {
                chart.Scene.FillShadowRectangle(new Vector2(x, y) + GraphDrawing.ShadowOffset(theme), new Vector2(x + width, y + height) + GraphDrawing.ShadowOffset(theme),
                    paint.BranchLabelRadius, GraphDrawing.ShadowInk(theme));
            }

            chart.Fill(x, y, width, height, boxFill, radius: paint.BranchLabelRadius);
            if (boxStroke is { } outline)
                chart.Outline(x, y, width, height, outline, Stroke(strokeWidth), paint.BranchLabelRadius);
            string label = branches[b].Name;
            int count = label.AsSpan().Count('\n') + 1, row = 0;
            foreach (Range range in label.AsSpan().Split('\n')) {
                // An SVG collapses the indentation a quoted name carries onto its next line; so does this.
                string line = count == 1 ? label : label.AsSpan(range).Trim().ToString();
                float middle = y + (height / 2) + ((row++ - ((count - 1) / 2f)) * branchLine);
                float textWidth = BranchTextWidth(line);
                // A branch in a git palette slot in the theme's gitBranchLabel, black or white on a filled box where the theme has
                // none; a plain branch's name in the text ink, which is the node border outside the default and dark themes
                // (render/paint.ts laneOf: gitTextInk, else nodeBorder); otherwise the classic family's node text or the text ink.
                int nameInk = !bordered && !Plain(lane) && theme.GitBranchLabels is { Count: > 0 } inks && inks[lane % inks.Count].Rgb is >= 0 and var ink ? ink
                    : boxStroke is null && boxFill == color ? PixelChart.Contrast(color)
                    : !Plain(lane) && classic ? theme.SlotInk : textInk;
                chart.Put(line, branchFont, x + ((width - textWidth) / 2), middle, textWidth, nameInk, branchWeight);
            }
        }
        var tracks = new LinkTracks(lanePos);
        for (int i = 0; i < commits.Count; i++) {
            Link(i, commits[i].First, true);
            Link(i, commits[i].Second, false);
            // A cherry-pick of its branch's own head has one link (Mermaid's repeated parent).
            if (commits[i].Cherry != commits[i].First)
                Link(i, commits[i].Cherry, true);
        }
        // The drawing is what is drawn (layout/layout.ts drawnBounds), in both frames.
        float right = origin.X + high.X, bottom = origin.Y + high.Y;
        for (int i = 0; i < commits.Count; i++) {
            Commit commit = commits[i];
            Vector2 center = At(i, branches[commit.Branch].Lane, true);
            int color = BranchColor(laneOf[i]);
            if (commit.Type == GitCommitType.Highlight) {
                // The outer square: the node fill behind the first branch's ink where the theme has a border palette, the
                // inverse of a palette colour (gitInv), else the branch colour; the inner one in the bullet inside.
                bool plain = Plain(laneOf[i]);
                int outer = plain ? bordered ? theme.NodeFill.Rgb : mainInk : bordered ? color
                    : theme.GitInverse is { Count: > 0 } inverses && inverses[laneOf[i] % inverses.Count].Rgb is >= 0 and var inverse ? inverse : ThemeVariables.Invert(color);
                chart.Fill(center.X - radius, center.Y - radius, radius * 2, radius * 2, outer);
                // Mermaid outlines the square 1 px in its own colour, a plain branch's in the first branch's ink.
                chart.Outline(center.X - radius, center.Y - radius, radius * 2, radius * 2, plain ? mainInk : outer, Stroke(1));
                float inner = paint.HighlightInnerSize / 2;
                chart.Fill(center.X - inner, center.Y - inner, inner * 2, inner * 2, inset);
            }
            else {
                // A cherry-pick's body is the first branch's ink with the node colours, else the text colour, on every branch.
                chart.Scene.FillEllipse(center, new(radius), commit.Cherry >= 0 ? nodeColors ? mainInk : theme.Text : color);
            }

            if (commit.Type == GitCommitType.Reverse) {
                float arm = paint.ReverseCrossSize, crossWidth = nodeColors ? strokeWidth : 3;
                chart.Scene.StrokeLine(center - new Vector2(arm), center + new Vector2(arm), inset, Stroke(crossWidth));
                chart.Scene.StrokeLine(center + new Vector2(-arm, arm), center + new Vector2(arm, -arm), inset, Stroke(crossWidth));
            }
            else if (commit.Second >= 0) {
                chart.Scene.FillEllipse(center, new(paint.MergeRadius), inset);
            }
            else if (commit.Cherry >= 0) {
                int cherryInk = (theme.GitCherryPick ?? (dark ? 0x000000 : 0xffffff)).Rgb;
                float dot = paint.CherryPickDotRadius;
                Vector2 left = center + new Vector2(-3, 2), rightCherry = center + new Vector2(3, 2), stem = center + new Vector2(0, -5);
                chart.Scene.FillEllipse(left, new(dot), cherryInk);
                chart.Scene.FillEllipse(rightCherry, new(dot), cherryInk);
                chart.Scene.StrokeLine(left - Vector2.UnitY, stem, cherryInk, Stroke(1));
                chart.Scene.StrokeLine(rightCherry - Vector2.UnitY, stem, cherryInk, Stroke(1));
            }
            chart.Scene.Area(i, center - new Vector2(radius), center + new Vector2(radius));
            bool showLabel = settings.ShowCommitLabel && commit.Cherry < 0 && (commit.Second < 0 || commit.ExplicitId);
            if (vertical) {
                // TB/BT (layout/labels.ts commitLabel, tagsOf): the id left of the bullet, turned -45 degrees about it (level with
                // `rotateCommitLabel: false`); the tags as flags turned 45 degrees about the commit's raw position and shifted
                // (12, 12), their text (14, 14).
                Vector2 frame = center - origin, min = center - new Vector2(radius), max = center + new Vector2(radius);
                if (showLabel) {
                    SideIdBox(frame, ids[i], corners);
                    for (int k = 0; k < 4; k++) {
                        corners[k] += origin;
                        (min, max) = (Vector2.Min(min, corners[k]), Vector2.Max(max, corners[k]));
                    }
                    if (!nodeColors)
                        chart.Scene.FillPolygon(corners[..4], new RgbaColor(CommitLabelFill(), 128));
                    float y = frame.Y - 10 + (idFont.LineHeight / 2);
                    foreach ((string text, float width) in ids[i].Lines) {
                        Vector2 end = Turn(new(frame.X - 16, y), frame, idAngle) + origin;
                        chart.Put(text, idFont, end.X, end.Y, width, CommitLabelInk(), idWeight, GeometryAnchor.End, idAngle);
                        y += idFont.LineHeight;
                    }
                }
                float flagWidth = SideFlagWidth(tags[i]);
                (int tagFill, int tagBorder, int tagText) = TagInks();
                for (int t = 0; t < tags[i].Count; t++) {
                    SideFlag(frame, t, tags[i].Count, flagWidth, corners);
                    for (int k = 0; k < 6; k++) {
                        corners[k] += origin;
                        (min, max) = (Vector2.Min(min, corners[k]), Vector2.Max(max, corners[k]));
                    }
                    // With the node colours a tag casts the theme's shadow too (render/paint.ts tag.filter).
                    if (shadow && nodeColors)
                        GraphDrawing.DropShadow(chart.Scene, corners, theme);
                    chart.Scene.FillPolygon(corners, tagFill);
                    chart.Scene.StrokePolygon(corners, tagBorder, Stroke(1));
                    float raw = frame.Y - 10, middle = raw + ((tags[i].Count - 1 - t) * 20);
                    chart.Scene.FillEllipse(Turn(new(frame.X + 2, middle), new(frame.X, raw), 45) + new Vector2(12) + origin, new(1.5f), theme.Text);
                    float textWidth = tagFont.Measure(tags[i][t]);
                    Vector2 start = Turn(new(frame.X + 5, middle), new(frame.X, raw), 45) + new Vector2(14) + origin;
                    chart.Put(tags[i][t], tagFont, start.X, start.Y, textWidth, tagText, LabelDecoration.None, GeometryAnchor.Start, 45);
                }
                chart.Scene.Area(i, min, max);
            }
            else {
                // LR (layout/labels.ts commitLabel, tagsOf): the id under its bullet, turned -45 degrees with its box (level
                // with `rotateCommitLabel: false`); the tags stacked over it, the nearest last.
                Vector2 min = center - new Vector2(radius), max = center + new Vector2(radius);
                if (showLabel) {
                    FlatIdBox(center, ids[i], corners);
                    for (int k = 0; k < 4; k++)
                        (min, max) = (Vector2.Min(min, corners[k]), Vector2.Max(max, corners[k]));
                    if (!nodeColors) {
                        if (rotate)
                            chart.Scene.FillPolygon(corners[..4], new RgbaColor(CommitLabelFill(), 128));
                        else
                            chart.Fill(corners[0].X, corners[0].Y, corners[2].X - corners[0].X, corners[2].Y - corners[0].Y, CommitLabelFill(), 128);
                    }
                    float y = center.Y + IdBoxTop + 2 + lift + (idFont.LineHeight / 2);
                    foreach ((string text, float width) in ids[i].Lines) {
                        if (rotate) {
                            Vector2 end = FlatId(center, ids[i].Size.X, new(center.X + (width / 2), y));
                            chart.Put(text, idFont, end.X, end.Y, width, CommitLabelInk(), idWeight, GeometryAnchor.End, -45);
                        }
                        else {
                            chart.Put(text, idFont, center.X - (width / 2), y, width, CommitLabelInk(), idWeight);
                        }

                        y += idFont.LineHeight;
                    }
                }
                float flagWidth = SideFlagWidth(tags[i]);
                (int tagFill, int tagBorder, int tagText) = TagInks();
                for (int t = 0; t < tags[i].Count; t++) {
                    FlatFlag(center, t, tags[i].Count, flagWidth, corners);
                    for (int k = 0; k < 6; k++)
                        (min, max) = (Vector2.Min(min, corners[k]), Vector2.Max(max, corners[k]));
                    // With the node colours a tag casts the theme's shadow too (render/paint.ts tag.filter).
                    if (shadow && nodeColors)
                        GraphDrawing.DropShadow(chart.Scene, corners, theme);
                    chart.Scene.FillPolygon(corners, tagFill);
                    chart.Scene.StrokePolygon(corners, tagBorder, Stroke(1));
                    float middle = (corners[0].Y + corners[1].Y) / 2, textWidth = tagFont.Measure(tags[i][t]);
                    chart.Scene.FillEllipse(new(center.X - (flagWidth / 2) - 8, middle), new(1.5f), theme.Text);
                    chart.Put(tags[i][t], tagFont, center.X - (textWidth / 2), middle, textWidth, tagText, LabelDecoration.None);
                }
                chart.Scene.Area(i, min, max);
            }
        }
        return chart.Finish(right + margin, bottom + margin, titled ? origin.X + titleCenter : null);

        Vector2 At(int commit, int row, bool turned) {
            return AtStep(slot[commit], row, turned);
        }

        Vector2 AtStep(int time, int row, bool turned) {
            return origin + Along(time, row, turned);
        }

        // A commit's place before the drawing moves to the margin: TB/BT in Mermaid 13's frame, LR with the first commit of the
        // first lane at 0.
        Vector2 Along(int time, int row, bool turned) {
            int step = turned && reverse ? slots - 1 - time : time;
            return vertical ? new Vector2(lanePos[row], 40 + (step * stride)) : new Vector2(step * stride, lanePos[row]);
        }

        // TB/BT, in Mermaid 13's frame: a commit's bullet, along from 40 (BT from the far end).
        Vector2 SideAt(int commit) {
            int step = reverse ? slots - 1 - slot[commit] : slot[commit];
            return new(lanePos[branches[commits[commit].Branch].Lane], 40 + (step * stride));
        }

        void Cover(Vector2 point) {
            (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
        }

        // TB/BT: a branch label box's left edge from its lane (half the name, 10 and gitBranchLabelShiftX) and its top: above
        // 0 by gitBranchLabelOffsetY in TB, below maxPos by as much in BT (layout/labels.ts labelSpan, lanesOf).
        float SideBoxLeft(float nameWidth) {
            return (-nameWidth / 2) - 10 - paint.BranchLabelShiftX;
        }

        float SideBoxTop(float height) {
            return reverse ? maxPos + paint.BranchLabelOffsetY : -paint.BranchLabelOffsetY;
        }

        // TB/BT: the id's box, commitLabel.pad 2 round the text that ends 16 left of the bullet and 5 more for the box, its top
        // 12 above the centre; turned with the id (layout/labels.ts commitLabel). The first four corners.
        void SideIdBox(Vector2 center, PixelText id, Span<Vector2> corners) {
            float x = center.X - (id.Size.X + 21), y = center.Y - 12, width = id.Size.X + 4, height = id.Size.Y + 4;
            corners[0] = Turn(new(x, y), center, idAngle);
            corners[1] = Turn(new(x + width, y), center, idAngle);
            corners[2] = Turn(new(x + width, y + height), center, idAngle);
            corners[3] = Turn(new(x, y + height), center, idAngle);
        }

        // LR (layout/labels.ts commitLabel): an id's box is commitLabel.pad 2 round the text, its top 13.5 below the commit; turned,
        // it goes -45 degrees about the commit's raw position (10 before it) and moves by v12's shift, which grows with the width
        // (metrics.ts commitLabel shiftX, shiftY).
        Vector2 FlatId(Vector2 center, float width, Vector2 point) {
            return !rotate ? point
            : Turn(point, center - new Vector2(10, 0), -45) + new Vector2(-7.5f - ((width + 10) / 25 * 9.5f), 10 + (width / 25 * 8.5f));
        }

        // LR: the four corners of an id's box, as drawn.
        void FlatIdBox(Vector2 center, PixelText id, Span<Vector2> corners) {
            float x = center.X - (id.Size.X / 2) - 2, y = center.Y + IdBoxTop + lift, width = id.Size.X + 4, height = id.Size.Y + 4;
            corners[0] = FlatId(center, id.Size.X, new(x, y));
            corners[1] = FlatId(center, id.Size.X, new(x + width, y));
            corners[2] = FlatId(center, id.Size.X, new(x + width, y + height));
            corners[3] = FlatId(center, id.Size.X, new(x, y + height));
        }

        // LR (layout/labels.ts tagsOf): a tag's six points, its middle 19.2 above the commit and each before the last 20 further
        // up; the body as wide as the commit's widest tag and 4 more each side, the tail 8 before it.
        void FlatFlag(Vector2 center, int tag, int count, float textWidth, Span<Vector2> points) {
            float middle = center.Y - 19.2f - lift - ((count - 1 - tag) * 20), half = (tagFont.LineHeight / 2) + TagPadY;
            float tail = center.X - (textWidth / 2) - 12, left = center.X - (textWidth / 2) - 4, right = center.X + (textWidth / 2) + 4;
            points[0] = new(tail, middle + 2);
            points[1] = new(tail, middle - 2);
            points[2] = new(left, middle - half);
            points[3] = new(right, middle - half);
            points[4] = new(right, middle + half);
            points[5] = new(left, middle + half);
        }

        // TB/BT: a commit's tags are as wide as its widest; the flag's body starts 10 right of the bullet (layout/labels.ts tagsOf).
        float SideFlagWidth(List<string> names) {
            float most = 0;
            foreach (string tag in names)
                most = MathF.Max(most, tagFont.Measure(tag));
            return most;
        }

        // TB/BT: a tag's six points, the last tag at the commit's raw position (10 above its bullet), each before it 20 further
        // along; turned 45 degrees about that position and shifted (12, 12).
        void SideFlag(Vector2 center, int tag, int count, float textWidth, Span<Vector2> points) {
            float raw = center.Y - 10, middle = raw + ((count - 1 - tag) * 20), half = (tagFont.LineHeight / 2) + TagPadY;
            float body = center.X + 10, end = body + textWidth + 4;
            Vector2 about = new(center.X, raw), shift = new(12);
            points[0] = Turn(new(center.X, middle + 2), about, 45) + shift;
            points[1] = Turn(new(center.X, middle - 2), about, 45) + shift;
            points[2] = Turn(new(body, middle - half), about, 45) + shift;
            points[3] = Turn(new(end, middle - half), about, 45) + shift;
            points[4] = Turn(new(end, middle + half), about, 45) + shift;
            points[5] = Turn(new(body, middle + half), about, 45) + shift;
        }

        // TB/BT: the corners of a tag's text, 5 right of the bullet, turned with its flag and shifted (14, 14).
        void SideFlagText(Vector2 center, int tag, int count, float textWidth, Span<Vector2> corners) {
            float raw = center.Y - 10, middle = raw + ((count - 1 - tag) * 20), half = tagFont.LineHeight / 2, x = center.X + 5;
            Vector2 about = new(center.X, raw), shift = new(14);
            corners[0] = Turn(new(x, middle - half), about, 45) + shift;
            corners[1] = Turn(new(x + textWidth, middle - half), about, 45) + shift;
            corners[2] = Turn(new(x + textWidth, middle + half), about, 45) + shift;
            corners[3] = Turn(new(x, middle + half), about, 45) + shift;
        }

        // Mermaid 13 draws no shadow behind a tag. Without the node colours the tag reads the tag label colours (v12's
        // primaryColor and primaryBorderColor where they are unset); with them it is the node fill behind the first branch's ink.
        (int Fill, int Border, int Text) TagInks() {
            return (
            (nodeColors ? theme.NodeFill : paint.TagLabelBackground ?? theme.GitTagLabelBackground ?? primary).Rgb,
            (nodeColors ? mainInk : paint.TagLabelBorder ?? (!indigo ? theme.PrimaryBorder ?? theme.NodeStroke : dark ? 0xcccccc : 0x171717)).Rgb,
            (paint.TagLabelColor ?? theme.GitTagLabel ?? theme.NodeText).Rgb);
        }


        // Whether a link goes round a commit in its way (layout/arrows.ts reroute): one made between its two on the further
        // lane of them, along which it would run.
        bool Rerouted(int child, int parent) {
            return spacing.HasBetween(Math.Max(laneOf[parent], laneOf[child]), parent, child);
        }

        // Branching off turns at the parent, merging at the child; a link with a commit in its way leaves both lanes for a free
        // track between them, with smaller corners (layout/arrows.ts arrowsOf).
        void Link(int child, int parent, bool branching) {
            if (parent < 0 || parent == child)
                return;
            int from = laneOf[parent], to = laneOf[child], color = branching ? to : from;
            Vector2 a = At(parent, from, true), b = At(child, to, true);
            bool rerouted = from != to && Rerouted(child, parent);
            List<Vector2> route;
            if (rerouted) {
                float track = tracks.Take(MathF.Min(lanePos[from], lanePos[to]), MathF.Max(lanePos[from], lanePos[to]));
                route = vertical ? [a, new(origin.X + track, a.Y), new(origin.X + track, b.Y), b] : [a, new(a.X, origin.Y + track), new(b.X, origin.Y + track), b];
                color = from < to ? color : from;
            }
            else {
                route = from == to ? [a, b] : [a, branching ? At(parent, to, true) : At(child, from, true), b];
            }

            chart.Scene.Line(chart.Scene.Part(ScenePartKind.Edge, string.Empty, string.Empty, parent, child, true, commits[child].Span), [.. route]);
            PixelRouter.Draw(chart.Scene, route, EdgeMarker.None, EdgeMarker.None, BranchColor(color), Stroke(paint.ArrowWidth), false, cornerRadius: rerouted ? 10 : 20);
        }

        // A place in the drawing's frame as (along the lanes, across them), and a tag's flag in the direction's own way.
        Vector2 AlongLanes(Vector2 point) {
            return vertical ? new(point.Y, point.X) : point;
        }

        void Flag(Vector2 center, int tag, int count, float textWidth, Span<Vector2> points) {
            if (vertical)
                SideFlag(center, tag, count, textWidth, points);
            else
                FlatFlag(center, tag, count, textWidth, points);
        }

        // Whether a lane is drawn in the node colours (render/paint.ts plain): with a border palette only the first; else every
        // lane without the git palettes (gitPaletteColors false), and slot 0's, every eighth, with the node colours on. The colours
        // go by the lane, so `order:` moves them (render/render.ts slots).
        bool Plain(int lane) {
            return bordered ? lane == 0 : !paint.PaletteColors || (nodeColors && lane % 8 == 0);
        }

        // A plain branch takes the first branch's ink: the line ink (gitInk) on Mermaid 13's default and dark themes, else the
        // node border. The others take their palette slot: with a border palette slot 0 is the first branch's and the rest go
        // round slots 1 to 7, else the git palette goes round by the lane (render/paint.ts slot).
        int BranchColor(int lane) {
            return Plain(lane) ? mainInk : chart.GitColor(lane, bordered);
        }

        // A branch label box's fill and outline (render/paint.ts laneOf): the node fill behind the first branch's ink on a plain
        // branch; in a border palette slot the slot colour, or its label tint with the node colours; in a git palette slot the
        // node fill behind the first branch's ink with the node colours, else the slot colour with no outline. With the node
        // colours the outline is the first branch's ink (render/paint.ts boxOutline: theme.outline of gitInk, else nodeBorder), its
        // gradient where the theme draws one.
        (int Fill, int? Stroke) LabelBox(int branch, int color) {
            if (Plain(branch))
                return (theme.NodeFill.Rgb, nodeColors ? theme.OutlineInk(mainInk) : mainInk);
            if (bordered) {
                return (!nodeColors ? color : indigo ? IndigoLabelFill(theme, paint, branch, color)
                    : paint.BranchLabelFill(((branch - 1) % GitPaint.BranchLabelSlots) + 1) ?? (dark ? theme.NodeFill.Rgb : color), color);
            }

            return nodeColors ? (theme.NodeFill.Rgb, theme.OutlineInk(mainInk)) : (color, null);
        }

        // Commit labels: the text ink with the node colours; without them commitLabelColor over commitLabelBackground at half
        // opacity (v12's secondary colour and its inverse).
        int CommitLabelInk() {
            return nodeColors ? textInk
            : paint.CommitLabelColor ?? theme.GitCommitLabel?.Ink ?? ThemeVariables.Invert((!indigo ? theme.ClusterFill : dark ? ThemeVariables.Adjust(0x1f2020, 0, 0, 16) : secondary).Rgb);
        }

        int CommitLabelFill() {
            return (paint.CommitLabelBackground ?? theme.GitCommitLabel?.Fill ?? (indigo ? secondary : theme.ClusterFill)).Rgb;
        }
    }
}
