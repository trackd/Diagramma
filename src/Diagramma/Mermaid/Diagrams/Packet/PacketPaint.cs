namespace Diagramma.Mermaid.Diagrams.Packet;

/// <summary>
/// The sizes and per-slot paints of a Mermaid 13 packet (its theme table, <c>diagram-packet/src/theme/table.ts</c>) that the
/// theme's shared colors do not carry. Its colors for labels, bit numbers, the title and the single block fill and stroke stay
/// on <see cref="DiagramTheme"/>.
/// </summary>
internal struct PacketPaint {
    /// <summary>The palette slots; field <c>i</c> takes slot <c>i mod 12</c>.</summary>
    internal const int Slots = 12;

    /// <summary>One color per palette slot.</summary>
    [InlineArray(Slots)]
    internal struct SlotColors {
        private int _element;
    }

    /// <summary>Whether each field takes its palette slot's paints (<c>packetSlotColors</c>), not the one fill and stroke.</summary>
    internal bool SlotColored;
    /// <summary>Whether the theme's family tints its slots: Mermaid 13's default and dark themes.</summary>
    internal bool Tinted;
    internal float StrokeWidth, ByteFontSize, LabelFontSize, TitleFontSize;
    /// <summary>Authored slot fills and strokes (<c>packetBlockFill0</c>…, <c>packetBlockStroke0</c>…), present where the mask bit is set.</summary>
    internal SlotColors Fill, Stroke;
    internal ushort FillSet, StrokeSet;

    /// <summary>Mermaid 13's packet defaults for a theme family.</summary>
    internal static PacketPaint For(bool tinted) => new() {
        SlotColored = tinted,
        Tinted = tinted,
        StrokeWidth = tinted ? 1.5f : 1,
        ByteFontSize = 10,
        LabelFontSize = 12,
        TitleFontSize = 14,
    };

    /// <summary>The authored fill of <paramref name="slot"/>, if any.</summary>
    internal readonly int? SlotFill(int slot) => (FillSet & (1 << slot)) != 0 ? Fill[slot] : null;

    /// <summary>The authored stroke of <paramref name="slot"/>, if any.</summary>
    internal readonly int? SlotStroke(int slot) => (StrokeSet & (1 << slot)) != 0 ? Stroke[slot] : null;
}
