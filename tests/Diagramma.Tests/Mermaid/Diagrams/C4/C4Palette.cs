namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>
/// Legacy C4's element palette as Mermaid 13 draws it (diagram-c4 theme/table.ts): v12's config defaults in the classic family,
/// and in the indigo family (<see cref="DiagramTheme.Mermaid13"/>) the theme's box in four nuances, an external element a
/// neutral grey, the text the page's ink.
/// </summary>
internal static class C4Palette {
    /// <summary>Mermaid 13 default's page ink: an indigo element's text.</summary>
    internal const int IndigoText = 0x1f2240;

    /// <summary>The fill of a <paramref name="family"/> (person, system, container or component) element.</summary>
    internal static int Fill(bool modern, string family, bool external) => modern
        ? external ? family switch { "person" => 0xdcdce1, "system" => 0xe8e9ec, "container" => 0xf5f5f7, _ => 0xfafafb }
            : family switch { "person" => 0xd0d2f6, "system" => 0xe0e1fa, "container" => 0xf0f1fe, _ => 0xf8f8fe }
        : external ? family switch { "person" => 0x686868, "system" => 0x999999, "container" => 0xb3b3b3, _ => 0xcccccc }
            : family switch { "person" => 0x08427b, "system" => 0x1168bd, "container" => 0x438dd5, _ => 0x85bbf0 };

    /// <summary>The outline of a <paramref name="family"/> element.</summary>
    internal static int Stroke(bool modern, string family, bool external) => modern
        ? external ? 0x8b8d9c : 0x6a6fdc
        : external ? family is "person" or "system" ? 0x8a8a8a : family == "container" ? 0xa6a6a6 : 0xbfbfbf
            : family switch { "person" => 0x073b6f, "component" => 0x78a8d8, _ => 0x3c7fc0 };
}
