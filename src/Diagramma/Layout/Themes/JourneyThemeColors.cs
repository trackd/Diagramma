namespace Diagramma.Layout.Themes;

/// <summary>Effective Journey paint slots, without per-theme palette arrays.</summary>
internal readonly record struct JourneyThemeColors {
    internal int? Fill0 { get; init; }
    internal int? Fill1 { get; init; }
    internal int? Fill2 { get; init; }
    internal int? Fill3 { get; init; }
    internal int? Fill4 { get; init; }
    internal int? Fill5 { get; init; }
    internal int? Fill6 { get; init; }
    internal int? Fill7 { get; init; }
    internal int? Actor0 { get; init; }
    internal int? Actor1 { get; init; }
    internal int? Actor2 { get; init; }
    internal int? Actor3 { get; init; }
    internal int? Actor4 { get; init; }
    internal int? Actor5 { get; init; }
    internal int? Face { get; init; }
    internal int? Text { get; init; }

    internal int? Fill(int slot) => (slot % 8) switch {
        0 => Fill0,
        1 => Fill1,
        2 => Fill2,
        3 => Fill3,
        4 => Fill4,
        5 => Fill5,
        6 => Fill6,
        _ => Fill7
    };

    internal int? Actor(int slot) => slot switch {
        0 => Actor0,
        1 => Actor1,
        2 => Actor2,
        3 => Actor3,
        4 => Actor4,
        5 => Actor5,
        _ => null
    };

    internal static bool IsOption(string key) => key is
        "fillType0" or "fillType1" or "fillType2" or "fillType3" or "fillType4" or "fillType5" or "fillType6" or "fillType7"
        or "actor0" or "actor1" or "actor2" or "actor3" or "actor4" or "actor5" or "faceColor";
}
