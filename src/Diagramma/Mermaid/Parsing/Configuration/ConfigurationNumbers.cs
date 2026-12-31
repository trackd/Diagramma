namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Fixed diagram options use typed stack storage, not copied scalar strings or dictionaries.</summary>
internal static partial class ConfigurationNumbers {
    /// <summary>The deepest JSON nesting the json diagram reads; a larger <c>maxDepth</c> setting means fully open.</summary>
    internal const int JsonMaxDepth = 256;

    internal enum Key : ushort {
        None, JourneyWidth, JourneyHeight, TaskMargin, MarginX, MarginY, LeftMargin, MaxLabelWidth, BoxTextMargin, JourneyTitleFontSize, JourneyTitleColor, JourneyTaskFontSize, JourneyTaskFontFamily, JourneyTitleFontFamily,
        JourneyActorColours, JourneySectionColours,
        ChartWidth, ChartHeight, TitleFontSize, TitlePadding, QuadrantPadding, XAxisPadding, YAxisPadding,
        XAxisFontSize, YAxisFontSize, QuadrantFontSize, QuadrantTopPadding, PointTextPadding, PointFontSize,
        PointRadius, InternalBorderWidth, ExternalBorderWidth, XAxisPosition, YAxisPosition, C4ShapesPerRow, C4BoundariesPerRow,
        C4MarginX, C4MarginY, C4ShapeMargin, C4Width, C4ShapePadding,
        C4PersonFontSize, C4ExternalPersonFontSize, C4SystemFontSize, C4ExternalSystemFontSize,
        C4SystemDbFontSize, C4ExternalSystemDbFontSize, C4SystemQueueFontSize, C4ExternalSystemQueueFontSize,
        C4ContainerFontSize, C4ExternalContainerFontSize, C4ContainerDbFontSize, C4ExternalContainerDbFontSize,
        C4ContainerQueueFontSize, C4ExternalContainerQueueFontSize, C4ComponentFontSize, C4ExternalComponentFontSize,
        C4ComponentDbFontSize, C4ExternalComponentDbFontSize, C4ComponentQueueFontSize, C4ExternalComponentQueueFontSize,
        C4BoundaryFontSize, C4MessageFontSize,
        C4PersonFontFamily,
        C4ExternalPersonFontFamily,
        C4SystemFontFamily,
        C4ExternalSystemFontFamily,
        C4SystemDbFontFamily,
        C4ExternalSystemDbFontFamily,
        C4SystemQueueFontFamily,
        C4ExternalSystemQueueFontFamily,
        C4ContainerFontFamily,
        C4ExternalContainerFontFamily,
        C4ContainerDbFontFamily,
        C4ExternalContainerDbFontFamily,
        C4ContainerQueueFontFamily,
        C4ExternalContainerQueueFontFamily,
        C4ComponentFontFamily,
        C4ExternalComponentFontFamily,
        C4ComponentDbFontFamily,
        C4ExternalComponentDbFontFamily,
        C4ComponentQueueFontFamily,
        C4ExternalComponentQueueFontFamily,
        C4BoundaryFontFamily,
        C4MessageFontFamily, C4NextLinePadding, C4Wrap, RootWrap,
        C4PersonFontWeight,
        C4ExternalPersonFontWeight,
        C4SystemFontWeight,
        C4ExternalSystemFontWeight,
        C4SystemDbFontWeight,
        C4ExternalSystemDbFontWeight,
        C4SystemQueueFontWeight,
        C4ExternalSystemQueueFontWeight,
        C4ContainerFontWeight,
        C4ExternalContainerFontWeight,
        C4ContainerDbFontWeight,
        C4ExternalContainerDbFontWeight,
        C4ContainerQueueFontWeight,
        C4ExternalContainerQueueFontWeight,
        C4ComponentFontWeight,
        C4ExternalComponentFontWeight,
        C4ComponentDbFontWeight,
        C4ExternalComponentDbFontWeight,
        C4ComponentQueueFontWeight,
        C4ExternalComponentQueueFontWeight,
        C4BoundaryFontWeight,
        C4MessageFontWeight, StateWrappingWidth, StateMinNodeWidth, StateNodeSpacing, StateRankSpacing, JsonMaxValueWidth, JsonCollapseDepth,
        CartesianShowTitle, CartesianShowLegend,
        CartesianXShowTitle, CartesianXShowLabel, CartesianXShowTick, CartesianXShowLine,
        CartesianYShowTitle, CartesianYShowLabel, CartesianYShowTick, CartesianYShowLine,
        CartesianShowDataLabel, CartesianOutsideDataLabel,
        CartesianTitleFontSize, CartesianTitlePadding, CartesianLegendFontSize, CartesianLegendPadding,
        CartesianXLabelFontSize, CartesianXLabelPadding, CartesianXTitleFontSize, CartesianXTitlePadding,
        CartesianYLabelFontSize, CartesianYLabelPadding, CartesianYTitleFontSize, CartesianYTitlePadding,
        CartesianXLabelRotation, CartesianYLabelRotation,
        CartesianXTickLength, CartesianXTickWidth, CartesianXAxisLineWidth,
        CartesianYTickLength, CartesianYTickWidth, CartesianYAxisLineWidth,
        C4BetaPadding, C4BetaPersonWrap, C4BetaShowStereotypes, C4BetaHideStereotypes, C4BetaUseMaxWidth,
        C4BetaMarkdownAlwaysOn, RootMarkdownAlwaysOn, C4MarkdownAlwaysOn, C4UseMaxWidth,
        FlowchartMarkdownAlwaysOn, StateMarkdownAlwaysOn, ClassMarkdownAlwaysOn, JourneyMarkdownAlwaysOn,
        C4PersonBackground, C4ExternalPersonBackground, C4SystemBackground, C4ExternalSystemBackground, C4SystemDbBackground, C4ExternalSystemDbBackground, C4SystemQueueBackground, C4ExternalSystemQueueBackground, C4ContainerBackground, C4ExternalContainerBackground, C4ContainerDbBackground, C4ExternalContainerDbBackground, C4ContainerQueueBackground, C4ExternalContainerQueueBackground, C4ComponentBackground, C4ExternalComponentBackground, C4ComponentDbBackground, C4ExternalComponentDbBackground, C4ComponentQueueBackground, C4ExternalComponentQueueBackground,
        C4PersonBorder, C4ExternalPersonBorder, C4SystemBorder, C4ExternalSystemBorder, C4SystemDbBorder, C4ExternalSystemDbBorder, C4SystemQueueBorder, C4ExternalSystemQueueBorder, C4ContainerBorder, C4ExternalContainerBorder, C4ContainerDbBorder, C4ExternalContainerDbBorder, C4ContainerQueueBorder, C4ExternalContainerQueueBorder, C4ComponentBorder, C4ExternalComponentBorder, C4ComponentDbBorder, C4ExternalComponentDbBorder, C4ComponentQueueBorder, C4ExternalComponentQueueBorder,
        ArchitecturePadding, ArchitectureIconSize, BlockPadding, ClassPadding, ClassDiagramPadding, ClassHideEmpty, ClassHierarchicalNamespaces,
        EntityPadding, EntityMinimumWidth, EntityNodeSpacing, EntityRankSpacing, EntityDiagramPadding,
        MindmapPadding, MindmapMaximumWidth,
        RailroadPadding, RailroadVerticalSeparation, RailroadHorizontalSeparation, RailroadArcRadius, RailroadStrokeWidth, RailroadMarkerRadius,
        RailroadTerminalFill, RailroadTerminalStroke, RailroadTerminalText, RailroadNonTerminalFill, RailroadNonTerminalStroke, RailroadNonTerminalText,
        RailroadLineColor, RailroadMarkerFill, RailroadSpecialFill, RailroadSpecialStroke, RailroadRuleNameColor,
        TreeViewRowIndent, TreeViewPaddingX, TreeViewPaddingY, TreeViewLineThickness, TreeViewShowIcons,
        TreemapPadding, TreemapDiagramPadding, TreemapNodeWidth, TreemapNodeHeight, TreemapShowValues,
        UsecaseMinimumWidth, UsecaseActorFontSize, UsecaseActorFontWeight, UsecaseFontSize, UsecaseFontWeight, UsecaseRankSpacing, UsecaseDiagramPadding,
        WardleyWidth, WardleyHeight, WardleyPadding, WardleyNodeRadius, WardleyLabelOffset, WardleyAxisFontSize, WardleyLabelFontSize, WardleyShowGrid,
        SwimlaneUseMaxWidth, SwimlaneIgnoreCrossLaneEdges, SwimlaneAutomaticLaneOrdering, CartesianPlotReservedSpacePercent, UsecaseColorScheme, TreemapValueFormat, GanttDisplayMode, GanttTopAxis, GanttTickInterval, GanttTickUnit, GanttWeekday,
        GanttBarHeight, GanttBarGap, GanttTopPadding, GanttLeftPadding, GanttRightPadding, GanttGridLineStartPadding, GanttTitleTopMargin, GanttNumberSectionStyles, GanttUseWidth, GanttFontSize, GanttSectionFontSize,
        ZenUmlActorMargin, ZenUmlMirrorActors, ZenUmlShowNumbers, GitShowBranches, GitShowCommitLabel, GitParallelCommits, GitRotateCommitLabel, GitMainBranchOrder, MindmapColorBy,
        ClassTitleTopMargin, StateTitleTopMargin, EntityTitleTopMargin, GitTitleTopMargin, ClassNodeSpacing, ClassRankSpacing,
        EntityWrappingWidth, UsecaseWrappingWidth, UsecaseNodeSpacing, TimelineLeftMargin, TimelinePadding, GitDiagramPadding, TimelineDisableMulticolor, UsecaseActorFontFamily, UsecaseFontFamily,
        RailroadFontFamily, RailroadFontSize, RootMarkdownAutoWrap,
        Count
    }
    internal enum Kind : byte { Missing, Number, Invalid, Top, Bottom, Left, Right, FontSize, Color, Family, Palette, True, False, Role, Rotate }
    internal readonly record struct Setting(float Value, SourceSpan Span, Kind Kind, ConfigurationFontSize Font = default, RgbaColor Color = default,
        TreemapValueFormat ValueFormat = default);

    internal static Key Option(List<string> path) => path.Count == 3 && path[0] == "xyChart" ? CartesianAxisOption(path[1], path[2]) : path.Count != 2 ? Key.None : path[0] switch {
        "gantt" => path[1] switch {
            "displayMode" => Key.GanttDisplayMode,
            "topAxis" => Key.GanttTopAxis,
            "tickInterval" => Key.GanttTickInterval,
            "weekday" => Key.GanttWeekday,
            "barHeight" => Key.GanttBarHeight,
            "barGap" => Key.GanttBarGap,
            "topPadding" => Key.GanttTopPadding,
            "leftPadding" => Key.GanttLeftPadding,
            "rightPadding" => Key.GanttRightPadding,
            "gridLineStartPadding" => Key.GanttGridLineStartPadding,
            "titleTopMargin" => Key.GanttTitleTopMargin,
            "numberSectionStyles" => Key.GanttNumberSectionStyles,
            "useWidth" => Key.GanttUseWidth,
            "fontSize" => Key.GanttFontSize,
            "sectionFontSize" => Key.GanttSectionFontSize,
            _ => Key.None,
        },
        "gitGraph" => path[1] switch {
            "showBranches" => Key.GitShowBranches,
            "showCommitLabel" => Key.GitShowCommitLabel,
            "parallelCommits" => Key.GitParallelCommits,
            "rotateCommitLabel" => Key.GitRotateCommitLabel,
            "mainBranchOrder" => Key.GitMainBranchOrder,
            "titleTopMargin" => Key.GitTitleTopMargin,
            "diagramPadding" => Key.GitDiagramPadding,
            _ => Key.None,
        },
        "flowchart" => path[1] == "markdownAlwaysOn" ? Key.FlowchartMarkdownAlwaysOn : Key.None,
        "swimlane" => path[1] switch {
            "useMaxWidth" => Key.SwimlaneUseMaxWidth,
            "ignoreCrossLaneEdges" => Key.SwimlaneIgnoreCrossLaneEdges,
            "automaticLaneOrdering" => Key.SwimlaneAutomaticLaneOrdering,
            _ => Key.None,
        },
        "zenuml" => path[1] switch {
            "actorMargin" => Key.ZenUmlActorMargin,
            "mirrorActors" => Key.ZenUmlMirrorActors,
            "showSequenceNumbers" => Key.ZenUmlShowNumbers,
            _ => Key.None,
        },
        "class" => path[1] switch {
            "markdownAlwaysOn" => Key.ClassMarkdownAlwaysOn,
            "padding" => Key.ClassPadding,
            "diagramPadding" => Key.ClassDiagramPadding,
            "hideEmptyMembersBox" => Key.ClassHideEmpty,
            "hierarchicalNamespaces" => Key.ClassHierarchicalNamespaces,
            "titleTopMargin" => Key.ClassTitleTopMargin,
            "nodeSpacing" => Key.ClassNodeSpacing,
            "rankSpacing" => Key.ClassRankSpacing,
            _ => Key.None,
        },
        "architecture" => path[1] switch { "padding" => Key.ArchitecturePadding, "iconSize" => Key.ArchitectureIconSize, _ => Key.None },
        "block" => path[1] == "padding" ? Key.BlockPadding : Key.None,
        "mindmap" => path[1] switch {
            "padding" => Key.MindmapPadding,
            "maxNodeWidth" => Key.MindmapMaximumWidth,
            "colorBy" => Key.MindmapColorBy,
            _ => Key.None,
        },
        "railroad" => path[1] switch {
            "padding" => Key.RailroadPadding,
            "verticalSeparation" => Key.RailroadVerticalSeparation,
            "horizontalSeparation" => Key.RailroadHorizontalSeparation,
            "arcRadius" => Key.RailroadArcRadius,
            "strokeWidth" => Key.RailroadStrokeWidth,
            "markerRadius" => Key.RailroadMarkerRadius,
            "terminalFill" => Key.RailroadTerminalFill,
            "terminalStroke" => Key.RailroadTerminalStroke,
            "terminalTextColor" => Key.RailroadTerminalText,
            "nonTerminalFill" => Key.RailroadNonTerminalFill,
            "nonTerminalStroke" => Key.RailroadNonTerminalStroke,
            "nonTerminalTextColor" => Key.RailroadNonTerminalText,
            "lineColor" => Key.RailroadLineColor,
            "markerFill" => Key.RailroadMarkerFill,
            "specialFill" => Key.RailroadSpecialFill,
            "specialStroke" => Key.RailroadSpecialStroke,
            "ruleNameColor" => Key.RailroadRuleNameColor,
            "fontFamily" => Key.RailroadFontFamily,
            "fontSize" => Key.RailroadFontSize,
            _ => Key.None,
        },
        "treeView" => path[1] switch {
            "rowIndent" => Key.TreeViewRowIndent,
            "paddingX" => Key.TreeViewPaddingX,
            "paddingY" => Key.TreeViewPaddingY,
            "lineThickness" => Key.TreeViewLineThickness,
            "showIcons" => Key.TreeViewShowIcons,
            _ => Key.None,
        },
        "treemap" => path[1] switch {
            "valueFormat" => Key.TreemapValueFormat,
            "padding" => Key.TreemapPadding,
            "diagramPadding" => Key.TreemapDiagramPadding,
            "nodeWidth" => Key.TreemapNodeWidth,
            "nodeHeight" => Key.TreemapNodeHeight,
            "showValues" => Key.TreemapShowValues,
            _ => Key.None,
        },
        "usecase" => path[1] switch {
            "colorScheme" => Key.UsecaseColorScheme,
            "minNodeWidth" => Key.UsecaseMinimumWidth,
            "actorFontSize" => Key.UsecaseActorFontSize,
            "actorFontWeight" => Key.UsecaseActorFontWeight,
            "usecaseFontSize" => Key.UsecaseFontSize,
            "usecaseFontWeight" => Key.UsecaseFontWeight,
            "rankSpacing" => Key.UsecaseRankSpacing,
            "diagramPadding" => Key.UsecaseDiagramPadding,
            "wrappingWidth" => Key.UsecaseWrappingWidth,
            "nodeSpacing" => Key.UsecaseNodeSpacing,
            "actorFontFamily" => Key.UsecaseActorFontFamily,
            "usecaseFontFamily" => Key.UsecaseFontFamily,
            _ => Key.None,
        },
        "wardley-beta" => path[1] switch {
            "width" => Key.WardleyWidth,
            "height" => Key.WardleyHeight,
            "padding" => Key.WardleyPadding,
            "nodeRadius" => Key.WardleyNodeRadius,
            "nodeLabelOffset" => Key.WardleyLabelOffset,
            "axisFontSize" => Key.WardleyAxisFontSize,
            "labelFontSize" => Key.WardleyLabelFontSize,
            "showGrid" => Key.WardleyShowGrid,
            _ => Key.None,
        },
        "er" => path[1] switch {
            "entityPadding" => Key.EntityPadding,
            "minEntityWidth" => Key.EntityMinimumWidth,
            "nodeSpacing" => Key.EntityNodeSpacing,
            "rankSpacing" => Key.EntityRankSpacing,
            "diagramPadding" => Key.EntityDiagramPadding,
            "titleTopMargin" => Key.EntityTitleTopMargin,
            "wrappingWidth" => Key.EntityWrappingWidth,
            _ => Key.None,
        },
        "c4beta" => path[1] switch {
            "diagramPadding" => Key.C4BetaPadding,
            "personWrappingWidth" => Key.C4BetaPersonWrap,
            "showStereotypes" => Key.C4BetaShowStereotypes,
            "hideStereotypes" => Key.C4BetaHideStereotypes,
            "useMaxWidth" => Key.C4BetaUseMaxWidth,
            "markdownAlwaysOn" => Key.C4BetaMarkdownAlwaysOn,
            _ => Key.None,
        },
        "xyChart" => path[1] switch {
            "showTitle" => Key.CartesianShowTitle,
            "showLegend" => Key.CartesianShowLegend,
            "plotReservedSpacePercent" => Key.CartesianPlotReservedSpacePercent,
            "showDataLabel" => Key.CartesianShowDataLabel,
            "showDataLabelOutsideBar" => Key.CartesianOutsideDataLabel,
            "titleFontSize" => Key.CartesianTitleFontSize,
            "titlePadding" => Key.CartesianTitlePadding,
            "legendFontSize" => Key.CartesianLegendFontSize,
            "legendPadding" => Key.CartesianLegendPadding,
            _ => Key.None
        },
        "timeline" => path[1] switch {
            "leftMargin" => Key.TimelineLeftMargin,
            "padding" => Key.TimelinePadding,
            "disableMulticolor" => Key.TimelineDisableMulticolor,
            _ => Key.None
        },
        "json" => path[1] switch {
            "maxValueWidth" => Key.JsonMaxValueWidth,
            "collapseDepth" => Key.JsonCollapseDepth,
            _ => Key.None
        },
        "state" => path[1] switch {
            "markdownAlwaysOn" => Key.StateMarkdownAlwaysOn,
            "wrappingWidth" => Key.StateWrappingWidth,
            "minNodeWidth" => Key.StateMinNodeWidth,
            "nodeSpacing" => Key.StateNodeSpacing,
            "rankSpacing" => Key.StateRankSpacing,
            "titleTopMargin" => Key.StateTitleTopMargin,
            _ => Key.None
        },
        "journey" => path[1] switch {
            "markdownAlwaysOn" => Key.JourneyMarkdownAlwaysOn,
            "width" => Key.JourneyWidth,
            "height" => Key.JourneyHeight,
            "taskMargin" => Key.TaskMargin,
            "diagramMarginX" => Key.MarginX,
            "diagramMarginY" => Key.MarginY,
            "leftMargin" => Key.LeftMargin,
            "maxLabelWidth" => Key.MaxLabelWidth,
            "boxTextMargin" => Key.BoxTextMargin,
            "titleFontSize" => Key.JourneyTitleFontSize,
            "titleColor" => Key.JourneyTitleColor,
            "taskFontSize" => Key.JourneyTaskFontSize,
            "taskFontFamily" => Key.JourneyTaskFontFamily,
            "titleFontFamily" => Key.JourneyTitleFontFamily,
            "actorColours" => Key.JourneyActorColours,
            "sectionColours" => Key.JourneySectionColours,
            _ => Key.None
        },
        "quadrantChart" => path[1] switch {
            "chartWidth" => Key.ChartWidth,
            "chartHeight" => Key.ChartHeight,
            "titleFontSize" => Key.TitleFontSize,
            "titlePadding" => Key.TitlePadding,
            "quadrantPadding" => Key.QuadrantPadding,
            "xAxisLabelPadding" => Key.XAxisPadding,
            "yAxisLabelPadding" => Key.YAxisPadding,
            "xAxisLabelFontSize" => Key.XAxisFontSize,
            "yAxisLabelFontSize" => Key.YAxisFontSize,
            "quadrantLabelFontSize" => Key.QuadrantFontSize,
            "quadrantTextTopPadding" => Key.QuadrantTopPadding,
            "pointTextPadding" => Key.PointTextPadding,
            "pointLabelFontSize" => Key.PointFontSize,
            "pointRadius" => Key.PointRadius,
            "quadrantInternalBorderStrokeWidth" => Key.InternalBorderWidth,
            "quadrantExternalBorderStrokeWidth" => Key.ExternalBorderWidth,
            "xAxisPosition" => Key.XAxisPosition,
            "yAxisPosition" => Key.YAxisPosition,
            _ => Key.None
        },
        "c4" => path[1] switch {
            "markdownAlwaysOn" => Key.C4MarkdownAlwaysOn,
            "c4ShapeInRow" => Key.C4ShapesPerRow,
            "c4BoundaryInRow" => Key.C4BoundariesPerRow,
            "diagramMarginX" => Key.C4MarginX,
            "diagramMarginY" => Key.C4MarginY,
            "c4ShapeMargin" => Key.C4ShapeMargin,
            "width" => Key.C4Width,
            "c4ShapePadding" => Key.C4ShapePadding,
            "nextLinePaddingX" => Key.C4NextLinePadding,
            "wrap" => Key.C4Wrap,
            "personFontSize" => Key.C4PersonFontSize,
            "external_personFontSize" => Key.C4ExternalPersonFontSize,
            "systemFontSize" => Key.C4SystemFontSize,
            "external_systemFontSize" => Key.C4ExternalSystemFontSize,
            "system_dbFontSize" => Key.C4SystemDbFontSize,
            "external_system_dbFontSize" => Key.C4ExternalSystemDbFontSize,
            "system_queueFontSize" => Key.C4SystemQueueFontSize,
            "external_system_queueFontSize" => Key.C4ExternalSystemQueueFontSize,
            "containerFontSize" => Key.C4ContainerFontSize,
            "external_containerFontSize" => Key.C4ExternalContainerFontSize,
            "container_dbFontSize" => Key.C4ContainerDbFontSize,
            "external_container_dbFontSize" => Key.C4ExternalContainerDbFontSize,
            "container_queueFontSize" => Key.C4ContainerQueueFontSize,
            "external_container_queueFontSize" => Key.C4ExternalContainerQueueFontSize,
            "componentFontSize" => Key.C4ComponentFontSize,
            "external_componentFontSize" => Key.C4ExternalComponentFontSize,
            "component_dbFontSize" => Key.C4ComponentDbFontSize,
            "external_component_dbFontSize" => Key.C4ExternalComponentDbFontSize,
            "component_queueFontSize" => Key.C4ComponentQueueFontSize,
            "external_component_queueFontSize" => Key.C4ExternalComponentQueueFontSize,
            "boundaryFontSize" => Key.C4BoundaryFontSize,
            "messageFontSize" => Key.C4MessageFontSize,
            "personFontFamily" => Key.C4PersonFontFamily,
            "external_personFontFamily" => Key.C4ExternalPersonFontFamily,
            "systemFontFamily" => Key.C4SystemFontFamily,
            "external_systemFontFamily" => Key.C4ExternalSystemFontFamily,
            "system_dbFontFamily" => Key.C4SystemDbFontFamily,
            "external_system_dbFontFamily" => Key.C4ExternalSystemDbFontFamily,
            "system_queueFontFamily" => Key.C4SystemQueueFontFamily,
            "external_system_queueFontFamily" => Key.C4ExternalSystemQueueFontFamily,
            "containerFontFamily" => Key.C4ContainerFontFamily,
            "external_containerFontFamily" => Key.C4ExternalContainerFontFamily,
            "container_dbFontFamily" => Key.C4ContainerDbFontFamily,
            "external_container_dbFontFamily" => Key.C4ExternalContainerDbFontFamily,
            "container_queueFontFamily" => Key.C4ContainerQueueFontFamily,
            "external_container_queueFontFamily" => Key.C4ExternalContainerQueueFontFamily,
            "componentFontFamily" => Key.C4ComponentFontFamily,
            "external_componentFontFamily" => Key.C4ExternalComponentFontFamily,
            "component_dbFontFamily" => Key.C4ComponentDbFontFamily,
            "external_component_dbFontFamily" => Key.C4ExternalComponentDbFontFamily,
            "component_queueFontFamily" => Key.C4ComponentQueueFontFamily,
            "external_component_queueFontFamily" => Key.C4ExternalComponentQueueFontFamily,
            "boundaryFontFamily" => Key.C4BoundaryFontFamily,
            "messageFontFamily" => Key.C4MessageFontFamily,
            "personFontWeight" => Key.C4PersonFontWeight,
            "external_personFontWeight" => Key.C4ExternalPersonFontWeight,
            "systemFontWeight" => Key.C4SystemFontWeight,
            "external_systemFontWeight" => Key.C4ExternalSystemFontWeight,
            "system_dbFontWeight" => Key.C4SystemDbFontWeight,
            "external_system_dbFontWeight" => Key.C4ExternalSystemDbFontWeight,
            "system_queueFontWeight" => Key.C4SystemQueueFontWeight,
            "external_system_queueFontWeight" => Key.C4ExternalSystemQueueFontWeight,
            "containerFontWeight" => Key.C4ContainerFontWeight,
            "external_containerFontWeight" => Key.C4ExternalContainerFontWeight,
            "container_dbFontWeight" => Key.C4ContainerDbFontWeight,
            "external_container_dbFontWeight" => Key.C4ExternalContainerDbFontWeight,
            "container_queueFontWeight" => Key.C4ContainerQueueFontWeight,
            "external_container_queueFontWeight" => Key.C4ExternalContainerQueueFontWeight,
            "componentFontWeight" => Key.C4ComponentFontWeight,
            "external_componentFontWeight" => Key.C4ExternalComponentFontWeight,
            "component_dbFontWeight" => Key.C4ComponentDbFontWeight,
            "external_component_dbFontWeight" => Key.C4ExternalComponentDbFontWeight,
            "component_queueFontWeight" => Key.C4ComponentQueueFontWeight,
            "external_component_queueFontWeight" => Key.C4ExternalComponentQueueFontWeight,
            "boundaryFontWeight" => Key.C4BoundaryFontWeight,
            "messageFontWeight" => Key.C4MessageFontWeight,
            "person_bg_color" => Key.C4PersonBackground,
            "person_border_color" => Key.C4PersonBorder,
            "external_person_bg_color" => Key.C4ExternalPersonBackground,
            "external_person_border_color" => Key.C4ExternalPersonBorder,
            "system_bg_color" => Key.C4SystemBackground,
            "system_border_color" => Key.C4SystemBorder,
            "external_system_bg_color" => Key.C4ExternalSystemBackground,
            "external_system_border_color" => Key.C4ExternalSystemBorder,
            "system_db_bg_color" => Key.C4SystemDbBackground,
            "system_db_border_color" => Key.C4SystemDbBorder,
            "external_system_db_bg_color" => Key.C4ExternalSystemDbBackground,
            "external_system_db_border_color" => Key.C4ExternalSystemDbBorder,
            "system_queue_bg_color" => Key.C4SystemQueueBackground,
            "system_queue_border_color" => Key.C4SystemQueueBorder,
            "external_system_queue_bg_color" => Key.C4ExternalSystemQueueBackground,
            "external_system_queue_border_color" => Key.C4ExternalSystemQueueBorder,
            "container_bg_color" => Key.C4ContainerBackground,
            "container_border_color" => Key.C4ContainerBorder,
            "external_container_bg_color" => Key.C4ExternalContainerBackground,
            "external_container_border_color" => Key.C4ExternalContainerBorder,
            "container_db_bg_color" => Key.C4ContainerDbBackground,
            "container_db_border_color" => Key.C4ContainerDbBorder,
            "external_container_db_bg_color" => Key.C4ExternalContainerDbBackground,
            "external_container_db_border_color" => Key.C4ExternalContainerDbBorder,
            "container_queue_bg_color" => Key.C4ContainerQueueBackground,
            "container_queue_border_color" => Key.C4ContainerQueueBorder,
            "external_container_queue_bg_color" => Key.C4ExternalContainerQueueBackground,
            "external_container_queue_border_color" => Key.C4ExternalContainerQueueBorder,
            "component_bg_color" => Key.C4ComponentBackground,
            "component_border_color" => Key.C4ComponentBorder,
            "external_component_bg_color" => Key.C4ExternalComponentBackground,
            "external_component_border_color" => Key.C4ExternalComponentBorder,
            "component_db_bg_color" => Key.C4ComponentDbBackground,
            "component_db_border_color" => Key.C4ComponentDbBorder,
            "external_component_db_bg_color" => Key.C4ExternalComponentDbBackground,
            "external_component_db_border_color" => Key.C4ExternalComponentDbBorder,
            "component_queue_bg_color" => Key.C4ComponentQueueBackground,
            "component_queue_border_color" => Key.C4ComponentQueueBorder,
            "external_component_queue_bg_color" => Key.C4ExternalComponentQueueBackground,
            "external_component_queue_border_color" => Key.C4ExternalComponentQueueBorder,
            _ => Key.None
        },
        _ => Key.None
    };

    private static Key CartesianAxisOption(string axis, string option) => (axis, option) switch {
        ("xAxis", "showTitle") => Key.CartesianXShowTitle,
        ("xAxis", "showLabel") => Key.CartesianXShowLabel,
        ("xAxis", "showTick") => Key.CartesianXShowTick,
        ("xAxis", "showAxisLine") => Key.CartesianXShowLine,
        ("yAxis", "showTitle") => Key.CartesianYShowTitle,
        ("yAxis", "showLabel") => Key.CartesianYShowLabel,
        ("yAxis", "showTick") => Key.CartesianYShowTick,
        ("yAxis", "showAxisLine") => Key.CartesianYShowLine,
        ("xAxis", "labelFontSize") => Key.CartesianXLabelFontSize,
        ("xAxis", "labelPadding") => Key.CartesianXLabelPadding,
        ("xAxis", "titleFontSize") => Key.CartesianXTitleFontSize,
        ("xAxis", "titlePadding") => Key.CartesianXTitlePadding,
        ("yAxis", "labelFontSize") => Key.CartesianYLabelFontSize,
        ("yAxis", "labelPadding") => Key.CartesianYLabelPadding,
        ("yAxis", "titleFontSize") => Key.CartesianYTitleFontSize,
        ("yAxis", "titlePadding") => Key.CartesianYTitlePadding,
        ("xAxis", "labelRotation") => Key.CartesianXLabelRotation,
        ("yAxis", "labelRotation") => Key.CartesianYLabelRotation,
        ("xAxis", "tickLength") => Key.CartesianXTickLength,
        ("xAxis", "tickWidth") => Key.CartesianXTickWidth,
        ("xAxis", "axisLineWidth") => Key.CartesianXAxisLineWidth,
        ("yAxis", "tickLength") => Key.CartesianYTickLength,
        ("yAxis", "tickWidth") => Key.CartesianYTickWidth,
        ("yAxis", "axisLineWidth") => Key.CartesianYAxisLineWidth,
        _ => Key.None
    };

    private static int WeekStart(ReadOnlySpan<char> value) => value switch {
        "monday" => 1,
        "tuesday" => 2,
        "wednesday" => 3,
        "thursday" => 4,
        "friday" => 5,
        "saturday" => 6,
        _ => 0,
    };

    internal static void Take(Span<Setting> settings, Key key, ReadOnlySpan<char> value, bool isString, SourceSpan span) {
        if (settings.IsEmpty || (!isString && value is "null"))
            return;
        if (key == Key.GanttDisplayMode) {
            settings[(int)key] = new(0, span, isString ? value switch { "compact" => Kind.True, "" => Kind.False, _ => Kind.Invalid } : Kind.Invalid);
            return;
        }
        if (key is >= Key.GanttBarHeight and <= Key.GanttUseWidth) {
            // Mermaid 13 takes a JSON number of at least 0 (numberSectionStyles: at least 1) and uses its default for anything
            // else (shared config/readers.ts lengthReader, diagram-gantt layout/env.ts).
            float length = 0;
            bool valid = !isString && TryNonNegativeNumber(value, out length) && (key != Key.GanttNumberSectionStyles || length >= 1);
            settings[(int)key] = valid ? new(length, span, Kind.Number) : new(0, span, Kind.Invalid);
            return;
        }
        if (key is Key.GanttFontSize or Key.GanttSectionFontSize) {
            // A font size above 0: a number, or a CSS size (diagram-gantt layout/env.ts sizeOf).
            settings[(int)key] = TryNonNegativeNumber(value, out float px) && px > 0 ? new(px, span, Kind.Number)
                : ConfigurationFontSize.TryParse(value, out ConfigurationFontSize font) ? new(0, span, Kind.FontSize, font) : new(0, span, Kind.Invalid);
            return;
        }
        if (key is Key.GanttTickInterval or Key.GanttWeekday) {
            // Mermaid 13 reads a string that is not empty and leaves anything else to the default (diagram-gantt layout/env.ts
            // `textOf`). A tickInterval it can't read draws automatic ticks (layout/ticks.ts); a weekday it doesn't know, written
            // in lower case, starts weeks on Sunday (dates/axis.ts `WEEK_STARTS`).
            if (!isString || value.IsEmpty) {
                settings[(int)key] = default;
            }
            else if (key == Key.GanttWeekday) {
                settings[(int)key] = new(WeekStart(value), span, Kind.Number);
            }
            else {
                bool valid = GanttFormats.TryTickInterval(value, out int every, out ScheduleUnit unit);
                settings[(int)key] = new(every, span, valid ? Kind.Number : Kind.Invalid);
                settings[(int)Key.GanttTickUnit] = new((int)unit, span, Kind.Number);
            }
            return;
        }
        if (key == Key.TreemapValueFormat) {
            TreemapValueFormat format = default;
            bool valid = isString && TreemapValueFormat.TryParse(value, out format);
            settings[(int)key] = new(0, span, valid ? Kind.Number : Kind.Invalid, ValueFormat: format);
            return;
        }
        if (key == Key.MindmapColorBy) {
            // Mermaid 13 colours by depth for "depth" and by branch for any other string.
            settings[(int)key] = new(0, span, isString ? value is "depth" ? Kind.True : Kind.False : Kind.Invalid);
            return;
        }
        if (key == Key.UsecaseColorScheme) {
            settings[(int)key] = new(0, span, isString ? value switch { "role" => Kind.Role, "rotate" => Kind.Rotate, _ => Kind.Invalid } : Kind.Invalid);
            return;
        }
        if (key == Key.GitMainBranchOrder) {
            // Mermaid 13 takes any finite number (diagram-gitgraph facet/names.ts).
            float order = 0;
            bool valid = !isString && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out order) && float.IsFinite(order);
            settings[(int)key] = new(valid ? order : 0, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is Key.ZenUmlMirrorActors or Key.ZenUmlShowNumbers or Key.GitShowBranches or Key.GitShowCommitLabel or Key.GitParallelCommits or Key.GitRotateCommitLabel or Key.SwimlaneUseMaxWidth or Key.SwimlaneIgnoreCrossLaneEdges or Key.SwimlaneAutomaticLaneOrdering or Key.TreemapShowValues or Key.WardleyShowGrid or Key.TreeViewShowIcons or Key.ClassHideEmpty or Key.ClassHierarchicalNamespaces or Key.GanttTopAxis or Key.RootMarkdownAlwaysOn or Key.C4MarkdownAlwaysOn or Key.C4BetaMarkdownAlwaysOn
            or Key.FlowchartMarkdownAlwaysOn or Key.StateMarkdownAlwaysOn or Key.ClassMarkdownAlwaysOn or Key.JourneyMarkdownAlwaysOn) {
            // Written as text or as 0 and 1 it still says which: Mermaid 13 takes "false" for true in some types and "true" for false in others.
            // Only true itself turns the reading of markdown on, in every type.
            bool loose = key is Key.SwimlaneIgnoreCrossLaneEdges or Key.ZenUmlMirrorActors or Key.ZenUmlShowNumbers or Key.WardleyShowGrid or Key.TreeViewShowIcons;
            Kind flag = (value is "true" && (loose || !isString)) || (loose && value is "1") ? Kind.True
                : (value is "false" && (loose || !isString)) || (loose && value is "0") ? Kind.False : Kind.Invalid;
            settings[(int)key] = new(0, span, flag);
            return;
        }
        if (key is Key.C4BetaShowStereotypes or Key.C4BetaUseMaxWidth or Key.C4UseMaxWidth) {
            settings[(int)key] = new(0, span, !isString && value is "false" ? Kind.False : Kind.True);
            return;
        }
        if (key is Key.C4BetaPadding or Key.C4BetaPersonWrap) {
            bool valid = TryNonNegativeNumber(value, out float metric);
            settings[(int)key] = new(metric, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key == Key.JsonCollapseDepth) {
            bool valid = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double depth)
                && double.IsFinite(depth) && depth >= 0;
            // Larger limits all mean fully open: JSON syntax cannot exceed this depth.
            settings[(int)key] = new(valid ? (float)Math.Floor(Math.Min(depth, JsonMaxDepth)) : 0, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is (>= Key.CartesianTitleFontSize and <= Key.CartesianYTitlePadding) or (>= Key.CartesianXTickLength and <= Key.CartesianYAxisLineWidth)) {
            bool valid = TryNonNegativeNumber(value, out float metric);
            settings[(int)key] = new(metric, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is Key.CartesianXLabelRotation or Key.CartesianYLabelRotation) {
            ReadOnlySpan<char> input = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(value));
            bool valid = TryNonNegativeNumber(input, out float angle);
            if (!valid && double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double signed) && double.IsFinite(signed)) {
                valid = true;
                angle = signed is >= -90 and <= 90 ? (float)signed : 0;
            }
            if (angle is < -90 or > 90)
                angle = 0;
            settings[(int)key] = new(angle, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is Key.C4Wrap or Key.RootWrap or Key.RootMarkdownAutoWrap or (>= Key.CartesianShowTitle and <= Key.CartesianOutsideDataLabel)) {
            Kind boolean = !isString && value is "true" ? Kind.True : !isString && value is "false" ? Kind.False : Kind.Invalid;
            settings[(int)key] = new(0, span, boolean);
            return;
        }
        if (key is Key.UsecaseActorFontWeight or Key.UsecaseFontWeight or (>= Key.C4PersonFontWeight and <= Key.C4MessageFontWeight)) {
            float weight = 0;
            bool valid;
            if (isString && value is "normal" or "lighter" or "bold" or "bolder") {
                weight = value is "bold" or "bolder" ? 700 : 400;
                valid = true;
            }
            else {
                valid = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out weight) && weight is >= 1 and <= 1000;
            }

            settings[(int)key] = new(weight, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is Key.C4ShapesPerRow or Key.C4BoundariesPerRow) {
            bool valid = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double rows)
                && double.IsFinite(rows) && rows >= 1 && Math.Truncate(rows) == rows;
            settings[(int)key] = new(valid ? (float)Math.Min(rows, int.MaxValue) : 0, span, valid ? Kind.Number : Kind.Invalid);
            return;
        }
        if (key is Key.JourneyActorColours or Key.JourneySectionColours) {
            settings[(int)key] = new(0, span, value.Length == span.Length && value.TrimStart().StartsWith('[') ? Kind.Palette : Kind.Invalid);
            return;
        }
        if (key is Key.JourneyTaskFontFamily or Key.JourneyTitleFontFamily or (>= Key.C4PersonFontFamily and <= Key.C4MessageFontFamily)) {
            bool family = isString && (value.IsEmpty || value[0] is not ('{' or '['));
            settings[(int)key] = new(0, span, family ? Kind.Family : Kind.Invalid);
            return;
        }
        if (key is Key.JourneyTitleFontSize or Key.JourneyTaskFontSize or (>= Key.C4PersonFontSize and <= Key.C4MessageFontSize)) {
            ConfigurationFontSize font;
            bool valid;
            if (!isString && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float numericSize) && float.IsFinite(numericSize)) {
                font = new(numericSize, ConfigurationFontSize.Unit.Pixels);
                valid = true;
            }
            else {
                valid = ConfigurationFontSize.TryParse(value, out font);
            }

            settings[(int)key] = new(0, span, valid ? Kind.FontSize : Kind.Invalid, font);
            return;
        }
        if (key is Key.JourneyTitleColor or (>= Key.C4PersonBackground and <= Key.C4ExternalComponentQueueBorder)
            or (>= Key.RailroadTerminalFill and <= Key.RailroadRuleNameColor)) {
            // An empty railroad colour is one of the values Mermaid 13 names (RAILROAD_CONFIG_INVALID).
            if (isString && value.Trim().IsEmpty && key < Key.RailroadTerminalFill) {
                settings[(int)key] = default;
            }
            else {
                RgbaColor color = default;
                bool valid = isString && (value.Trim() is "none" || CssColor.TryRead(value, out color));
                // A text that is not painted would lose the diagram's words: the theme's color stays, as for a theme variable (ConfigValues.HidesText).
                valid &= color.Alpha > 0 || key is not (Key.JourneyTitleColor or Key.RailroadTerminalText or Key.RailroadNonTerminalText or Key.RailroadRuleNameColor);
                settings[(int)key] = new(0, span, valid ? Kind.Color : Kind.Invalid, Color: color);
            }
            return;
        }
        if (key is >= Key.ClassTitleTopMargin and <= Key.GitDiagramPadding) {
            // Mermaid 13 reads these as JSON numbers of at least 0 (shared config/readers.ts lengthReader; class, state and ER
            // read titleTopMargin as given, ?? 25, render/render.ts); anything else keeps the default and warns.
            float length = 0;
            bool valid = (!isString || IsNumberOfText(key)) && TryNonNegativeNumber(value, out length);
            settings[(int)key] = valid ? new(length, span, Kind.Number) : new(0, span, Kind.Invalid);
            return;
        }
        if (key is Key.RailroadFontSize or Key.RailroadPadding or Key.RailroadVerticalSeparation or Key.RailroadHorizontalSeparation or Key.RailroadArcRadius
            or Key.RailroadStrokeWidth or Key.RailroadMarkerRadius) {
            // A number, or a string through parseFloat ("24px" is 24): diagram-railroad config.ts configLength.
            ReadOnlySpan<char> text = isString ? JavaScriptWhitespace.TrimStart(value) : value;
            if (isString) {
                int sign = !text.IsEmpty && text[0] is '+' or '-' ? 1 : 0, end = text[sign..].IndexOfAnyExcept(s_decimal);
                if (end >= 0)
                    text = text[..(sign + end)];
            }
            bool valid = float.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | (isString ? NumberStyles.None : NumberStyles.AllowExponent),
                CultureInfo.InvariantCulture, out float size) && float.IsFinite(size);
            settings[(int)key] = valid ? new(size, span, Kind.Number) : new(0, span, Kind.Invalid);
            return;
        }
        if (key is Key.UsecaseActorFontFamily or Key.UsecaseFontFamily or Key.RailroadFontFamily) {
            // A family names a font, as journey's and c4's do (diagram-usecase config.ts fontOf; diagram-railroad config.ts checkFontFamily).
            settings[(int)key] = new(0, span, isString && !value.IsEmpty && value[0] is not ('{' or '[') ? Kind.Family : Kind.Invalid);
            return;
        }
        if (key == Key.TimelineDisableMulticolor) {
            settings[(int)key] = new(0, span, !isString && value is "true" ? Kind.True : !isString && value is "false" ? Kind.False : Kind.Invalid);
            return;
        }
        Kind kind = Kind.Invalid;
        float number = 0;
        if (key is Key.XAxisPosition or Key.YAxisPosition) {
            if (isString)
                kind = value switch { "top" => Kind.Top, "bottom" => Kind.Bottom, "left" => Kind.Left, "right" => Kind.Right, _ => Kind.Invalid };
        }
        else if ((!isString || IsNumberOfText(key) || (key >= Key.ChartWidth && key != Key.BlockPadding)) && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number)) {
            kind = Kind.Number;
        }

        settings[(int)key] = new(number, span, kind);
    }

    /// <summary>The spacings and the width Mermaid 13 also takes as text (<c>"40"</c>), where a type's other numbers have to be numbers.</summary>
    private static bool IsNumberOfText(Key key) => key is Key.ClassNodeSpacing or Key.ClassRankSpacing or Key.UsecaseWrappingWidth;

    internal static bool TryNonNegativeNumber(ReadOnlySpan<char> text, out float value) {
        ReadOnlySpan<char> input = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(text));
        value = 0;
        if (input.IsEmpty)
            return false;
        if (input.Length >= 2 && input[0] == '0') {
            int radix = input[1] switch { 'x' or 'X' => 16, 'b' or 'B' => 2, 'o' or 'O' => 8, _ => 0 };
            if (radix != 0) {
                if (input.Length == 2)
                    return false;
                double number = 0;
                foreach (char c in input[2..]) {
                    int digit = c is >= '0' and <= '9' ? c - '0'
                        : c is >= 'a' and <= 'f' ? c - 'a' + 10
                        : c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;
                    if (digit < 0 || digit >= radix)
                        return false;
                    number = (number * radix) + digit;
                }
                value = (float)number;
                return float.IsFinite(value);
            }
        }
        if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double decimalValue) || decimalValue < 0)
            return false;
        value = (float)decimalValue;
        return float.IsFinite(value);
    }

    private static readonly SearchValues<char> s_decimal = SearchValues.Create("0123456789.");

    internal static string CanonicalKey(ReadOnlySpan<char> key) => key switch {
        "markdownAlwaysOn" => "markdownAlwaysOn",
        "swimlane" => "swimlane",
        "useMaxWidth" => "useMaxWidth",
        "plotReservedSpacePercent" => "plotReservedSpacePercent",
        "requirement" => "requirement",
        "colorScheme" => "colorScheme",
        "c4beta" => "c4beta",
        "personWrappingWidth" => "personWrappingWidth",
        "showStereotypes" => "showStereotypes",
        "hideStereotypes" => "hideStereotypes",
        "xyChart" => "xyChart",
        "showTitle" => "showTitle",
        "showLegend" => "showLegend",
        "xAxis" => "xAxis",
        "yAxis" => "yAxis",
        "showLabel" => "showLabel",
        "showTick" => "showTick",
        "showAxisLine" => "showAxisLine",
        "labelFontSize" => "labelFontSize",
        "labelPadding" => "labelPadding",
        "legendFontSize" => "legendFontSize",
        "legendPadding" => "legendPadding",
        "labelRotation" => "labelRotation",
        "tickLength" => "tickLength",
        "tickWidth" => "tickWidth",
        "axisLineWidth" => "axisLineWidth",
        "showDataLabel" => "showDataLabel",
        "showDataLabelOutsideBar" => "showDataLabelOutsideBar",
        "json" => "json",
        "maxValueWidth" => "maxValueWidth",
        "collapseDepth" => "collapseDepth",
        "journey" => "journey",
        "quadrantChart" => "quadrantChart",
        "config" => "config",
        "c4" => "c4",
        "state" => "state",
        "wrappingWidth" => "wrappingWidth",
        "minNodeWidth" => "minNodeWidth",
        "nodeSpacing" => "nodeSpacing",
        "rankSpacing" => "rankSpacing",
        "curve" => "curve",
        "titleTopMargin" => "titleTopMargin",
        "timeline" => "timeline",
        "disableMulticolor" => "disableMulticolor",
        "actorFontFamily" => "actorFontFamily",
        "usecaseFontFamily" => "usecaseFontFamily",
        "theme" => "theme",
        "flowchart" => "flowchart",
        "class" => "class",
        "architecture" => "architecture",
        "block" => "block",
        "mindmap" => "mindmap",
        "er" => "er",
        "iconSize" => "iconSize",
        "hideEmptyMembersBox" => "hideEmptyMembersBox",
        "hierarchicalNamespaces" => "hierarchicalNamespaces",
        "entityPadding" => "entityPadding",
        "minEntityWidth" => "minEntityWidth",
        "maxNodeWidth" => "maxNodeWidth",
        "colorBy" => "colorBy",
        "railroad" => "railroad",
        "treeView" => "treeView",
        "verticalSeparation" => "verticalSeparation",
        "horizontalSeparation" => "horizontalSeparation",
        "arcRadius" => "arcRadius",
        "markerRadius" => "markerRadius",
        "strokeWidth" => "strokeWidth",
        "rowIndent" => "rowIndent",
        "paddingX" => "paddingX",
        "paddingY" => "paddingY",
        "lineThickness" => "lineThickness",
        "showIcons" => "showIcons",
        "filenameIcons" => "filenameIcons",
        "extensionIcons" => "extensionIcons",
        "gantt" => "gantt",
        "displayMode" => "displayMode",
        "gitGraph" => "gitGraph",
        "showBranches" => "showBranches",
        "showCommitLabel" => "showCommitLabel",
        "parallelCommits" => "parallelCommits",
        "treemap" => "treemap",
        "usecase" => "usecase",
        "wardley-beta" => "wardley-beta",
        "showValues" => "showValues",
        "valueFormat" => "valueFormat",
        "padding" => "padding",
        "diagramPadding" => "diagramPadding",
        "nodeWidth" => "nodeWidth",
        "nodeHeight" => "nodeHeight",
        "actorFontSize" => "actorFontSize",
        "actorFontWeight" => "actorFontWeight",
        "usecaseFontSize" => "usecaseFontSize",
        "usecaseFontWeight" => "usecaseFontWeight",
        "nodeRadius" => "nodeRadius",
        "nodeLabelOffset" => "nodeLabelOffset",
        "axisFontSize" => "axisFontSize",
        "showGrid" => "showGrid",
        "person_bg_color" => "person_bg_color",
        "person_border_color" => "person_border_color",
        "external_person_bg_color" => "external_person_bg_color",
        "external_person_border_color" => "external_person_border_color",
        "system_bg_color" => "system_bg_color",
        "system_border_color" => "system_border_color",
        "external_system_bg_color" => "external_system_bg_color",
        "external_system_border_color" => "external_system_border_color",
        "system_db_bg_color" => "system_db_bg_color",
        "system_db_border_color" => "system_db_border_color",
        "external_system_db_bg_color" => "external_system_db_bg_color",
        "external_system_db_border_color" => "external_system_db_border_color",
        "system_queue_bg_color" => "system_queue_bg_color",
        "system_queue_border_color" => "system_queue_border_color",
        "external_system_queue_bg_color" => "external_system_queue_bg_color",
        "external_system_queue_border_color" => "external_system_queue_border_color",
        "container_bg_color" => "container_bg_color",
        "container_border_color" => "container_border_color",
        "external_container_bg_color" => "external_container_bg_color",
        "external_container_border_color" => "external_container_border_color",
        "container_db_bg_color" => "container_db_bg_color",
        "container_db_border_color" => "container_db_border_color",
        "external_container_db_bg_color" => "external_container_db_bg_color",
        "external_container_db_border_color" => "external_container_db_border_color",
        "container_queue_bg_color" => "container_queue_bg_color",
        "container_queue_border_color" => "container_queue_border_color",
        "external_container_queue_bg_color" => "external_container_queue_bg_color",
        "external_container_queue_border_color" => "external_container_queue_border_color",
        "component_bg_color" => "component_bg_color",
        "component_border_color" => "component_border_color",
        "external_component_bg_color" => "external_component_bg_color",
        "external_component_border_color" => "external_component_border_color",
        "component_db_bg_color" => "component_db_bg_color",
        "component_db_border_color" => "component_db_border_color",
        "external_component_db_bg_color" => "external_component_db_bg_color",
        "external_component_db_border_color" => "external_component_db_border_color",
        "component_queue_bg_color" => "component_queue_bg_color",
        "component_queue_border_color" => "component_queue_border_color",
        "external_component_queue_bg_color" => "external_component_queue_bg_color",
        "external_component_queue_border_color" => "external_component_queue_border_color",
        "c4ShapeInRow" => "c4ShapeInRow",
        "c4BoundaryInRow" => "c4BoundaryInRow",
        "c4ShapeMargin" => "c4ShapeMargin",
        "c4ShapePadding" => "c4ShapePadding",
        "nextLinePaddingX" => "nextLinePaddingX",
        "wrap" => "wrap",
        "personFontSize" => "personFontSize",
        "external_personFontSize" => "external_personFontSize",
        "systemFontSize" => "systemFontSize",
        "external_systemFontSize" => "external_systemFontSize",
        "system_dbFontSize" => "system_dbFontSize",
        "external_system_dbFontSize" => "external_system_dbFontSize",
        "system_queueFontSize" => "system_queueFontSize",
        "external_system_queueFontSize" => "external_system_queueFontSize",
        "containerFontSize" => "containerFontSize",
        "external_containerFontSize" => "external_containerFontSize",
        "container_dbFontSize" => "container_dbFontSize",
        "external_container_dbFontSize" => "external_container_dbFontSize",
        "container_queueFontSize" => "container_queueFontSize",
        "external_container_queueFontSize" => "external_container_queueFontSize",
        "componentFontSize" => "componentFontSize",
        "external_componentFontSize" => "external_componentFontSize",
        "component_dbFontSize" => "component_dbFontSize",
        "external_component_dbFontSize" => "external_component_dbFontSize",
        "component_queueFontSize" => "component_queueFontSize",
        "external_component_queueFontSize" => "external_component_queueFontSize",
        "boundaryFontSize" => "boundaryFontSize",
        "messageFontSize" => "messageFontSize",
        "personFontFamily" => "personFontFamily",
        "external_personFontFamily" => "external_personFontFamily",
        "systemFontFamily" => "systemFontFamily",
        "external_systemFontFamily" => "external_systemFontFamily",
        "system_dbFontFamily" => "system_dbFontFamily",
        "external_system_dbFontFamily" => "external_system_dbFontFamily",
        "system_queueFontFamily" => "system_queueFontFamily",
        "external_system_queueFontFamily" => "external_system_queueFontFamily",
        "containerFontFamily" => "containerFontFamily",
        "external_containerFontFamily" => "external_containerFontFamily",
        "container_dbFontFamily" => "container_dbFontFamily",
        "external_container_dbFontFamily" => "external_container_dbFontFamily",
        "container_queueFontFamily" => "container_queueFontFamily",
        "external_container_queueFontFamily" => "external_container_queueFontFamily",
        "componentFontFamily" => "componentFontFamily",
        "external_componentFontFamily" => "external_componentFontFamily",
        "component_dbFontFamily" => "component_dbFontFamily",
        "external_component_dbFontFamily" => "external_component_dbFontFamily",
        "component_queueFontFamily" => "component_queueFontFamily",
        "external_component_queueFontFamily" => "external_component_queueFontFamily",
        "boundaryFontFamily" => "boundaryFontFamily",
        "messageFontFamily" => "messageFontFamily",
        "personFontWeight" => "personFontWeight",
        "external_personFontWeight" => "external_personFontWeight",
        "systemFontWeight" => "systemFontWeight",
        "external_systemFontWeight" => "external_systemFontWeight",
        "system_dbFontWeight" => "system_dbFontWeight",
        "external_system_dbFontWeight" => "external_system_dbFontWeight",
        "system_queueFontWeight" => "system_queueFontWeight",
        "external_system_queueFontWeight" => "external_system_queueFontWeight",
        "containerFontWeight" => "containerFontWeight",
        "external_containerFontWeight" => "external_containerFontWeight",
        "container_dbFontWeight" => "container_dbFontWeight",
        "external_container_dbFontWeight" => "external_container_dbFontWeight",
        "container_queueFontWeight" => "container_queueFontWeight",
        "external_container_queueFontWeight" => "external_container_queueFontWeight",
        "componentFontWeight" => "componentFontWeight",
        "external_componentFontWeight" => "external_componentFontWeight",
        "component_dbFontWeight" => "component_dbFontWeight",
        "external_component_dbFontWeight" => "external_component_dbFontWeight",
        "component_queueFontWeight" => "component_queueFontWeight",
        "external_component_queueFontWeight" => "external_component_queueFontWeight",
        "boundaryFontWeight" => "boundaryFontWeight",
        "messageFontWeight" => "messageFontWeight",
        "width" => "width",
        "height" => "height",
        "taskMargin" => "taskMargin",
        "diagramMarginX" => "diagramMarginX",
        "diagramMarginY" => "diagramMarginY",
        "leftMargin" => "leftMargin",
        "maxLabelWidth" => "maxLabelWidth",
        "boxTextMargin" => "boxTextMargin",
        "chartWidth" => "chartWidth",
        "chartHeight" => "chartHeight",
        "titleFontSize" => "titleFontSize",
        "titlePadding" => "titlePadding",
        "titleColor" => "titleColor",
        "taskFontSize" => "taskFontSize",
        "taskFontFamily" => "taskFontFamily",
        "titleFontFamily" => "titleFontFamily",
        "quadrantPadding" => "quadrantPadding",
        "actorColours" => "actorColours",
        "sectionColours" => "sectionColours",
        "xAxisLabelPadding" => "xAxisLabelPadding",
        "yAxisLabelPadding" => "yAxisLabelPadding",
        "xAxisLabelFontSize" => "xAxisLabelFontSize",
        "yAxisLabelFontSize" => "yAxisLabelFontSize",
        "quadrantLabelFontSize" => "quadrantLabelFontSize",
        "quadrantTextTopPadding" => "quadrantTextTopPadding",
        "pointTextPadding" => "pointTextPadding",
        "pointLabelFontSize" => "pointLabelFontSize",
        "pointRadius" => "pointRadius",
        "quadrantInternalBorderStrokeWidth" => "quadrantInternalBorderStrokeWidth",
        "quadrantExternalBorderStrokeWidth" => "quadrantExternalBorderStrokeWidth",
        "xAxisPosition" => "xAxisPosition",
        "yAxisPosition" => "yAxisPosition",
        _ => key.ToString()
    };
}
