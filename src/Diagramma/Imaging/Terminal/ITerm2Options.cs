namespace Diagramma;

/// <summary>Options for an iTerm2 inline image.</summary>
public readonly record struct ITerm2Options {
    /// <summary>Displayed width; <c>auto</c> by default.</summary>
    public ITerm2Size Width { get; init; }
    /// <summary>Displayed height; <c>auto</c> by default.</summary>
    public ITerm2Size Height { get; init; }
    /// <summary>Stretch to exactly <see cref="Width"/> × <see cref="Height"/> (<c>preserveAspectRatio=0</c>); by default the aspect ratio is kept.</summary>
    public bool Stretch { get; init; }
    /// <summary>
    /// Base64 characters per part, or 0 for one <c>File=</c> sequence. A positive value sends <c>MultipartFile=</c>, then
    /// <c>FilePart=</c> sequences of at most this many characters (rounded down to a multiple of 4, at least 4), then
    /// <c>FileEnd</c>, for terminals and multiplexers that limit the length of one escape sequence.
    /// </summary>
    public int PartLength { get; init; }
}
