namespace Diagramma.Shared;

/// <summary>Reads a color as CSS writes it.</summary>
internal static class Colors {
    /// <summary><c>#rgb</c>, <c>#rrggbb</c> or one of CSS's names, as a number.</summary>
    internal static bool TryRead(string text, out int rgb) {
        rgb = 0;
        if (Diagramma.Text.TextColor.TryParse(text, out Diagramma.Text.TextColor hex) && hex.Rgb is { } value)
            rgb = value;
        else if (System.Drawing.Color.FromName(text) is { IsKnownColor: true, IsSystemColor: false, A: 255 } named)
            rgb = named.ToArgb() & 0xffffff;
        else
            return false;
        return true;
    }
}
