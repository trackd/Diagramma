using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using static Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers;
using static Diagramma.Mermaid.Parsing.Configuration.ThemeReader;
using Setting = Diagramma.Mermaid.Parsing.Configuration.ConfigurationNumbers.Setting;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>Git graph settings and paint.</summary>
internal static class GitConfiguration {
    /// <summary>Mermaid 13's default <c>gitGraph.diagramPadding</c> (diagram-gitgraph layout/metrics.ts).</summary>
    internal const float DefaultDiagramPadding = 8;

    /// <summary><c>gitGraph.mainBranchName</c>: the name of the branch a git graph starts on, <c>main</c> when it is not set.</summary>
    internal static string GitMainBranchName(MermaidDocument document) =>
        Read(document).GitMainBranchName is { } setting && !(setting.Value is "null" && !setting.IsString) ? setting.Value : "main";

    /// <summary>The <c>gitGraph</c> switches Mermaid 13 reads as <c>!== false</c> (labels) or <c>=== true</c> (parallel commits).</summary>
    /// <remarks>
    /// <see cref="TitleShift"/> is <c>gitGraph.titleTopMargin</c> less its default 25 and <see cref="PaddingShift"/>
    /// <c>gitGraph.diagramPadding</c> less its default 8 (diagram-gitgraph layout/env.ts, metrics.ts): 0 when unset.
    /// </remarks>
    internal readonly record struct GitSettings(bool ShowBranches, bool ShowCommitLabel, bool ParallelCommits, bool RotateCommitLabel = true, float MainBranchOrder = 0,
        float TitleShift = 0, float PaddingShift = 0) {
        internal static GitSettings Defaults => new(true, true, false);
    }

    /// <summary>
    /// <c>gitGraph.showBranches</c>, <c>showCommitLabel</c>, <c>parallelCommits</c>, <c>rotateCommitLabel</c> and
    /// <c>mainBranchOrder</c>; an unreadable value warns and keeps the default.
    /// </summary>
    internal static GitSettings GitOptions(MermaidDocument document) {
        if (!HasConfiguration(document))
            return GitSettings.Defaults;
        if (document.Filled<GitSettings>() is not { } cache) {
            using var caching = document.CacheConfiguration();
            cache = document.Table<GitSettings>();
            if (!cache.Filled) {
                cache.Items.Clear();
                Span<Setting> values = stackalloc Setting[(int)Key.Count];
                values.Clear();
                ReadNumbers(document, values);
                cache.Items.Add(new(ThemeReader.Boolean(document, values[(int)Key.GitShowBranches]) ?? true,
                    ThemeReader.Boolean(document, values[(int)Key.GitShowCommitLabel]) ?? true,
                    ThemeReader.Boolean(document, values[(int)Key.GitParallelCommits]) ?? false,
                    ThemeReader.Boolean(document, values[(int)Key.GitRotateCommitLabel]) ?? true,
                    values[(int)Key.GitMainBranchOrder].Kind == Kind.Number ? values[(int)Key.GitMainBranchOrder].Value : 0,
                    Length(document, values, Key.GitTitleTopMargin) is { } titleMargin ? titleMargin - DefaultTitleTopMargin : 0,
                    Length(document, values, Key.GitDiagramPadding) is { } padding ? padding - DefaultDiagramPadding : 0));
                cache.Filled = true;
            }
        }
        return cache.Items[0];
    }

    /// <summary>
    /// A Mermaid 13 git graph's geometry tokens and label colours: its theme family's token set (<see cref="ThemeTokens.Family"/>;
    /// classic without a theme), then the author's variables over it.
    /// An unreadable value warns and leaves its entry to the family.
    /// </summary>
    internal static GitPaint GitPaint(MermaidDocument document, in LayoutSettings options) {
        DiagramTheme? theme = options.Theme;
        Found? found = options.ReadsSourceTheme && HasConfiguration(document) ? Read(document) : null;
        var paint = Git.GitPaint.For(theme?.Tokens.Family ?? ThemeFamily.Classic);
        // Mermaid 13's default and dark themes and the redux-color ones have a border palette (borderColorArray).
        paint.BorderPalette = theme?.ReduxColorSlots == true;
        if (found is null)
            return paint;
        int background = theme?.Background ?? 0xffffff;
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        foreach ((string key, string value) in variables) {
            bool read = key switch {
                "commitLabelFontSize" => Size(value, ref paint.CommitLabelFontSize),
                "tagLabelFontSize" => Size(value, ref paint.TagLabelFontSize),
                "gitCommitRadius" => Size(value, ref paint.CommitRadius),
                "gitLaneShift" => Size(value, ref paint.LaneShift),
                "gitBranchLabelPaddingX" => Size(value, ref paint.BranchLabelPaddingX),
                "gitBranchLabelPaddingY" => Size(value, ref paint.BranchLabelPaddingY),
                "gitBranchLabelRadius" => Size(value, ref paint.BranchLabelRadius),
                "gitBranchLabelShiftX" => Size(value, ref paint.BranchLabelShiftX),
                "gitBranchLabelOffsetY" => Size(value, ref paint.BranchLabelOffsetY),
                "gitArrowWidth" => Size(value, ref paint.ArrowWidth),
                "gitHighlightInnerSize" => Size(value, ref paint.HighlightInnerSize),
                "gitMergeRadius" => Size(value, ref paint.MergeRadius),
                "gitReverseCrossSize" => Size(value, ref paint.ReverseCrossSize),
                "gitCherryPickDotRadius" => Size(value, ref paint.CherryPickDotRadius),
                "gitNodeColors" => Flag(value, ref paint.NodeColors),
                "gitPaletteColors" => Flag(value, ref paint.PaletteColors),
                "commitLabelColor" => VariableColor(value, background, ref paint.CommitLabelColor),
                "commitLabelBackground" => VariableColor(value, background, ref paint.CommitLabelBackground),
                "tagLabelColor" => VariableColor(value, background, ref paint.TagLabelColor),
                "tagLabelBackground" => VariableColor(value, background, ref paint.TagLabelBackground),
                "tagLabelBorder" => VariableColor(value, background, ref paint.TagLabelBorder),
                // An author's tagBorder fills tagLabelBorder unless the author sets that too.
                "tagBorder" => variables.ContainsKey("tagLabelBorder") || VariableColor(value, background, ref paint.TagLabelBorder),
                "commitLineColor" => VariableColor(value, background, ref paint.CommitLineColor),
                "gitInk" => VariableColor(value, background, ref paint.Ink),
                "gitTextInk" => VariableColor(value, background, ref paint.TextInk),
                // Shared theme variables: the theme reader warns about an unreadable one.
                "primaryColor" => Quiet(value, background, ref paint.PrimaryColor),
                "git0" => paint.AuthoredGit0 = true,
                "secondaryColor" => Quiet(value, background, ref paint.SecondaryColor),
                _ => BranchLabel(key, value, background, ref paint),
            };
            if (!read)
                VariableWarning(document, found, key);
        }
        return paint;

        static bool Size(string value, ref float size) {
            float? read = null;
            if (!VariableSize(value, ref read))
                return false;
            size = read!.Value;
            return true;
        }

        static bool Quiet(string value, int background, ref int? color) {
            if (ThemeVariables.TryColor(value, background, out int read))
                color = read;
            return true;
        }

        static bool Flag(string value, ref bool flag) {
            if (value is not ("true" or "false"))
                return false;
            flag = value is "true";
            return true;
        }

        static bool BranchLabel(string key, string value, int background, ref GitPaint paint) {
            if (!key.StartsWith("gitBranchLabelBkg", StringComparison.Ordinal))
                return true;
            ReadOnlySpan<char> digits = key.AsSpan("gitBranchLabelBkg".Length);
            int? color = null;
            // gitBranchLabelBkg1 to gitBranchLabelBkg7 are Mermaid 13's variables (theme/table.ts); any other suffix is not one.
            if (digits is not [>= '1' and <= '7'])
                return true;
            int slot = digits[0] - '0';
            if (!VariableColor(value, background, ref color))
                return false;
            paint.BranchLabelBackground[slot - 1] = color!.Value;
            paint.BranchLabelBackgroundSet |= (ushort)(1 << (slot - 1));
            return true;
        }
    }
}
