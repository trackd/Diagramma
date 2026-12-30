namespace Diagramma.Layout.Themes;

/// <summary>One authored role override, shared by every graph item using that role.</summary>
internal sealed class PixelFontOverride(float? size, LabelFont? family, int? weight = null) {
    private readonly float _size = size ?? 0;
    private readonly bool _hasFamily = family.HasValue;
    private readonly LabelFontKind _familyKind = family?.Kind ?? default;
    private readonly ILabelFontFace? _face = family?.Face;
    private readonly string? _authored = family?.AuthoredFamily;
    private readonly ushort _weight = (ushort)(weight ?? 0);

    internal float? Size => _size > 0 ? _size : null;
    internal bool? Bold => _weight == 0 ? null : _weight >= 600;

    internal LabelFont Apply(LabelFont inherited) {
        if (_size > 0)
            inherited = inherited with { Size = _size };
        if (_hasFamily)
            inherited = inherited with { Kind = _familyKind, Face = _face, AuthoredFamily = _authored };
        if (_weight is not (0 or 400 or 700))
            inherited = inherited with { Weight = _weight };
        return inherited;
    }
}
