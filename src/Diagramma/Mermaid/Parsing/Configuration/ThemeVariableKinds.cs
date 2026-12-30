using System.Buffers;
using Diagramma.Layout;

namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>
/// What each theme variable of Mermaid 13 holds, and its one rule for a document's value (core/src/theme/theme.ts <c>checkValue</c>, over
/// core/src/theme/vocabulary.ts and each type's own theme/vocabulary.ts): a value of the wrong kind is dropped with
/// <see cref="DiagnosticCode.ThemeVariableDropped"/>, so that the theme's own stays, whatever type reads it.
/// </summary>
internal static class ThemeVariableKinds {
    // Each name between two spaces, a number at its end as '#'. Colours stand as they are; another kind's letter stands before its names:
    // l a length, p a padding, w a font weight, f a font family, s a shadow, b true or false, o an opacity.
    private const string Shared = " actorBkg actorBorder arrowheadColor background badgeBkg badgeTextColor border# calloutBkg calloutBorder calloutTextColor canvasBkg canvasItemBkg "
        + "canvasItemBkg# canvasLineColor canvasNodeBkg canvasTextColor clusterBkg clusterBorder defaultLinkColor edgeLabelBackground embedBkg errorBkgColor "
        + "errorTextColor frameBorder gradientStart gradientStop guideLineColor headingTextColor lineColor lineTextColor linkInkColor linkLabelBkg mainBkg "
        + "mutedBkg mutedBorder nestedBkg nodeBorder nodeTextColor noteBkgColor noteBorderColor noteTextColor primaryBorderColor primaryColor primaryTextColor "
        + "rowAltBkg rowBkg scaleLabelColor secondaryBorderColor secondaryColor secondaryTextColor seriesTextColor softBorder tertiaryBorderColor tertiaryColor "
        + "tertiaryTextColor textColor titleColor f:fontFamily l:arrowheadGap l:arrowheadLength l:arrowheadWidth l:circleArrowheadGap l:circleArrowheadSize "
        + "l:circleMinDiameter l:clusterStrokeWidth l:crossArrowheadGap l:crossArrowheadSize l:crossArrowheadStrokeWidth l:diamondRadius l:doubleCircleGap "
        + "l:fontSize l:hexagonSlant l:radius l:spacing# l:strokeWidth w:fontWeight p:circlePadding p:cylinderPaddingX p:cylinderPaddingY p:doubleCirclePadding "
        + "p:hexagonPaddingX p:hexagonPaddingY p:leanPaddingX p:leanPaddingY p:nodePaddingX p:nodePaddingY p:oddPaddingX p:oddPaddingY p:stadiumPaddingX "
        + "p:stadiumPaddingY p:subroutinePaddingX p:subroutinePaddingY s:dropShadow b:useGradient ";

    /// <summary>The names of every type, without their kinds and with '#' for a number at the end.</summary>
    internal static HashSet<string> Names() {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? section in (string?[])[null, "agentflow", "architecture", "block", "c4", "class", "cynefin", "er", "eventmodeling", "flowchart", "gantt", "gitGraph", "journey", "json",
            "mindmap", "pie", "quadrantChart", "radar", "railroad", "requirement", "sequence", "state", "timeline", "treemap", "treeView", "usecase", "venn", "wardley-beta", "xyChart", "zenuml"]) {
            foreach (string name in (section is null ? Shared : Own(section)).Split(' ', StringSplitOptions.RemoveEmptyEntries))
                names.Add(name[(name.IndexOf(':') + 1)..]);
        }
        return names;
    }

    private static string Own(string? section) => section switch {
        "agentflow" => " agentflowEdgeLabelBackground agentflowEdgeLabelColor flowContainerStroke ",
        "architecture" => " archEdgeArrowColor archEdgeColor archGroupBorderColor l:archEdgeWidth l:archGroupBorderWidth ",
        "block" => " b:blockCompositeClusterPaint blockEdgeLabelBackground blockEdgeLabelColor ",
        "c4" => " c4BoundaryColor c4ComponentBgColor c4ComponentBorder c4ComponentBorderColor c4ComponentColor c4ContainerBgColor c4ContainerBorder "
            + "c4ContainerBorderColor c4ContainerColor c4EdgeLabelBackground c4EdgeLabelColor c4ElementAltTextColor c4ElementTextColor c4ExternalBorder "
            + "c4ExternalColor c4ExternalComponentBgColor c4ExternalComponentBorderColor c4ExternalContainerBgColor c4ExternalContainerBorderColor "
            + "c4ExternalPersonBgColor c4ExternalPersonBorderColor c4ExternalSystemBgColor c4ExternalSystemBorderColor c4InfrastructureNodeBorder "
            + "c4InfrastructureNodeColor c4PersonBgColor c4PersonBorder c4PersonBorderColor c4PersonColor c4RelationColor c4SoftwareSystemBorder "
            + "c4SoftwareSystemColor c4SystemBgColor c4SystemBorderColor c4TitleColor ",
        "class" => " classEdgeLabelBackground classEdgeLabelColor classText l:classFilledMarkerStrokeWidth l:classMarkerStrokeWidth l:classTerminalFontSize "
            + "l:compositionMarkerGap l:dependencyMarkerGap l:extensionMarkerGap l:extensionMarkerLength ",
        "cynefin" => " cynefinArrowColor cynefinBoundaryColor cynefinChaoticBg cynefinClearBg cynefinCliffColor cynefinComplexBg cynefinComplicatedBg cynefinConfusionBg "
            + "cynefinLabelColor cynefinTextColor l:cynefinArrowWidth l:cynefinBoundaryWidth l:cynefinCliffWidth l:cynefinDomainFontSize l:cynefinItemFontSize ",
        "er" => " erEdgeLabelBackground erEdgeLabelColor erMarkerFill erRowEvenTextColor erRowOddTextColor rowEven rowOdd l:erZeroOrMoreCircleOffset ",
        "eventmodeling" => " emArrowhead emCommandFill emCommandStroke emEventFill emEventStroke emProcessorFill emProcessorStroke emReadModelFill emReadModelStroke "
            + "emRelationStroke emSwimlaneBackgroundOdd emSwimlaneBackgroundStroke emSwimlaneLabelColor emTextColor emUiFill emUiStroke l:emBoxRadius "
            + "l:emBoxStrokeWidth l:emRelationStrokeWidth l:emSwimlaneLabelFontSize l:emSwimlaneLabelLetterSpacing l:emSwimlaneRadius w:emNameFontWeight "
            + "w:emSwimlaneLabelFontWeight ",
        "flowchart" => " flowchartEdgeLabelBackground flowchartEdgeLabelColor flowchartEmbedFrameBkg flowchartSymbolColor ",
        "gantt" => " activeTaskBkgColor activeTaskBorderColor altSectionBkgColor critBkgColor critBorderColor critTextColor doneTaskBkgColor doneTaskBorderColor "
            + "excludeBkgColor gridColor sectionBkgColor sectionBkgColor# taskBkgColor taskBorderColor taskTextColor taskTextDarkColor taskTextOutsideColor "
            + "todayLineColor vertLineColor ",
        "gitGraph" => " commitLabelBackground commitLabelColor commitLineColor gitBranchLabelBkg# gitCherryPickInk gitInk gitTextInk tagBorder tagLabelBackground "
            + "tagLabelBorder tagLabelColor l:commitLabelFontSize l:gitArrowWidth l:gitBranchLabelOffsetY l:gitBranchLabelPaddingX l:gitBranchLabelPaddingY "
            + "l:gitBranchLabelRadius l:gitBranchLabelShiftX l:gitCherryPickDotRadius l:gitCommitRadius l:gitHighlightInnerSize l:gitLaneShift l:gitMergeRadius "
            + "l:gitReverseCrossSize l:tagLabelFontSize b:gitNodeColors b:gitPaletteColors ",
        "journey" => " actor# faceColor fillType# ",
        "json" => " jsonBooleanColor jsonBorder# jsonBoxBkg jsonCollapsedColor jsonEdgeColor jsonHeaderBkg# jsonHeaderTextColor jsonKeyColor jsonNullColor "
            + "jsonNumberColor jsonRowSeparator jsonStringColor jsonSummaryColor jsonSwatchBorder ",
        "mindmap" => " b:mindmapBorderEdges b:mindmapOutlinedNodes b:mindmapRoundedNodes b:mindmapTintedNodes l:mindmapRootStrokeWidth w:mindmapRootFontWeight "
            + "mindmapSectionBorder# mindmapSectionFill# ",
        "pie" => " pie# pieEmptyStrokeColor pieLegendTextColor pieOuterStrokeColor pieSectionTextColor pieStroke# pieStrokeColor pieTitleTextColor "
            + "l:pieLegendStrokeWidth l:pieLegendTextSize l:pieOuterStrokeWidth l:pieSectionTextSize l:pieStrokeWidth l:pieTitleTextSize o:pieOpacity ",
        "quadrantChart" => " quadrant1Fill quadrant1TextFill quadrant2Fill quadrant2TextFill quadrant3Fill quadrant3TextFill quadrant4Fill quadrant4TextFill "
            + "quadrantExternalBorderStrokeFill quadrantInternalBorderStrokeFill quadrantPointFill quadrantPointTextFill quadrantTitleFill quadrantXAxisTextFill "
            + "quadrantYAxisTextFill ",
        "radar" => " radarAxisColor radarGraticuleColor l:radarAxisLabelFontSize l:radarAxisStrokeWidth l:radarCurveStrokeWidth l:radarGraticuleStrokeWidth "
            + "l:radarLegendBoxSize l:radarLegendFontSize o:radarCurveOpacity o:radarGraticuleOpacity ",
        "railroad" => " railroadLineColor railroadMarkerFill railroadNonTerminalFill railroadNonTerminalStroke railroadNonTerminalTextColor railroadRuleNameColor "
            + "railroadSpecialFill railroadSpecialStroke railroadTerminalFill railroadTerminalStroke railroadTerminalTextColor ",
        "requirement" => " relationColor relationLabelBackground relationLabelColor requirementBackground requirementBorderColor requirementEdgeLabelBackground "
            + "requirementEdgeLabelColor requirementTextColor l:relationArrowScale l:relationStrokeWidth l:requirementBorderSize ",
        "sequence" => " activationBkgColor activationBorderColor actorLineColor actorTextColor labelBoxBkgColor labelBoxBorderColor labelTextColor loopTextColor rectBkgColor "
            + "sequenceNumberColor signalColor signalTextColor l:actorFooterPadding l:actorGlyphBand l:actorRadius l:labelBoxExtraHeight l:messageEndGap ",
        "state" => " altBackground compositeBackground compositeTitleBackground compositeTitleColor stateBkg stateEdgeLabelBackground stateEdgeLabelColor "
            + "stateEmbedFrameBkg stateLabelColor transitionColor transitionLabelColor b:stateCompositePalette l:stateChoiceRadius ",
        "timeline" => " l:timelineEventLabelShift l:timelineRadius p:timelineLabelOffset b:timelineScaleColors b:timelineTintedBoxes timelineSlotBorder# timelineSlotFill# ",
        "treemap" => " cScaleLeafLabel# cScalePeer# treemapLeafFill# treemapLeafLabelColor treemapSectionFill# treemapSectionLabelColor treemapTitleColor "
            + "l:treemapLeafStrokeWidth l:treemapSectionStrokeWidth l:treemapTitleFontSize b:treemapTinted o:treemapLeafFillOpacity o:treemapSectionFillOpacity "
            + "o:treemapSectionStrokeOpacity ",
        "treeView" => " l:treeViewLabelFontSize treeViewDescriptionColor treeViewDirLabelColor treeViewHighlightBg treeViewHighlightStroke treeViewIconColor "
            + "treeViewLabelColor treeViewLineColor ",
        "usecase" => " usecaseActorBkg usecaseActorBorder usecaseBkg usecaseBorder usecaseBoundaryBkg usecaseBoundaryBorder usecaseEdgeLabelBackground usecaseEdgeLabelColor "
            + "usecaseExtendLine usecaseIncludeLine ",
        "venn" => " venn# vennSetTextColor vennTitleTextColor ",
        "wardley-beta" => " wardleyAnnotationFill wardleyAnnotationStroke wardleyAnnotationTextColor wardleyAxisColor wardleyAxisTextColor wardleyBackgroundColor "
            + "wardleyComponentFill wardleyComponentLabelColor wardleyComponentStroke wardleyEvolutionColor wardleyEvolutionStroke wardleyGridColor wardleyLinkStroke ",
        "xyChart" => " c:xyChartPlotColorPalette xyChartBackgroundColor xyChartBarStrokeColor xyChartDataLabelColor xyChartDataLabelOutsideColor xyChartLegendTextColor xyChartTitleColor "
            + "xyChartXAxisLabelColor xyChartXAxisLineColor xyChartXAxisTickColor xyChartXAxisTitleColor xyChartYAxisLabelColor xyChartYAxisLineColor "
            + "xyChartYAxisTickColor xyChartYAxisTitleColor l:xyChartBarStrokeWidth l:xyChartLineWidth ",
        "zenuml" => " zenumlActivationBkg zenumlActivationBorder zenumlActorBkg zenumlActorBorder zenumlActorTextColor zenumlCommentColor zenumlDividerBkg "
            + "zenumlDividerBorder zenumlDividerTextColor zenumlFragmentBkg zenumlFragmentBorder zenumlFragmentTextColor zenumlFrameBkg zenumlFrameBorder "
            + "zenumlLifelineColor zenumlMessageColor zenumlMessageTextColor zenumlSequenceColor zenumlStarterColor l:zenumlActorRadius l:zenumlActorStrokeWidth "
            + "l:zenumlGlyphBand f:zenumlFontFamily ",
        _ => "",
    };

    /// <summary>Whether Mermaid 13 drops <paramref name="value"/> for a variable the diagram knows; <paramref name="silent"/> for an empty one, which it does without a word.</summary>
    internal static bool IsDropped(DiagramProfile profile, ReadOnlySpan<char> name, ReadOnlySpan<char> value, out bool silent) {
        silent = false;
        if (name.Length > 64 || name.ContainsAny(' ', '.', ':'))
            return false;
        Span<char> word = stackalloc char[68];
        int digits = name.TrimEnd("0123456789").Length;
        // The word as the lists hold it, with room before it for a kind's letter.
        name[..digits].CopyTo(word[1..]);
        int length = digits + 1;
        if (digits < name.Length)
            word[length++] = '#';
        word[length++] = ' ';
        word = word[..length];
        char kind = Find(Shared, word);
        if (kind == default)
            kind = Find(Own(profile.ThemeSection ?? profile.InitSection), word);
        if (kind == default && profile.ThemeChainSection is { } chain)
            kind = Find(Own(chain), word);
        if (kind == default)
            return false;
        value = value.Trim();
        silent = value.IsEmpty || kind == 'c' && value is "[]";
        // An embedded state's frame takes the state's own fill for it.
        bool inherits = name is "stateEmbedFrameBkg" && value.Equals("currentColor", StringComparison.OrdinalIgnoreCase);
        return silent || !inherits && !IsTaken(kind, value);
    }

    /// <summary>The kind a list has the word under, a blank for a colour; the default when it has no such word.</summary>
    private static char Find(ReadOnlySpan<char> list, Span<char> word) {
        foreach (char before in " :") {
            word[0] = before;
            int at = list.IndexOf(word);
            if (at >= 0)
                return before == ' ' ? ' ' : list[at - 1];
        }
        return default;
    }

    /// <summary>Whether <paramref name="name"/> is a length or a padding every theme has: <c>circlePadding</c>, <c>spacing1</c>.</summary>
    internal static bool IsSharedSize(ReadOnlySpan<char> name) => name.Length is > 0 and < 48
        && (name.Contains("Padding", StringComparison.Ordinal) || name.StartsWith("spacing", StringComparison.Ordinal))
        && !name.StartsWith("em", StringComparison.Ordinal) && !name.StartsWith("treeView", StringComparison.Ordinal);

    private static bool IsTaken(char kind, ReadOnlySpan<char> value) => kind switch {
        ' ' => ThemeVariables.TryColorComponents(value, out _, out _) || CssColor.TryRead(value, out _),
        'c' => ThemeVariables.TryColors(value, 0, out _),
        'l' => IsSize(value),
        'p' => IsSize(value) || IsPadding(value),
        'w' => value.Equals("normal", StringComparison.OrdinalIgnoreCase) || value.Equals("bold", StringComparison.OrdinalIgnoreCase)
            || value is [>= '1' and <= '9', '0', '0'],
        'f' => IsFamily(value),
        's' => value.Equals("none", StringComparison.OrdinalIgnoreCase) || value.StartsWith("drop-shadow(", StringComparison.OrdinalIgnoreCase) && value[^1] == ')',
        'b' => value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("false", StringComparison.OrdinalIgnoreCase),
        'o' => value[^1] == '%' ? IsUnder(value[..^1], 3, 100) : IsUnder(value, 6, 1),
        _ => true,
    };

    /// <summary>A family list of names in CSS (core/src/svg/style.ts <c>RE_FAMILY</c>). A number alone is no text there, so no family.</summary>
    internal static bool IsFamily(ReadOnlySpan<char> value) {
        if (value.Length > 200 || !value.ContainsAnyExcept(s_number))
            return false;
        foreach (char character in value)
            if (!char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character) && !char.IsSurrogate(character) && character is not (',' or '\'' or '"' or '_' or '.' or '-'))
                return false;
        return true;
    }

    private static readonly SearchValues<char> s_number = SearchValues.Create("0123456789."), s_digits = SearchValues.Create("0123456789");

    private static bool IsSize(ReadOnlySpan<char> value) => IsNumber(value.EndsWith("px") ? value[..^2] : value, 6);

    private static bool IsPadding(ReadOnlySpan<char> value) {
        if (!value.EndsWith("padding"))
            return false;
        value = value[..^7].TrimEnd();
        return value.IsEmpty || value[^1] == '*' && IsNumber(value[..^1].TrimEnd(), 6);
    }

    private static bool IsUnder(ReadOnlySpan<char> value, int digits, double most) =>
        IsNumber(value, digits) && double.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) <= most;

    /// <summary>Digits, and after a point up to six more: no sign, no exponent.</summary>
    private static bool IsNumber(ReadOnlySpan<char> value, int digits) {
        int point = value.IndexOf('.');
        ReadOnlySpan<char> whole = point < 0 ? value : value[..point], part = point < 0 ? "0" : value[(point + 1)..];
        return whole.Length > 0 && whole.Length <= digits && part.Length is > 0 and <= 6 && !whole.ContainsAnyExcept(s_digits) && !part.ContainsAnyExcept(s_digits);
    }

}
