namespace Diagramma;

/// <summary>The width or height of an iTerm2 inline image. The default is <c>auto</c>.</summary>
/// <param name="Value">The number; not used for <c>auto</c>.</param>
/// <param name="Unit">What the number counts.</param>
public readonly record struct ITerm2Size(int Value, ITerm2Unit Unit) {
    /// <summary>The image's own size.</summary>
    public static ITerm2Size Auto => default;
    /// <summary>A size in character cells.</summary>
    public static ITerm2Size Cells(int count) => new(count, ITerm2Unit.Cells);
    /// <summary>A size in pixels.</summary>
    public static ITerm2Size Pixels(int count) => new(count, ITerm2Unit.Pixels);
    /// <summary>A percentage of the session's size.</summary>
    public static ITerm2Size Percent(int percent) => new(percent, ITerm2Unit.Percent);
}
